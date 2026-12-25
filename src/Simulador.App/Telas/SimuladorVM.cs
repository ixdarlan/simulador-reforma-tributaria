using System.Globalization;
using Simulador.App.Base;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

public enum Painel { Nenhum, Hipoteses, Tabelas, Sobre }

/// <summary>Uma linha da memória, com a conta e as normas.</summary>
public sealed record LinhaNaTela(string Titulo, string Conta, string Valor, string Situacao, IReadOnlyList<Fonte> Fontes);

/// <summary>A janela inteira, sem saber desenhar.</summary>
public sealed class SimuladorVM : Observavel
{
    public const string Versoes = "https://github.com/ixdarlan/simulador-reforma-tributaria/releases";

    private readonly TabelasEmbutidas _tabelas;
    private string _periodo = "2027-03", _busca = "", _recado = "";
    private bool _todos;
    private Painel _painel;
    private Medida _medida;

    public SimuladorVM(TabelasEmbutidas tabelas)
    {
        _tabelas = tabelas;
        Formulario = new FormularioVM(tabelas);
        Hipoteses = new HipotesesVM();
        Formulario.Mudou += () => PrecisaCalcular?.Invoke();
        Hipoteses.Mudou += () => PrecisaCalcular?.Invoke();
        Calcular();
    }

    /// <summary>A janela espera a pessoa parar de digitar e chama <see cref="Calcular"/>.</summary>
    public event Action? PrecisaCalcular;

    public FormularioVM Formulario { get; }

    public HipotesesVM Hipoteses { get; }

    public Operacao? Operacao { get; private set; }

    public Resultado? Resultado { get; private set; }

    /// <summary>Um campo está errado: o que aparece à direita é a última conta que deu certo.</summary>
    public bool Desatualizado { get; private set; }

    public bool TemConta => Resultado is { Periodos.Count: > 0 };

    /// <summary>Nos períodos de teste o preço não muda: a frase fala do começo da cobrança.</summary>
    public string Frase => Resultado is null
        ? ""
        : Textos.Frase(Resultado, HipotesesDaConta, TemConta && Periodo is not ("2026" or "2027-01") ? Periodo : null).Replace("R$ ", "R\u2060$\u00A0");

    /// <summary>O que foi trocado do padrão, para ninguém esquecer.</summary>
    public string Observacao => string.Join(" ", new[]
    {
        Desatualizado ? "Há um campo a corrigir. Abaixo está a última conta válida." : "",
        Textos.ForaDoPadrao(HipotesesDaConta) is { Count: > 0 } fora ? $"Hipóteses trocadas: {string.Join("; ", fora)}." : "",
    }.Where(t => t.Length > 0));

    public bool TemObservacao => Observacao.Length > 0;

    public string Periodo
    {
        get => _periodo;
        set
        {
            if (value is not null && value != _periodo)
            {
                _periodo = value;
                Avisar();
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

    public Apuracao? DoPeriodo => Resultado?.Periodos.FirstOrDefault(p => p.Periodo == Periodo);

    public string TituloDoPeriodo => Maiuscula(Textos.Longo(Periodo));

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

    public Quadro? Impostos => !TemConta ? null : TodosOsPeriodos ? Quadro.DeTodos(Resultado!) : Quadro.DosImpostos(Resultado!, Periodo);

    public IReadOnlyList<string> Avisos => TemConta ? [.. Resultado!.Avisos.Select(a => a.Texto)] : [];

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

    public IReadOnlyList<LinhaNaTela> Memoria =>
        [.. DoPeriodo?.Memoria.Select(l => new LinhaNaTela(l.Titulo, Textos.Conta(l), Textos.Valor(l), l.Situacao.Nome(), l.Fontes)) ?? []];

    public IReadOnlyList<PontoEmAberto> Abertos => TemConta ? Textos.Abertos(Resultado!, Operacao!, HipotesesDaConta) : [];

    public string RotuloDosAbertos => $"Em aberto ({Abertos.Count})";

    public bool NadaEmAberto => Abertos.Count == 0;

    /// <summary>Troca a escolha de um ponto em aberto pela outra possível: na venda ou nas hipóteses.</summary>
    public void Trocar(string ponto)
    {
        if (!Formulario.Trocar(ponto))
        {
            Hipoteses.Trocar(ponto);
        }
    }

    // Painéis.
    public Painel Painel
    {
        get => _painel;
        set
        {
            if (Mudar(ref _painel, value))
            {
                Avisar(nameof(VerHipoteses));
                Avisar(nameof(VerTabelas));
                Avisar(nameof(VerSobre));
            }
        }
    }

    public bool VerHipoteses => Painel == Painel.Hipoteses;

    public bool VerTabelas => Painel == Painel.Tabelas;

    public bool VerSobre => Painel == Painel.Sobre;

    /// <summary>O que acabou de acontecer: salvou, copiou ou não abriu.</summary>
    public string Recado { get => _recado; set => Mudar(ref _recado, value); }

    // Tabelas.
    public string BuscaNasTabelas
    {
        get => _busca;
        set
        {
            if (Mudar(ref _busca, value))
            {
                Avisar(nameof(ParametrosDasTabelas));
            }
        }
    }

    public IReadOnlyList<ParametroNaTela> ParametrosDasTabelas => [.. _tabelas.Todos.Select(p => new ParametroNaTela(p)).Where(p => p.Contem(BuscaNasTabelas))];

    public DateOnly DataDasTabelas => DateOnly.ParseExact(_tabelas.Versao, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public string RotuloDasTabelas => Rotulo(DataDasTabelas, DateOnly.FromDateTime(DateTime.Today));

    public bool TabelasAntigas => Antigas(DataDasTabelas, DateOnly.FromDateTime(DateTime.Today));

    public static string Rotulo(DateOnly versao, DateOnly hoje) => $"Tabelas de {FormatoBr.Data(versao)}{(Antigas(versao, hoje) ? ": procure versão nova" : "")}";

    public static bool Antigas(DateOnly versao, DateOnly hoje) => hoje.DayNumber - versao.DayNumber > 90;

    public static string VersaoDoPrograma => typeof(SimuladorVM).Assembly.GetName().Version!.ToString(3);

    public string Versao => $"Versão {VersaoDoPrograma}, com as tabelas de {FormatoBr.Data(DataDasTabelas)}.";

    public string Aviso => Textos.Aviso;

    private Hipoteses HipotesesDaConta { get; set; } = new();

    /// <summary>Refaz a conta. Com campo errado, a anterior continua na tela.</summary>
    public void Calcular()
    {
        var op = Formulario.Montar(Hipoteses.Atual);
        Desatualizado = op is null || Hipoteses.Erro.Length > 0;
        if (!Desatualizado)
        {
            Operacao = op;
            HipotesesDaConta = Hipoteses.Atual;
            Resultado = Comparador.Comparar(op!, HipotesesDaConta, _tabelas);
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
        Recado = "";
        Avisar();
    }

    public bool Abrir(string json)
    {
        if (ArquivoDeCaso.Ler(json, _tabelas) is not { } caso)
        {
            Recado = ArquivoDeCaso.NaoAbriu;
            return false;
        }
        Hipoteses.Atual = caso.Hipoteses;
        Formulario.Carregar(caso.Operacao);
        Calcular();
        return true;
    }

    /// <summary>A última conta válida, para salvar.</summary>
    public string ParaSalvar() => ArquivoDeCaso.Escrever(new Caso(Operacao!, HipotesesDaConta));

    public byte[] Pdf(DateTime agora, byte[] normal, byte[] forte) =>
        RelatorioPdf.Gerar(Operacao!, HipotesesDaConta, Resultado!, Periodo, new(VersaoDoPrograma, _tabelas.Versao, agora), normal, forte);

    public string TabelaParaColar() => Exportacao.TabelaParaColar(TodosOsPeriodos ? TabelaDoResultado.Montar(Resultado!) : TabelaDoResultado.Montar(Resultado!, Periodo));

    private static string Maiuscula(string texto) => char.ToUpperInvariant(texto[0]) + texto[1..];
}

/// <summary>Um valor da lei, como aparece na tela Tabelas.</summary>
public sealed record ParametroNaTela(ParametroListado Origem)
{
    private static readonly Dictionary<string, string> Nomes = new()
    {
        ["cbs"] = "CBS",
        ["ibsEstado"] = "IBS do estado",
        ["ibsMunicipio"] = "IBS do município",
        ["fatorIcmsIss"] = "ICMS e ISS que restam",
        ["parteDoIbs"] = "Parte do IBS cobrada",
        ["rateioEstado"] = "Parte do estado no IBS",
        ["rateioTotal"] = "Estado e município no IBS",
        ["redutorDoGoverno"] = "Redutor na venda ao governo",
        ["pis"] = "PIS",
        ["cofins"] = "Cofins",
        ["icms"] = "ICMS",
        ["fcp"] = "FCP",
        ["interestadual"] = "ICMS entre estados",
        ["cenario"] = "Cenário",
        ["seletivo"] = "Seletivo",
    };

    private static readonly Dictionary<string, string> Detalhes = new()
    {
        ["real"] = "no Lucro Real",
        ["presumido"] = "no Lucro Presumido",
        ["realCorte"] = "no Lucro Real, zero com corte",
        ["presumidoCorte"] = "no Presumido, zero com corte",
        ["zero"] = "alíquota zero",
        ["geral"] = "geral",
        ["reduzida"] = "para Norte, Nordeste, Centro-Oeste e ES",
        ["importado"] = "de produto importado",
        ["aereo"] = "frete aéreo",
        ["cgibs"] = "27,91%",
        ["teto"] = "26,5%",
        ["mantida"] = "29,2%",
        ["ibs"] = "IBS",
        ["cbs"] = "CBS",
        ["cachaca"] = "cachaça",
    };

    public string Assunto => Origem.Assunto;

    public string Id => Origem.Id;

    /// <summary>"ICMS, SP" no lugar de "icms.SP". O ano não entra: a vigência está ao lado.</summary>
    public string Nome
    {
        get
        {
            var partes = Id.Split('.');
            return string.Join(", ", partes.Skip(1).Where(p => !char.IsAsciiDigit(p[0])).Select(p => Detalhes.GetValueOrDefault(p, p.Replace('-', ' '))).Prepend(Nomes.GetValueOrDefault(partes[0], partes[0])));
        }
    }

    public string Valor => Origem.Unidade == Operando.Porcentagem ? FormatoBr.Porcento(Origem.Valor) : $"{FormatoBr.Numero(Origem.Valor)} {Origem.Unidade}";

    public string Vigencia => $"{FormatoBr.Data(Origem.De)} a {FormatoBr.Data(Origem.Ate)}";

    public string Situacao => Origem.Situacao.Nome();

    public string Regra => Origem.Regra;

    public IReadOnlyList<Fonte> Fontes => Origem.Fontes;

    public bool Contem(string texto) => texto.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(p =>
        $"{Assunto} {Nome} {Regra} {Situacao} {Valor} {string.Join(' ', Fontes.Select(f => f.Norma))}".Contains(p, StringComparison.CurrentCultureIgnoreCase));
}
