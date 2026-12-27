using Simulador.App.Base;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>O que aparece embaixo do gráfico.</summary>
public enum Aba { Impostos, QuemCompra, Conta, EmAberto }

/// <summary>Uma linha da memória, com a conta e as normas.</summary>
public sealed record LinhaNaTela(string Id, string Titulo, string Conta, string Valor, Situacao Situacao, IReadOnlyList<Fonte> Fontes) : LinhaRefeita
{
    public LinhaNaTela(LinhaDeMemoria l)
        : this(l.Id, l.Titulo, Textos.SemQuebra(Textos.Conta(l)), Textos.Valor(l), l.Situacao, l.Fontes)
    {
        (EmPalavras, PorQue) = (Textos.EmPalavras(l), Textos.PorQue(l));
    }

    /// <summary>Só a linha escolhida mostra: o nome de cada número e, em algumas, o motivo.</summary>
    public string EmPalavras { get; init; } = "";

    public string PorQue { get; init; } = "";

    public bool TemPalavras => EmPalavras.Length > 0;

    public bool TemPorQue => PorQue.Length > 0;

    public string NomeDaSituacao => Situacao.Nome();

    /// <summary>O que o leitor de tela diz.</summary>
    public string Leitura => $"{Titulo}: {Conta}, igual a {Valor}, {NomeDaSituacao}";

    public string LeituraEscolhida => TemPalavras ? $"{Titulo}: {Conta} {EmPalavras}, igual a {Valor}, {NomeDaSituacao}. {PorQue}".TrimEnd() : Leitura;
}

/// <summary>A página Uma venda, sem saber desenhar.</summary>
public sealed class SimuladorVM : Observavel
{
    private readonly TabelasEmbutidas _tabelas;
    private string _periodo = "2027-03", _campo = "";
    private string? _linhaDaConta;
    private bool _todos, _pendente, _contaDeHoje;
    private Medida _medida;
    private Aba _aba;

    public SimuladorVM(TabelasEmbutidas tabelas)
    {
        _tabelas = tabelas;
        Formulario = new FormularioVM(tabelas) { Relatorio = Relatorio };
        Hipoteses = new HipotesesVM();
        Formulario.Mudou += Esperar;
        Hipoteses.Mudou += Esperar;
        // O nome do cliente não muda a conta, mas muda o que a tela avisa sobre o PDF.
        Relatorio.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IdentificacaoVM.Cliente))
            {
                Avisar(nameof(AvisoDoPdf));
                Avisar(nameof(TemAvisoDoPdf));
            }
        };
        Calcular();
    }

    /// <summary>A janela espera a pessoa parar de digitar e chama <see cref="EmDia"/>.</summary>
    public event Action? PrecisaCalcular;

    /// <summary>A conta foi refeita. Leva o nome do campo quando a mudança foi texto digitado.</summary>
    public event Action<string>? Calculou;

    public FormularioVM Formulario { get; }

    /// <summary>De quem o PDF fala e quem o assina. Não vai para o arquivo nem muda a conta.</summary>
    public IdentificacaoVM Relatorio { get; } = new();

    public HipotesesVM Hipoteses { get; }

    /// <summary>O que a pessoa precisa ler antes de mandar o PDF a alguém. Fica só na tela. Vazio quando não há.</summary>
    public string AvisoDoPdf => TemConta ? RelatorioPdf.AvisoAntesDoPdf(Operacao!, Relatorio.Cliente) : "";

    public bool TemAvisoDoPdf => AvisoDoPdf.Length > 0;

    public Operacao? Operacao { get; private set; }

    public Resultado? Resultado { get; private set; }

    /// <summary>Um campo está errado: o que aparece à direita é a última conta que deu certo.</summary>
    public bool Desatualizado { get; private set; }

    public bool TemConta => Resultado is { Periodos.Count: > 0 };

    public bool SemConta => !TemConta;

    /// <summary>O ponto em aberto que deixa esta venda sem conta. Nulo quando não é a lei que falta.</summary>
    public string? PontoQueFalta => SemConta ? Textos.PontoQueFalta(Operacao!) : null;

    public bool FaltaNaLei => PontoQueFalta is not null;

    /// <summary>A resposta da página, no período escolhido.</summary>
    public string Resposta => Textos.SemQuebra(Frase.Principal);

    /// <summary>Embaixo da resposta. Com campo errado, diz qual é: o resto da página é a conta de antes.</summary>
    public string Complemento => !Desatualizado ? ComplementoDaConta : $"Mostrando a última conta certa. Corrija {ErrosDoFormulario.Dizer(Formulario.CamposErrados)}.";

    /// <summary>Aonde o preço chega, o que esta venda tem de diferente e o que foi trocado do padrão.</summary>
    public string ComplementoDaConta
    {
        get
        {
            string[] partes =
            [
                Frase.Apoio,
                .. TemConta ? Resultado!.Avisos.Select(a => a.Texto) : [],
                Textos.ForaDoPadrao(HipotesesDaConta) is { Count: > 0 } fora ? $"Hipóteses trocadas: {string.Join("; ", fora)}." : "",
            ];
            return Textos.SemQuebra(string.Join(" ", partes.Where(p => p.Length > 0)));
        }
    }

    public string Periodo
    {
        get => _periodo;
        set
        {
            if (value is not null && value != _periodo)
            {
                _periodo = value;
                _contaDeHoje = false;
                TrocarAConta("");
            }
        }
    }

    /// <summary>Os números do alto da página, no período escolhido.</summary>
    public IReadOnlyList<Indicador> Numeros => Resultado is null ? [] : Indicadores.DaVenda(Resultado, Operacao!, Periodo);

    /// <summary>Qual dos números o gráfico mostra. Continua a mesma de uma venda para outra, enquanto o número existir.</summary>
    public Medida Medida
    {
        get => _medida;
        set
        {
            if (Mudar(ref _medida, value))
            {
                Avisar(nameof(Indicador));
                Avisar(nameof(MensagemDoGrafico));
            }
        }
    }

    public Indicador? Indicador => Numeros.FirstOrDefault(n => n.Medida == Medida);

    public string MensagemDoGrafico => Indicador is { } i ? Textos.SemGrafico(i, Resultado!, HipotesesDaConta) : "";

    /// <summary>A aba continua a mesma de uma venda para outra, e também na volta de outra página.</summary>
    public Aba Aba { get => _aba; set => Mudar(ref _aba, value); }

    public Apuracao? DoPeriodo => Resultado?.Periodos.FirstOrDefault(p => p.Periodo == Periodo);

    public bool TodosOsPeriodos
    {
        get => _todos;
        set
        {
            if (Mudar(ref _todos, value))
            {
                Avisar(nameof(Impostos));
                Avisar(nameof(RotuloDeTodos));
            }
        }
    }

    public string RotuloDeTodos => TodosOsPeriodos ? "Ver só o período escolhido" : "Ver todos os períodos";

    public Quadro? Impostos => !TemConta ? null : TodosOsPeriodos ? Quadro.DeTodos(Resultado!, Periodo) : Quadro.DosImpostos(Resultado!, Periodo);

    public Quadro? Comprador => TemConta ? Quadro.DoComprador(Resultado!, Periodo) : null;

    public string TituloDoComprador => Operacao is not { } op ? "" : op.CompradorEhEmpresa
        ? $"{op.Comprador.Nome()}, compra {(op.CompradorRevende ? "para revender ou produzir" : "para uso próprio")}"
        : op.Comprador.Nome();

    public string FraseDoComprador => TemConta ? Textos.FraseDoComprador(Resultado!, Operacao!, Periodo) : "";

    public bool VendeNoSimples => TemConta && Operacao!.Simples is not null;

    public Quadro? Das => VendeNoSimples ? Quadro.DoDas(Resultado!, Periodo) : null;

    /// <summary>A partir de quanto de compras, pelo valor da nota, vale pagar CBS e IBS fora do DAS.</summary>
    public string Empate
    {
        get
        {
            if (!VendeNoSimples)
            {
                return "";
            }
            var periodo = _tabelas.Periodos(HipotesesDaConta.InicioDaCobranca).First(p => p.Id == Periodo);
            if (periodo.EhTeste)
            {
                return "A escolha de pagar CBS e IBS fora do DAS começa junto com a cobrança. Escolha um período a partir dela.";
            }
            var icms = _tabelas.IcmsInterno(Operacao!.Origem).Valor;
            var c = decimal.Round(SimplesNacional.ComprasNaNotaParaEmpatar(Operacao.Simples!, periodo, HipotesesDaConta, _tabelas, icms), 1);
            var comIcms = _tabelas.Aliquotas(periodo, HipotesesDaConta).FatorIcmsIss.Valor == 0 ? "" : $" e com ICMS de {FormatoBr.Porcento(icms)} nas compras";
            var conta = c switch
            {
                >= 100 => "Pagar CBS e IBS fora do DAS não compensa só pelas compras.",
                <= 0 => "Pagar CBS e IBS fora do DAS compensa mesmo sem compras com crédito.",
                _ => $"Pagar CBS e IBS fora do DAS só compensa se as compras com crédito passarem de {FormatoBr.Porcento(c)} da receita, pelo valor da nota{comIcms}.",
            };
            return conta + " Vender para empresas que querem crédito cheio também pesa a favor, e não está nesta conta.";
        }
    }

    /// <summary>A conta que aparece é a de hoje, e não a do período escolhido.</summary>
    public bool ContaDeHoje
    {
        get => _contaDeHoje;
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

    public IReadOnlyList<LinhaNaTela> Memoria => !TemConta
        ? []
        : [.. Resultado!.MemoriaDe(PeriodoDaConta).Select(l => new LinhaNaTela(l))];

    /// <summary>A linha aberta, com as normas. Continua a mesma de uma conta para outra, enquanto a linha existir.</summary>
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

    /// <summary>Mostra a conta de um número, na primeira linha dele. O período vira o escolhido.</summary>
    public void AbrirConta(ContaPedida conta)
    {
        var hoje = conta.Periodo == CalculoHoje.Id;
        Periodo = hoje ? Periodo : conta.Periodo;
        ContaDeHoje = hoje;
        LinhaDaConta = Memoria.First(l => conta.Ids.Contains(l.Id)).Id;
    }

    public string ContaParaColar() => Exportacao.MemoriaEmTexto(Resultado!, PeriodoDaConta);

    /// <summary>O que a lei não resolveu e muda esta venda. Vem antes o que pesa mais no período escolhido.</summary>
    public IReadOnlyList<PontoEmAberto> Abertos => TemConta ? Textos.Abertos(Resultado!, Operacao!, HipotesesDaConta, Periodo) : [];

    public bool TemDuvida => Abertos.Count > 0;

    /// <summary>O de maior efeito vira o aviso.</summary>
    public PontoEmAberto? MaiorDuvida => Abertos.FirstOrDefault();

    public IReadOnlyList<PontoEmAberto> OutrasDuvidas => [.. Abertos.Skip(1)];

    /// <summary>O que dizer quando não há nenhum. Vazio quando há.</summary>
    public string NadaEmAberto => !TemConta ? "Esta venda ainda não tem conta." : Abertos.Count == 0 ? "Nenhum ponto em aberto muda o preço desta venda." : "";

    /// <summary>O número ao lado do nome da aba. Zero não aparece.</summary>
    public string ContagemDeAbertos => Abertos.Count is > 0 and var n ? $"{n}" : "";

    /// <summary>Troca a escolha de um ponto em aberto pela outra possível: na venda ou nas hipóteses.</summary>
    public void Trocar(string ponto)
    {
        if (!Formulario.Trocar(ponto))
        {
            Hipoteses.Trocar(ponto);
        }
    }

    public static string VersaoDoPrograma => typeof(SimuladorVM).Assembly.GetName().Version!.ToString(3);

    /// <summary>A última venda que deu certo, com as hipóteses dela: é o que se salva e o que se desfaz.</summary>
    public Caso Caso => new(Operacao!, HipotesesDaConta);

    private Hipoteses HipotesesDaConta { get; set; } = new();

    private string PeriodoDaConta => ContaDeHoje ? CalculoHoje.Id : Periodo;

    // Nos períodos de teste o preço não muda: a frase fala do começo da cobrança.
    private (string Principal, string Apoio) Frase => Resultado is null
        ? ("", "")
        : Textos.FraseEmDuas(Resultado, HipotesesDaConta, TemConta && Periodo is not ("2026" or "2027-01") ? Periodo : null);

    /// <summary>Quanto do IBS já é cobrado no período escolhido.</summary>
    public Transicao Transicao => Transicao.Em(Periodo, HipotesesDaConta, _tabelas);

    /// <summary>Quem salva, exporta, copia ou desfaz parte do que está digitado, e não da conta de um instante atrás.</summary>
    public void EmDia()
    {
        if (_pendente)
        {
            Calcular();
        }
    }

    /// <summary>Refaz a conta. Com campo errado, a anterior continua na tela.</summary>
    public void Calcular()
    {
        _pendente = false;
        var op = Formulario.Montar(Hipoteses.Atual);
        Desatualizado = op is null || Hipoteses.Erro.Length > 0;
        if (!Desatualizado)
        {
            Operacao = op;
            HipotesesDaConta = Hipoteses.Atual;
            Resultado = Comparador.Comparar(op!, HipotesesDaConta, _tabelas);
            Hipoteses.RevendeMonofasicos = Resultado.Avisos.Any(a => a.Codigo == "monofasico-revenda");
            if (TemConta && DoPeriodo is null)
            {
                // Mudou o início da cobrança: 2027 deixa de ter duas partes, ou volta a ter.
                _periodo = Textos.InicioDaCobranca(Resultado);
            }
            if (TemConta && Indicador is null)
            {
                _medida = Medida.Impostos;
            }
        }
        TrocarAConta("");
        var campo = _campo;
        _campo = "";
        Calculou?.Invoke(campo);
    }

    /// <summary>Falso quando o arquivo não é uma venda que o programa entenda: a da tela continua.</summary>
    public bool Abrir(string json)
    {
        if (ArquivoDeCaso.Ler(json, _tabelas) is not { } caso)
        {
            return false;
        }
        Carregar(caso);
        return true;
    }

    public void Carregar(Caso caso)
    {
        Hipoteses.Atual = caso.Hipoteses;
        Formulario.Carregar(caso.Operacao);
        _campo = "";
        Calcular();
    }

    /// <summary>A última conta válida, para salvar.</summary>
    public string ParaSalvar() => ArquivoDeCaso.Escrever(Caso);

    public byte[] Pdf(DateTime agora, byte[] normal, byte[] forte) =>
        RelatorioPdf.Gerar(Operacao!, HipotesesDaConta, Resultado!, Periodo, h => Comparador.Comparar(Operacao!, h, _tabelas), Identificar(agora), normal, forte);

    private Identificacao Identificar(DateTime agora)
    {
        var produto = Operacao!.Produto is { } codigo ? _tabelas.Busca.PorCodigo(codigo, Operacao.CategoriaDoSeletivo, Operacao.Classificacao) : null;
        return new(VersaoDoPrograma, _tabelas.Versao, agora)
        {
            Cliente = Relatorio.Cliente,
            Responsavel = Relatorio.Responsavel,
            Produto = produto?.Nome,
            Codigo = produto?.CodigoComSigla,
        };
    }

    public string TabelaParaColar() => Exportacao.TabelaParaColar(TodosOsPeriodos ? TabelaDoResultado.Montar(Resultado!) : TabelaDoResultado.Montar(Resultado!, Periodo));

    // Uma lista que troca de linhas esquece a escolhida, e recusa outra enquanto troca: a escolha some antes e volta depois.
    private void TrocarAConta(string oQueMudou)
    {
        var aberta = _linhaDaConta;
        _linhaDaConta = null;
        Avisar(oQueMudou);
        _linhaDaConta = aberta;
        Avisar(nameof(LinhaDaConta));
    }

    private void Esperar(string campo)
    {
        (_campo, _pendente) = (campo, true);
        PrecisaCalcular?.Invoke();
    }
}
