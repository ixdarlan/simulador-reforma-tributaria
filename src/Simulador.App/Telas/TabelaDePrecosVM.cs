using System.IO;
using Simulador.App.Base;
using Simulador.Empresa;
using Simulador.Empresa.Planilha;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>Um produto que ficou sem preço novo. Quando o NCM tem mais de uma regra, a pessoa escolhe aqui.</summary>
public sealed class ProdutoSemPreco(string nome, string motivo, IReadOnlyList<Opcao<string>> opcoes, Action<string> escolheu)
{
    public string Nome { get; } = nome;

    public string Motivo { get; } = motivo;

    public IReadOnlyList<Opcao<string>> Opcoes { get; } = opcoes;

    public bool TemOpcoes => Opcoes.Count > 0;

    public string? Escolhida
    {
        get => null;
        set
        {
            if (value is not null)
            {
                escolheu(value);
            }
        }
    }

    public override string ToString() => $"{Nome}: {Motivo}";
}

/// <summary>
/// A lista de preços da loja com o preço novo de cada período. A lista fica só na memória: o que sai é o arquivo que a
/// pessoa pedir.
/// </summary>
public sealed class TabelaDePrecosVM(TabelasEmbutidas tabelas, SimuladorVM venda) : Observavel
{
    /// <summary>A tela mostra os primeiros; o CSV e o PDF levam todos.</summary>
    private const int MaximoNaTela = 100;

    private readonly Dictionary<int, string> _escolhas = [];
    private IReadOnlyList<ProdutoDaLista> _produtos = [];
    private IReadOnlyList<string> _avisos = [];
    private TabelaDePrecos? _tabela;
    private (int Linha, string Periodo)? _aberta;
    private string _periodoDoPdf = "2027-03";
    private bool _em90;

    /// <summary>O arquivo de onde a lista veio, que o CSV não escreve por cima. Nulo: foi colada.</summary>
    public string? Origem { get; private set; }

    public bool TemLista => _produtos.Count > 0;

    public bool SemLista => !TemLista;

    public bool TerminarEm90
    {
        get => _em90;
        set
        {
            if (Mudar(ref _em90, value))
            {
                Refazer();
            }
        }
    }

    /// <summary>Com que venda a conta é feita.</summary>
    public string Premissa
    {
        get
        {
            var m = Modelo();
            var icms = m.Vendedor == RegimeVendedor.SimplesNacional ? "" : $" Quando a lista não traz o ICMS, vale {FormatoBr.Porcento(m.Hoje.Icms)}.";
            return $"Conta como venda no balcão, em {m.Origem}, ao consumidor final, de uma empresa no {m.Vendedor.Nome()}.{icms} Para mudar, ajuste em Uma venda.";
        }
    }

    public string Ressalva => TabelaDePrecos.Premissas + " " + TabelaDePrecos.Projecao
        + (venda.Caso.Operacao.Papel == PapelDoVendedor.Revende ? "" : " O IPI não entra nesta tabela.");

    public string Recado { get; private set; } = "";

    public string Avisos => string.Join(' ', _avisos);

    public string Resumo
    {
        get
        {
            if (_tabela is null)
            {
                return "";
            }
            var sem = _tabela.Linhas.Count(l => l.Precos.Count == 0);
            var com = _tabela.Linhas.Count - sem;
            return $"{(com == 1 ? "1 produto com preço novo" : $"{com} produtos com preço novo")}{(sem == 0 ? "" : $", {sem} sem preço novo")}.";
        }
    }

    public Quadro? Quadro { get; private set; }

    public IReadOnlyList<ProdutoSemPreco> SemPreco { get; private set; } = [];

    public string Sobra => _tabela is { Linhas.Count: > MaximoNaTela } t ? $"A tela mostra os primeiros {MaximoNaTela} de {t.Linhas.Count}. O CSV e o PDF levam todos." : "";

    public IReadOnlyList<Opcao<string>> Periodos => [.. (_tabela?.Periodos ?? []).Select(p => new Opcao<string>(p, TabelaDePrecos.Coluna(p)))];

    public string PeriodoDoPdf { get => _periodoDoPdf; set => Mudar(ref _periodoDoPdf, value ?? _periodoDoPdf); }

    public bool TemConta => _aberta is not null;

    public string TituloDaConta { get; private set; } = "";

    public IReadOnlyList<LinhaNaTela> Memoria { get; private set; } = [];

    public void Colar(string texto) => Usar(ListaDePrecos.Ler(texto), null);

    /// <summary>A primeira aba da planilha ou o CSV.</summary>
    public void Abrir(string caminho)
    {
        try
        {
            using var arquivo = File.OpenRead(caminho);
            var planilha = ArquivoDePlanilha.Abrir(arquivo);
            var aba = planilha.Ler(0);
            var (produtos, avisos) = ListaDePrecos.Ler(aba.Linhas);
            if (aba.Cortada)
            {
                avisos = [.. avisos, "O arquivo tem mais linhas do que o programa lê."];
            }
            if (planilha.Abas.Count > 1)
            {
                avisos = [.. avisos, $"Li só a aba \"{planilha.Abas[0]}\"."];
            }
            Usar((produtos, avisos), caminho);
        }
        catch (ErroDaPlanilha e)
        {
            Dizer(e.Message);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Dizer("Não consegui abrir o arquivo.");
        }
    }

    /// <summary>A venda aberta e as hipóteses podem ter mudado desde a última vez.</summary>
    public void Mostrar(bool naTela)
    {
        if (naTela)
        {
            venda.EmDia();
            Refazer();
        }
    }

    /// <summary>A conta do preço clicado.</summary>
    public void AbrirConta(ContaPedida pedida)
    {
        _aberta = (int.Parse(pedida.Dona, null), pedida.Periodo);
        MontarAConta();
        Avisar();
    }

    public string Csv() => _tabela!.Csv(FormatoBr.Data(DateOnly.ParseExact(tabelas.Versao, "yyyy-MM-dd")));

    public byte[] Pdf(DateTime agora, byte[] normal, byte[] forte) =>
        RelatorioPdf.Gerar(_tabela!.Folha(PeriodoDoPdf), new(SimuladorVM.VersaoDoPrograma, tabelas.Versao, agora) { Responsavel = venda.Relatorio.Responsavel }, normal, forte);

    private void Dizer(string recado)
    {
        Recado = recado;
        Avisar();
    }

    private void Usar((IReadOnlyList<ProdutoDaLista> Produtos, IReadOnlyList<string> Avisos) lida, string? origem)
    {
        if (lida.Produtos.Count == 0)
        {
            // A lista que já está na tela continua.
            Dizer(lida.Avisos.Count > 0 ? lida.Avisos[0] : "Não achei produtos. Copie o nome, o NCM e o preço de cada um.");
            return;
        }
        (_produtos, _avisos, Origem, Recado) = (lida.Produtos, lida.Avisos, origem, "");
        _escolhas.Clear();
        _aberta = null;
        Refazer();
    }

    private Operacao Modelo()
    {
        var op = venda.Caso.Operacao;
        // A venda de um serviço não tem o ICMS da mercadoria: vale o do estado.
        return op.Tipo == TipoOperacao.Mercadoria ? op
            : op with { Hoje = new() { Icms = tabelas.IcmsInterno(op.Origem).Valor, Fcp = tabelas.Fcp(op.Origem).Valor } };
    }

    private void Refazer()
    {
        _tabela = TemLista ? TabelaDePrecos.Calcular(_produtos, Modelo(), venda.Caso.Hipoteses, _em90, tabelas, tabelas.Busca, _escolhas) : null;
        // Com a cobrança desde janeiro, os períodos são outros: a lista para imprimir fica em um que existe.
        if (_tabela is { } nova && !nova.Periodos.Contains(_periodoDoPdf))
        {
            _periodoDoPdf = nova.Periodos[0];
        }
        MontarOQuadro();
        MontarAConta();
        Avisar();
    }

    private void MontarOQuadro()
    {
        if (_tabela is not { } t)
        {
            (Quadro, SemPreco) = (null, []);
            return;
        }
        List<LinhaDoQuadro> linhas = [];
        List<ProdutoSemPreco> sem = [];
        foreach (var (l, i) in t.Linhas.Take(MaximoNaTela).Select((l, i) => (l, i)))
        {
            if (l.Hoje is not { } hoje)
            {
                continue;
            }
            var dona = i.ToString(null, null);
            linhas.Add(new(Cortar(l.Nome), [FormatoBr.Numero(hoje.PrecoFinal), .. l.Precos.Select(p => FormatoBr.Numero(p.Preco))], Forte: true) { IdsDaMemoria = ["precoFinal"], Dona = dona });
            if (_em90)
            {
                linhas.Add(new("sobra muda", ["", .. l.Precos.Select(p => FormatoBr.ComSinal(p.MudancaNaSobra))], Apoio: true));
            }
        }
        foreach (var (l, i) in t.Linhas.Select((l, i) => (l, i)).Where(x => x.l.Precos.Count == 0).Take(MaximoNaTela))
        {
            IReadOnlyList<Opcao<string>> opcoes = l.Classificado.Situacao == SituacaoDoCadastro.PedeEscolha
                ? [.. l.Classificado.Opcoes.Select(o => new Opcao<string>(ClassificacaoEmLote.Chave(o), o.Nome, $"{o.Classificacao.Codigo}, {ClassificacaoEmLote.Regra(o)}"))]
                : [];
            sem.Add(new(Cortar(l.Nome), l.Motivo, opcoes, chave =>
            {
                _escolhas[i] = chave;
                Refazer();
            }));
        }
        string[] periodos = [CalculoHoje.Id, .. t.Periodos];
        Quadro = linhas.Count == 0 ? null : new(["Hoje", .. t.Periodos.Select(Textos.NaRegua)], linhas, "Produto") { Periodos = periodos };
        SemPreco = sem;
    }

    private void MontarAConta()
    {
        if (_aberta is not var (i, periodo) || _tabela is not { } t || i >= t.Linhas.Count || t.Linhas[i] is not { Hoje: { } hoje } linha)
        {
            (_aberta, TituloDaConta, Memoria) = (null, "", []);
            return;
        }
        var conta = periodo == CalculoHoje.Id ? hoje : linha.Precos.First(p => p.Periodo == periodo).Conta;
        TituloDaConta = $"A conta de {Cortar(linha.Nome)}, {Textos.Longo(periodo)}";
        Memoria = [.. conta.Memoria.Select(m => new LinhaNaTela(m))];
    }

    private static string Cortar(string nome) => nome.Length <= 45 ? nome : $"{nome[..45]}…";
}
