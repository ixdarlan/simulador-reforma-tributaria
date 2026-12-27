using System.Text;
using Simulador.App.Base;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>O que aparece embaixo do gráfico de uma ferramenta.</summary>
public enum AbaDaFerramenta { Tabela, Mudancas, Conta }

/// <summary>De quem é a conta aberta: a proposta A, a venda B. O objeto continua o mesmo de uma conta para outra, e o foco não se perde.</summary>
public sealed class DonaDaConta(string id, Action<DonaDaConta> marcou) : Observavel
{
    private bool _marcada;
    private string _nome = "";

    public string Id { get; } = id;

    public string Nome { get => _nome; internal set => Mudar(ref _nome, value); }

    // Um botão de opção avisa também quando se apaga. Só interessa o que acendeu.
    public bool Marcada
    {
        get => _marcada;
        set
        {
            if (value && !_marcada)
            {
                marcou(this);
            }
        }
    }

    internal void Marcar(bool marcada) => Mudar(ref _marcada, marcada, nameof(Marcada));

    public override string ToString() => Nome;
}

/// <summary>
/// Uma ferramenta, sem saber desenhar: entrada à esquerda, resposta, régua e tabela à direita.
/// Parte da venda aberta e não guarda nada sozinha.
/// </summary>
public abstract class FerramentaVM(SimuladorVM venda, TabelasEmbutidas tabelas, HipotesesVM? hipoteses = null) : Observavel
{
    /// <summary>A célula de um valor que esta conta não faz.</summary>
    protected const string NaoCalculado = "não calculado";

    private const string Situacoes = "Situação";

    private AbaDaFerramenta _aba;
    private string _periodo = "2027-03", _complemento = "";
    private string? _linhaDaConta;
    private bool _pendente, _contaDeHoje;
    private Caso? _origem;
    private Medida _medida;

    /// <summary>A janela espera a pessoa parar de digitar e chama <see cref="EmDia"/>.</summary>
    public event Action? PrecisaCalcular;

    /// <summary>A conta foi refeita.</summary>
    public event Action? Calculou;

    /// <summary>As da venda, menos em Comparar: ali são as de B.</summary>
    public HipotesesVM Hipoteses { get; } = hipoteses ?? venda.Hipoteses;

    /// <summary>A venda desta ferramenta, quando a entrada é uma venda.</summary>
    public virtual FormularioVM? Formulario => null;

    public string Resposta { get; private set; } = "";

    public string Complemento => Desatualizado ? $"Mostrando a última conta certa. Corrija {ErrosDoFormulario.Dizer(CamposErrados)}." : _complemento;

    /// <summary>O que esta conta não vê. Fica sempre à vista.</summary>
    public abstract string Limite { get; }

    /// <summary>O que a pessoa precisa ler antes de mandar a conta a alguém. Fica só na tela. Vazio quando não há.</summary>
    public virtual string Aviso => "";

    public bool TemAviso => Aviso.Length > 0;

    /// <summary>O que precisa ir junto com os números para fora da tela. Vazio quando não há.</summary>
    protected virtual string Ressalva => "";

    /// <summary>O botão ao lado da resposta. Vazio quando não há.</summary>
    public virtual string Acao => "";

    public virtual string DicaDaAcao => "";

    public bool TemAcao => Acao.Length > 0;

    public virtual IReadOnlyList<Mudanca> Mudancas => [];

    public bool TemMudancas => Mudancas.Count > 0;

    /// <summary>O número ao lado do nome da aba.</summary>
    public string ContagemDeMudancas => TemMudancas ? $"{Mudancas.Count}" : "";

    /// <summary>Uma área sem empresa aberta: no lugar da entrada e da conta, o convite.</summary>
    public virtual bool SemEmpresa => false;

    /// <summary>O botão de quem ainda não tem o que calcular. Vazio quando já tem.</summary>
    public virtual string Convite => "";

    public bool TemConvite => Convite.Length > 0;

    /// <summary>Tem tabela, nem que seja só a de hoje.</summary>
    public bool TemConta => Tabela is not null;

    public bool TemGrafico => Indicador is not null;

    public bool Desatualizado { get; private set; }

    public Quadro? Tabela { get; private set; }

    public Indicador? Indicador { get; private set; }

    /// <summary>Os números do alto. Só as páginas da empresa têm: nas outras, a resposta já é o número.</summary>
    public IReadOnlyList<Indicador> Numeros { get; private set; } = [];

    public bool TemNumeros => Numeros.Count > 0;

    /// <summary>Repassar ou segurar o preço muda alguma coisa nesta página.</summary>
    public virtual bool EscolhePreco => TemNumeros;

    /// <summary>A página tem um relatório só dela.</summary>
    public virtual bool TemPdf => false;

    /// <summary>Qual dos números está no gráfico.</summary>
    public Medida Medida
    {
        get => _medida;
        set
        {
            if (value != _medida && Numeros.Any(n => n.Medida == value))
            {
                _medida = value;
                Montar();
            }
        }
    }

    /// <summary>O nome da aba da tabela.</summary>
    public virtual string NomeDaTabela => "Por período";

    /// <summary>A frase no lugar do gráfico quando nada muda.</summary>
    public string MensagemDoGrafico { get; private set; } = "";

    public AbaDaFerramenta Aba { get => _aba; set => Mudar(ref _aba, value); }

    /// <summary>Os períodos que esta conta tem. Vazio quando só existe a de hoje.</summary>
    public IReadOnlyList<string> Periodos { get; private set; } = [];

    public string Periodo
    {
        get => _periodo;
        set
        {
            if (value is not null && value != _periodo && Periodos.Contains(value))
            {
                _periodo = value;
                _contaDeHoje = false;
                Montar();
            }
        }
    }

    public IReadOnlyList<DonaDaConta> Donas { get; private set; } = [];

    public bool TemDonas => Donas.Count > 1;

    /// <summary>Falso no Simples, que só compara os períodos com cobrança.</summary>
    public virtual bool TemHoje => true;

    public bool EscolheQuando => TemHoje && Periodos.Count > 0;

    public bool ContaDeHoje
    {
        get => TemHoje && (_contaDeHoje || Periodos.Count == 0);
        set
        {
            if (Mudar(ref _contaDeHoje, value))
            {
                Avisar(nameof(ContaDoPeriodo));
                TrocarAConta(nameof(Memoria));
            }
        }
    }

    public bool ContaDoPeriodo { get => !ContaDeHoje; set => ContaDeHoje = !value; }

    public string NomeDoPeriodo => Textos.NaRegua(Periodo);

    public IReadOnlyList<LinhaNaTela> Memoria => TemConta ? [.. LinhasDaConta.Select(l => new LinhaNaTela(l))] : [];

    /// <summary>A linha aberta, com as normas.</summary>
    public string? LinhaDaConta
    {
        get => _linhaDaConta;
        set
        {
            if (value is not null)
            {
                Mudar(ref _linhaDaConta, value);
            }
        }
    }

    protected SimuladorVM Venda { get; } = venda;

    protected TabelasEmbutidas Tabelas { get; } = tabelas;

    protected string Dona => Donas.FirstOrDefault(d => d.Marcada)?.Id ?? "";

    /// <summary>Os nomes que estão na tela. Vazio quando o erro está nas hipóteses.</summary>
    protected abstract IReadOnlyList<string> CamposErrados { get; }

    protected abstract IReadOnlyList<string> PeriodosDaConta { get; }

    protected virtual IReadOnlyList<(string Id, string Nome)> DonasDaConta => [];

    private string PeriodoDaConta => ContaDeHoje ? CalculoHoje.Id : Periodo;

    private IReadOnlyList<LinhaDeMemoria> LinhasDaConta => MemoriaDe(PeriodoDaConta, Dona);

    /// <summary>A pessoa abriu a página, ou a venda mudou. O que ela já digitou fica, a não ser que a venda aberta seja outra.</summary>
    public void Entrar()
    {
        EmDia();
        Venda.EmDia();
        var caso = Venda.Caso;
        var antes = _origem;
        _origem = caso;
        if (antes is null || antes.Operacao != caso.Operacao)
        {
            Partir(caso, antes);
        }
        Calcular();
    }

    /// <summary>Quem exporta, copia ou salva parte do que está digitado, e não da conta de um instante atrás.</summary>
    public void EmDia()
    {
        if (_pendente)
        {
            Calcular();
        }
    }

    public void Calcular()
    {
        _pendente = false;
        if (_origem is null)
        {
            return;
        }
        Desatualizado = !Refazer(_origem) || Hipoteses.Erro.Length > 0;
        if (!Desatualizado)
        {
            Periodos = PeriodosDaConta;
            if (Periodos.Count > 0 && !Periodos.Contains(_periodo))
            {
                // Mudou o início da cobrança, ou o período de antes não tem conta aqui.
                _periodo = Periodos.First(p => p is not ("2026" or "2027-01"));
            }
            AcertarAsDonas();
        }
        Montar();
        Calculou?.Invoke();
    }

    /// <summary>Mostra a conta de um número, na primeira linha dele.</summary>
    public virtual void AbrirConta(ContaPedida conta)
    {
        var hoje = conta.Periodo == CalculoHoje.Id;
        Periodo = hoje ? Periodo : conta.Periodo;
        ContaDeHoje = hoje;
        if (Donas.FirstOrDefault(d => d.Id == conta.Dona) is { Marcada: false } dona)
        {
            Marcar(dona);
        }
        LinhaDaConta = Memoria.First(l => conta.Ids.Contains(l.Id)).Id;
    }

    /// <summary>O que o botão ao lado da resposta faz.</summary>
    public virtual void Agir()
    {
    }

    /// <summary>Como a planilha da venda: uma linha por valor.</summary>
    public virtual string Csv()
    {
        var q = Tabela!;
        var situacoes = q.Linhas.First(l => l.Titulo == Situacoes).Celulas;
        var texto = new StringBuilder("período;item;valor;unidade;situação\r\n");
        IReadOnlyList<IReadOnlyList<LinhaDoQuadro>> blocos = q.BlocosDaPlanilha.Count > 0 ? q.BlocosDaPlanilha : [[.. q.Linhas.Where(l => l.Titulo != Situacoes)]];
        foreach (var bloco in blocos)
        {
            for (var c = 0; c < q.Colunas.Count; c++)
            {
                foreach (var l in bloco)
                {
                    var celula = l.Celulas[c];
                    if (celula == NaoCalculado)
                    {
                        texto.Append(Textos.Curto(q.Periodos[c])).Append(';').Append(ParaCelula(l.Titulo)).Append(';').Append(celula).Append(";;").Append(situacoes[c]).Append("\r\n");
                        continue;
                    }
                    var valor = celula.TrimEnd('%').Replace(".", "", StringComparison.Ordinal).Replace("+", "", StringComparison.Ordinal).Replace('−', '-');
                    texto.Append(Textos.Curto(q.Periodos[c])).Append(';').Append(ParaCelula(l.Titulo)).Append(';').Append(valor.Contains(',', StringComparison.Ordinal) ? valor : valor + ",0").Append(';')
                        .Append(celula.EndsWith('%') ? "%" : "R$").Append(';').Append(situacoes[c]).Append("\r\n");
                }
            }
        }
        return ComRessalva(texto.ToString(), ParaCelula(Ressalva));
    }

    public string TabelaParaColar()
    {
        var comTexto = Tabela!.TituloDoTexto.Length > 0;
        var texto = new StringBuilder("\t").AppendJoin('\t', Tabela.Colunas).Append(comTexto ? "\t" + Tabela.TituloDoTexto : "").Append("\r\n");
        foreach (var l in Tabela.Linhas)
        {
            texto.Append(ParaCelula(l.Titulo)).Append('\t').AppendJoin('\t', l.Celulas).Append(comTexto ? "\t" + ParaCelula(l.Texto) : "").Append("\r\n");
        }
        return ComRessalva(texto.ToString(), Ressalva);
    }

    public string ContaParaColar() => ComRessalva(Exportacao.MemoriaEmTexto(
        Textos.Maiusculo(Textos.Longo(PeriodoDaConta)) + (TemDonas ? $", {Donas.First(d => d.Marcada).Nome}" : ""), LinhasDaConta), Ressalva);

    private string ComRessalva(string texto, string ressalva) => Ressalva.Length == 0 ? texto : $"{texto}\r\n{ressalva}\r\n";

    /// <summary>A venda aberta é outra, ou é a primeira vez. Aqui a entrada se preenche.</summary>
    protected abstract void Partir(Caso venda, Caso? antes);

    /// <summary>Refaz as contas com o que está digitado. Falso com campo errado: a anterior continua.</summary>
    protected abstract bool Refazer(Caso venda);

    protected abstract IReadOnlyList<LinhaDeMemoria> MemoriaDe(string periodo, string dona);

    /// <summary>Tudo o que se lê, no período escolhido.</summary>
    protected abstract Mostrado Mostrar();

    protected void Esperar()
    {
        _pendente = true;
        PrecisaCalcular?.Invoke();
    }

    /// <summary>A venda aberta passou a ser esta por causa da ferramenta: a entrada não recomeça.</summary>
    protected void JaPartiuDe(Caso venda) => _origem = venda;

    /// <summary>"2033 (projeção)".</summary>
    protected static string Quando(string periodo, Situacao situacao) => Textos.NaFrase(periodo) + (situacao == Situacao.Projecao ? " (projeção)" : "");

    /// <summary>Uma coluna por período, com a de hoje na frente quando ela existe.</summary>
    protected Quadro UmQuadro(string titulo, IReadOnlyList<(string Periodo, Situacao Situacao)> colunas, IEnumerable<LinhaDoQuadro> linhas) => new(
        [.. colunas.Select(c => Textos.NaRegua(c.Periodo))],
        [.. linhas, new(Situacoes, [.. colunas.Select(c => c.Situacao.Nome())], Apoio: true)],
        titulo,
        Escolhida: Periodos.Count == 0 ? null : colunas.ToList().FindIndex(c => c.Periodo == Periodo))
    {
        Periodos = [.. colunas.Select(c => c.Periodo)],
    };

    // O nome vem de quem digita ou de um arquivo de fora: ponto e vírgula, tabulação ou quebra de linha mudariam a
    // planilha de coluna, e um "=" no começo viraria fórmula no Excel, mesmo entre aspas.
    internal static string ParaCelula(string titulo)
    {
        var texto = titulo.Replace(';', ',').Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').TrimStart(' ');
        if (texto.Length > 0 && texto[0] is '=' or '+' or '-' or '@')
        {
            texto = "'" + texto;
        }
        // O Excel tira as aspas do campo antes de ler: com elas dobradas, continuam parte do texto.
        return texto.Contains('"', StringComparison.Ordinal) ? $"\"{texto.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : texto;
    }

    protected void AcertarAsDonas()
    {
        var novas = DonasDaConta;
        if (!novas.Select(n => n.Id).SequenceEqual(Donas.Select(d => d.Id)))
        {
            var antes = Dona;
            Donas = [.. novas.Select(n => new DonaDaConta(n.Id, Marcar))];
            (Donas.FirstOrDefault(d => d.Id == antes) ?? Donas.FirstOrDefault())?.Marcar(true);
        }
        foreach (var (dona, (_, nome)) in Donas.Zip(novas))
        {
            dona.Nome = nome;
        }
    }

    private void Marcar(DonaDaConta dona)
    {
        foreach (var d in Donas)
        {
            d.Marcar(d == dona);
        }
        // Em Fornecedores, o gráfico também é o da proposta marcada.
        Montar();
    }

    private void Montar()
    {
        if (Aba == AbaDaFerramenta.Mudancas && !TemMudancas)
        {
            // A aba sai da tela.
            Aba = AbaDaFerramenta.Tabela;
        }
        if (!Desatualizado)
        {
            var m = Mostrar();
            Numeros = m.Numeros ?? [];
            if (TemNumeros)
            {
                _medida = (Numeros.FirstOrDefault(n => n.Medida == _medida) ?? Numeros[0]).Medida;
                var escolhido = Numeros.First(n => n.Medida == _medida);
                m = m with { Indicador = escolhido, MensagemDoGrafico = $"{escolhido.Titulo}: {FormatoBr.Reais(escolhido.Hoje)} em todos os períodos." };
            }
            (Resposta, _complemento, Tabela, Indicador, MensagemDoGrafico) = (Textos.SemQuebra(m.Resposta), Textos.SemQuebra(m.Complemento), m.Tabela, m.Indicador, m.MensagemDoGrafico);
        }
        TrocarAConta("");
    }

    // Uma lista que troca de linhas esquece a escolhida, e recusa outra enquanto troca: a escolha some antes e volta depois.
    private void TrocarAConta(string oQueMudou)
    {
        var aberta = _linhaDaConta;
        _linhaDaConta = null;
        Avisar(oQueMudou);
        _linhaDaConta = aberta;
        Avisar(nameof(LinhaDaConta));
    }

    /// <summary>O que uma ferramenta mostra de uma conta. Sem tabela, só as frases.</summary>
    protected sealed record Mostrado(string Resposta, string Complemento, Quadro? Tabela = null, Indicador? Indicador = null, string MensagemDoGrafico = "", IReadOnlyList<Indicador>? Numeros = null);
}
