using System.Runtime.CompilerServices;
using Simulador.App.Base;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>As linhas da lista de PIS e Cofins. Os cinco últimos têm o nome de <see cref="PisCofinsHoje"/>.</summary>
public enum EscolhaDaRevenda { NaoSei, Atacado, Varejo }

public enum EscolhaDaAtividade { NaoSei, Fabricante, Atacado, Varejo }

public enum EscolhaDaZonaFranca { NaoSei, Sim, Nao }

public enum EscolhaDaLista { NaoSei, Sim, Nao }

public enum EscolhaDoPisCofins { PelaRegra, DaLei, ComoNaEfd, Normal, Zero, ZeroComCorte, Informado, Cumulativo }

/// <summary>O erro de cada campo. Campo certo devolve texto vazio.</summary>
public sealed class ErrosDoFormulario(Dictionary<string, string> erros)
{
    public string this[string campo] => erros.GetValueOrDefault(campo, "");

    /// <summary>O nome de cada campo errado, na ordem da tela.</summary>
    public IReadOnlyList<string> Campos => [.. FormularioVM.NomesDosCampos.Where(n => erros.ContainsKey(n.Key)).Select(n => n.Value)];

    /// <summary>"o campo Valor", para o fim de "Corrija". Sem campo errado na página, o erro está nas hipóteses.</summary>
    public static string Dizer(IReadOnlyList<string> campos) => campos.Count switch
    {
        0 => "a CBS e o IBS em Hipóteses",
        1 => $"o campo {campos[0]}",
        _ => $"os campos {Textos.Lista(campos)}",
    };
}

/// <summary>De quem o formulário pergunta.</summary>
public enum Lados { Ambos, QuemVende, QuemCompra }

/// <summary>A venda, como a pessoa a digita.</summary>
public sealed class FormularioVM : Observavel
{
    public const string NaoEntendi = "Não entendi este número. Exemplo: 1.234,56.";
    public const string Integral = "tributação integral";
    private const string RegraGeral = "000001";

    /// <summary>Todo campo que pode dar erro, na ordem e com o nome que tem na tela.</summary>
    public static readonly IReadOnlyDictionary<string, string> NomesDosCampos = new Dictionary<string, string>
    {
        ["Valor"] = "Valor",
        ["Revenda"] = "Atacado ou varejo",
        ["Frete"] = "Frete",
        ["Seguro"] = "Seguro",
        ["Outras"] = "Outras",
        ["Desconto"] = "Desconto",
        ["Receita12Meses"] = "Receita em 12 meses",
        ["ReceitaDoMes"] = "Receita do mês",
        ["Icms"] = "ICMS",
        ["Fcp"] = "FCP",
        ["ReducaoDaBase"] = "Redução",
        ["Ipi"] = "IPI",
        ["Iss"] = "ISS",
        ["PisCofins"] = "PIS e Cofins",
        ["Pis"] = "PIS",
        ["Cofins"] = "Cofins",
    };

    /// <summary>O imposto que o Simples esconde continua no formulário: a empresa pode mudar de regime, e ele volta à conta.</summary>
    private readonly bool _guardaTudo;
    private Lados _pede;
    private readonly TabelasEmbutidas _tabelas;
    private readonly BuscaDeProdutos _busca;
    private readonly Dictionary<string, string> _textos = new()
    {
        ["Valor"] = "1.000,00",
        ["Frete"] = "",
        ["Seguro"] = "",
        ["Outras"] = "",
        ["Desconto"] = "",
        ["Icms"] = "",
        ["Fcp"] = "",
        ["ReducaoDaBase"] = "",
        ["Iss"] = "5,00",
        ["Ipi"] = "",
        ["Pis"] = "1,65",
        ["Cofins"] = "7,60",
        ["Receita12Meses"] = "600.000,00",
        ["ReceitaDoMes"] = "50.000,00",
    };

    private bool _servico, _importado, _icmsInformado, _detalhes, _buscaAberta;
    private bool _revende = true;
    private RegimeVendedor _vendedor = RegimeVendedor.LucroReal;
    private PapelDoVendedor _papel;
    private TipoComprador _comprador;
    private AnexoSimples _anexo;
    private PisCofinsHoje _pisCofins;
    private string? _marcaDoPisCofins;
    private (string Marca, PisCofinsHoje Modo)? _daEfd;
    private TipoDeRevenda? _revenda;
    private readonly IdentificacaoVM? _relatorio;
    private AtividadeDoComprador? _atividade;
    private (string? Regra, string? DaEfd, IReadOnlyList<Opcao<EscolhaDoPisCofins>> Lista)? _escolhasDoPisCofins;
    private ServicoSemIss? _semIss;
    private string _origem = "SP", _destino = "SP", _textoDaBusca = "";
    private ProdutoEncontrado? _produto;
    private Classificacao _tributacao;
    private IReadOnlyList<ProdutoEncontrado> _achados = [];
    private decimal? _icmsInterestadual;
    private (string? Produto, IReadOnlyList<Classificacao> Lista)? _tributacoes;

    /// <param name="nomeDoValor">Como o primeiro campo se chama na tela. Em Preço para sobrar, ele é o que sobra.</param>
    /// <param name="titulo">O que vem no alto do formulário.</param>
    /// <param name="pede">Na empresa, um dos lados é ela mesma, e não se pergunta de novo.</param>
    public FormularioVM(TabelasEmbutidas tabelas, string nomeDoValor = "Valor", string titulo = "O que você vende", Lados pede = Lados.Ambos)
    {
        (_pede, _guardaTudo) = (pede, pede == Lados.QuemCompra);
        (NomeDoValor, Titulo) = (nomeDoValor, titulo);
        _tabelas = tabelas;
        _busca = tabelas.Busca;
        _tributacao = tabelas.Classificacao(RegraGeral);
        SugerirIcms();
    }

    /// <summary>Alguma coisa mudou: hora de refazer a conta. Leva o nome do campo quando é texto digitado.</summary>
    public event Action<string>? Mudou;

    /// <summary>Só o formulário de Uma venda, que sai em PDF, pede a identificação.</summary>
    public IdentificacaoVM? Relatorio
    {
        get => _relatorio;
        init
        {
            _relatorio = value;
            if (value is not null)
            {
                value.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(IdentificacaoVM.Aberta))
                    {
                        Avisar(nameof(IdentificacaoAberta));
                    }
                };
            }
        }
    }

    public bool PedeIdentificacao => Relatorio is not null;

    public bool IdentificacaoAberta => Relatorio is { Aberta: true };

    public static IReadOnlyList<Opcao<RegimeVendedor>> Vendedores { get; } = [.. Enum.GetValues<RegimeVendedor>().Select(v => new Opcao<RegimeVendedor>(v, v.Nome()))];

    public static IReadOnlyList<Opcao<TipoComprador>> Compradores { get; } =
    [
        new(TipoComprador.ConsumidorFinal, "Consumidor final"),
        new(TipoComprador.LucroReal, "Lucro Real"),
        new(TipoComprador.LucroPresumido, "Lucro Presumido"),
        new(TipoComprador.SimplesNacional, "Simples Nacional"),
        new(TipoComprador.Governo, "Governo"),
    ];

    public static IReadOnlyList<Opcao<bool>> UsosDaCompra { get; } =
    [
        new(true, "Revenda ou insumo", "Vai revender ou usar na produção"),
        new(false, "Uso próprio", "Fica com o produto"),
    ];

    public static IReadOnlyList<Opcao<PapelDoVendedor>> Papeis { get; } = [.. Enum.GetValues<PapelDoVendedor>().Select(v => new Opcao<PapelDoVendedor>(v, v.Nome()))];

    private const string PisCofinsDaPessoa = "manual";

    public static IReadOnlyList<Opcao<PisCofinsHoje>> OpcoesDePisCofins { get; } =
    [
        new(PisCofinsHoje.Normal, "Normal do regime"),
        new(PisCofinsHoje.Cumulativo, "Cumulativo", "3,65%, sem crédito, mesmo no Lucro Real"),
        new(PisCofinsHoje.Zero, "Alíquota zero"),
        new(PisCofinsHoje.ZeroComCorte, "Zero com o corte", "Desde 2026, a lei cobra 10% da alíquota normal"),
        new(PisCofinsHoje.Informado, "Informar", "Digitar as duas alíquotas"),
    ];

    private static readonly Opcao<AnexoSimples>[] AnexosDeMercadoria =
        [new(AnexoSimples.I, "I, comércio"), new(AnexoSimples.II, "II, indústria")];

    private static readonly Opcao<AnexoSimples>[] AnexosDeServico =
    [
        new(AnexoSimples.III, "III, serviços"),
        new(AnexoSimples.IV, "IV, sem a CPP", "Limpeza, vigilância, obras e advocacia: a contribuição patronal é paga à parte"),
        new(AnexoSimples.V, "V, serviços técnicos"),
    ];

    public IReadOnlyList<Opcao<AnexoSimples>> Anexos => Servico ? AnexosDeServico : AnexosDeMercadoria;

    public IReadOnlyList<string> Estados => _tabelas.Estados;

    public string Valor { get => Texto(); set => Gravar(value); }

    public string Frete { get => Texto(); set => Gravar(value); }

    public string Seguro { get => Texto(); set => Gravar(value); }

    public string Outras { get => Texto(); set => Gravar(value); }

    public string Desconto { get => Texto(); set => Gravar(value); }

    public string Icms { get => Texto(); set => Informar(value); }

    public string Fcp { get => Texto(); set => Informar(value); }

    public string ReducaoDaBase { get => Texto(); set => Gravar(value); }

    public string Iss { get => Texto(); set => Gravar(value); }

    public string Ipi { get => Texto(); set => Gravar(value); }

    public string Pis { get => Texto(); set => GravarAliquota(value); }

    public string Cofins { get => Texto(); set => GravarAliquota(value); }

    public string Receita12Meses { get => Texto(); set => Gravar(value); }

    public string ReceitaDoMes { get => Texto(); set => Gravar(value); }

    public bool IcmsInformado => _icmsInformado;

    /// <summary>De onde veio o ICMS que está no campo, e quando desconfiar dele.</summary>
    public string NotaDoIcms
    {
        get
        {
            if (_icmsInformado)
            {
                return "ICMS informado por você.";
            }
            var aliquota = FormatoBr.Porcento(IcmsSugerido().Icms);
            return Servico
                ? $"{aliquota} é a sugestão para {Destino}. O estado pode ter alíquota própria."
                : $"{aliquota} é o ICMS padrão de {Destino}. Troque se o produto tiver outra alíquota.";
        }
    }

    public bool Servico
    {
        get => _servico;
        set => MudarTipo(value, servico: true);
    }

    public bool Mercadoria { get => !Servico; set => MudarTipo(value, servico: false); }

    /// <summary>Frete, seguro, outras despesas e desconto estão na tela.</summary>
    public bool Detalhes
    {
        get => _detalhes;
        set
        {
            if (Mudar(ref _detalhes, value))
            {
                Avisar(nameof(AcaoDosDetalhes));
            }
        }
    }

    public string AcaoDosDetalhes => Detalhes ? "Tirar" : "Adicionar";

    // O que o serviço paga hoje.
    public bool PagaIss { get => _semIss is null; set => MudarImposto(value, null); }

    public bool PagaIcms { get => _semIss == ServicoSemIss.Icms; set => MudarImposto(value, ServicoSemIss.Icms); }

    public bool PagaNenhum { get => _semIss == ServicoSemIss.Nenhum; set => MudarImposto(value, ServicoSemIss.Nenhum); }

    public string ExplicacaoDoServico => Regra?.Explicacao ?? "";

    public bool TemExplicacaoDoServico => Regra is not null;

    public bool ProdutoImportado { get => _importado; set => Escolher(ref _importado, value); }

    public bool CompradorRevende { get => _revende; set => Escolher(ref _revende, value); }

    public RegimeVendedor Vendedor { get => _vendedor; set => Escolher(ref _vendedor, value); }

    public PapelDoVendedor Papel { get => _papel; set => Escolher(ref _papel, value); }

    // O WPF trata nulo como "nada escolhido": a falta de resposta precisa de um valor próprio.
    public EscolhaDaRevenda RevendaEscolhida
    {
        get => _revenda is { } r ? (EscolhaDaRevenda)((int)r + 1) : EscolhaDaRevenda.NaoSei;
        set => Escolher(ref _revenda, value == EscolhaDaRevenda.NaoSei ? null : (TipoDeRevenda)((int)value - 1));
    }

    public EscolhaDaAtividade AtividadeEscolhida
    {
        get => _atividade is { } a ? (EscolhaDaAtividade)((int)a + 1) : EscolhaDaAtividade.NaoSei;
        set => Escolher(ref _atividade, value == EscolhaDaAtividade.NaoSei ? null : (AtividadeDoComprador)((int)value - 1));
    }

    /// <summary>"Sim" deixa a venda com o que a EFD declarou. "Não" devolve o produto à regra.</summary>
    public EscolhaDaZonaFranca ZonaFrancaEscolhida
    {
        get => EscolhaDaZonaFranca.NaoSei;
        set
        {
            if (value != EscolhaDaZonaFranca.NaoSei && VerZonaFranca)
            {
                if (value == EscolhaDaZonaFranca.Sim)
                {
                    _marcaDoPisCofins = "operacao.zonaFranca";
                }
                else
                {
                    (_marcaDoPisCofins, _pisCofins) = (null, PisCofinsHoje.Normal);
                }
                AvisarTudo();
                Mudou?.Invoke(nameof(PisCofins));
            }
        }
    }

    public static IReadOnlyList<Opcao<EscolhaDaRevenda>> Revendas { get; } =
        [new(EscolhaDaRevenda.NaoSei, "Não sei"), new(EscolhaDaRevenda.Atacado, "Atacado"), new(EscolhaDaRevenda.Varejo, "Varejo")];

    public static IReadOnlyList<Opcao<EscolhaDaAtividade>> Atividades { get; } =
        [new(EscolhaDaAtividade.NaoSei, "Não sei"), new(EscolhaDaAtividade.Fabricante, "Fabricante"), new(EscolhaDaAtividade.Atacado, "Atacadista"), new(EscolhaDaAtividade.Varejo, "Varejista")];

    public static IReadOnlyList<Opcao<EscolhaDaLista>> RespostasDaLista { get; } =
        [new(EscolhaDaLista.NaoSei, "Não sei"), new(EscolhaDaLista.Sim, "Sim"), new(EscolhaDaLista.Nao, "Não")];

    public static IReadOnlyList<Opcao<EscolhaDaZonaFranca>> RespostasDaZonaFranca { get; } =
        [new(EscolhaDaZonaFranca.NaoSei, "Não sei"), new(EscolhaDaZonaFranca.Sim, "Sim"), new(EscolhaDaZonaFranca.Nao, "Não")];

    // O tipo de monofásico cuja regra está valendo. Nulo quando vale uma escolha da pessoa ou o benefício daquela venda.
    private string? TipoDoMonofasico => !ForaDoSimples || RegraDoProduto is not { Tipo: { } tipo, Confirmar: var confirmar } ? null
        : PisCofinsEscolhido switch
        {
            EscolhaDoPisCofins.PelaRegra when !confirmar => tipo,
            EscolhaDoPisCofins.DaLei => tipo,
            EscolhaDoPisCofins.ComoNaEfd when _marcaDoPisCofins?.StartsWith("declarado", StringComparison.Ordinal) == true => tipo,
            _ => null,
        };

    public bool VerRevenda => Papel == PapelDoVendedor.Revende && TipoDoMonofasico is not null;

    /// <summary>No Simples, os impostos de hoje não aparecem, mas em bebidas o atacado ou varejo muda o DAS.</summary>
    public bool VerRevendaNoSimples => NoSimples && Papel == PapelDoVendedor.Revende && ValeNoSimples("bebidasFrias");

    /// <summary>No Simples, quem fabrica ou importa autopeça paga à parte uma alíquota que muda com o que o comprador faz.</summary>
    public bool VerAtividadeNoSimples => NoSimples && VerUsoDaCompra && CompradorRevende && Papel != PapelDoVendedor.Revende && ValeNoSimples("autopecas");

    /// <summary>No Simples, só o monofásico muda a conta: a regra dele que o código não decide precisa ser perguntada.</summary>
    public bool VerNaListaNoSimples => NoSimples && RegraDoProduto is { Tipo: not null, Confirmar: true };

    /// <summary>As mesmas respostas de fora do Simples: "Sim" é "É o da lei", e "Não", a alíquota comum.</summary>
    public EscolhaDaLista NaListaEscolhida
    {
        get => PisCofinsEscolhido switch
        {
            EscolhaDoPisCofins.DaLei => EscolhaDaLista.Sim,
            EscolhaDoPisCofins.PelaRegra or EscolhaDoPisCofins.ComoNaEfd => EscolhaDaLista.NaoSei,
            _ => EscolhaDaLista.Nao,
        };
        set
        {
            if (value != NaListaEscolhida)
            {
                PisCofinsEscolhido = value switch
                {
                    EscolhaDaLista.Sim => EscolhaDoPisCofins.DaLei,
                    EscolhaDaLista.Nao => EscolhaDoPisCofins.Normal,
                    _ => EscolhaDoPisCofins.PelaRegra,
                };
            }
        }
    }

    // A regra do monofásico do tipo dado vale nesta venda: a que pede confirmação, só confirmada.
    private bool ValeNoSimples(string tipo) =>
        RegraDoProduto is { } regra && regra.Tipo == tipo && (!regra.Confirmar || PisCofinsEscolhido == EscolhaDoPisCofins.DaLei);

    public bool VerAtividade => VerUsoDaCompra && CompradorRevende && TipoDoMonofasico switch
    {
        "bebidasFrias" => Papel != PapelDoVendedor.Revende || _revenda == TipoDeRevenda.Atacado,
        "autopecas" => Papel != PapelDoVendedor.Revende,
        _ => false,
    };

    public bool VerZonaFranca => Papel != PapelDoVendedor.Revende && _marcaDoPisCofins == "declarado.05" && TipoDoMonofasico is "perfumaria" or "autopecas" or "pneus";

    public TipoComprador Comprador { get => _comprador; set => Escolher(ref _comprador, value); }

    public AnexoSimples Anexo
    {
        get => _anexo;
        set
        {
            // Quando a lista de anexos troca, a caixa devolve por um instante o anexo antigo.
            if (Anexos.Any(a => a.Valor == value))
            {
                Escolher(ref _anexo, value);
            }
        }
    }

    /// <summary>Mudar aqui é escolha da pessoa: vale mais que a regra do produto.</summary>
    public PisCofinsHoje PisCofins
    {
        get => _pisCofins;
        set
        {
            if (value != _pisCofins)
            {
                (_pisCofins, _marcaDoPisCofins) = (value, PisCofinsDaPessoa);
                AvisarTudo();
            }
        }
    }

    /// <summary>O que a lista de PIS e Cofins mostra: a regra, o que veio da EFD ou a escolha da pessoa.</summary>
    public EscolhaDoPisCofins PisCofinsEscolhido
    {
        get => _marcaDoPisCofins switch
        {
            null when _pisCofins == PisCofinsHoje.Normal => EscolhaDoPisCofins.PelaRegra,
            null or PisCofinsDaPessoa => Enum.Parse<EscolhaDoPisCofins>($"{_pisCofins}"),
            { } m when DaEfd(m) => EscolhaDoPisCofins.ComoNaEfd,
            _ => EscolhaDoPisCofins.DaLei,
        };
        set
        {
            if (value == PisCofinsEscolhido)
            {
                return;
            }
            (_marcaDoPisCofins, _pisCofins) = value switch
            {
                EscolhaDoPisCofins.PelaRegra => (null, PisCofinsHoje.Normal),
                EscolhaDoPisCofins.DaLei => (RegraDoProduto?.Id, PisCofinsHoje.Normal),
                EscolhaDoPisCofins.ComoNaEfd when _daEfd is { } efd => (efd.Marca, efd.Modo),
                EscolhaDoPisCofins.ComoNaEfd => (_marcaDoPisCofins, _pisCofins),
                _ => (PisCofinsDaPessoa, Enum.Parse<PisCofinsHoje>($"{value}")),
            };
            AvisarTudo();
        }
    }

    /// <summary>A mesma lista enquanto nada muda, para a caixa não perder a seleção.</summary>
    public IReadOnlyList<Opcao<EscolhaDoPisCofins>> EscolhasDoPisCofins
    {
        get
        {
            var regra = RegraDoProduto;
            if (_escolhasDoPisCofins is not { } feita || feita.Regra != regra?.Id || feita.DaEfd != _daEfd?.Marca)
            {
                _escolhasDoPisCofins = feita = (regra?.Id, _daEfd?.Marca, ListarEscolhas(regra));
            }
            return feita.Lista;
        }
    }

    public string Origem { get => _origem; set => MudarEstado(ref _origem, value); }

    public string Destino { get => _destino; set => MudarEstado(ref _destino, value); }

    public bool NoSimples => Vendedor == RegimeVendedor.SimplesNacional;

    public bool ForaDoSimples => !NoSimples;

    public Lados Pede
    {
        get => _pede;
        internal set
        {
            if (Mudar(ref _pede, value))
            {
                Avisar();
            }
        }
    }

    public bool PedeQuemVende => Pede != Lados.QuemCompra;

    private bool _vendedorPessoa;

    /// <summary>Quem vende não tem CNPJ: a compra veio assim da nota, e não há regime a escolher.</summary>
    public bool VendedorPessoa => _vendedorPessoa;

    public bool PedeRegimeDeQuemVende => PedeQuemVende && !VendedorPessoa;

    /// <summary>O anexo e a receita de quem vende. Na empresa, estão na Visão geral.</summary>
    public bool VerODas => NoSimples && PedeQuemVende;

    public bool PedeQuemCompra => Pede != Lados.QuemVende;

    /// <summary>A do mês só muda a conta de quem vende aqui.</summary>
    public bool PedeAReceitaDoMes => Pede == Lados.Ambos;

    public string TituloDosLados => Pede switch { Lados.QuemVende => "De quem a empresa compra", Lados.QuemCompra => "Para quem a empresa vende", _ => "Quem vende e quem compra" };

    public string NomeDoPapel => Pede == Lados.QuemVende ? "Ele é" : "Você é";

    public bool VerImpostoDoServico => Servico && ForaDoSimples;

    public bool VerIcms => ForaDoSimples && (Mercadoria || PagaIcms);

    public bool VerIss => VerImpostoDoServico && PagaIss;

    public bool VerEstados => Mercadoria || VerIcms;

    public bool VerIpi => Mercadoria && ForaDoSimples && Papel != PapelDoVendedor.Revende;

    public bool VerPisCofins => ForaDoSimples && PisCofins == PisCofinsHoje.Informado;

    public bool VerImportado => Mercadoria && ForaDoSimples && Origem != Destino;

    public bool VerUsoDaCompra => Comprador is TipoComprador.LucroReal or TipoComprador.LucroPresumido or TipoComprador.SimplesNacional;

    public string TextoDaBusca
    {
        get => _textoDaBusca;
        set
        {
            if (Mudar(ref _textoDaBusca, value))
            {
                // O achado que continua na lista é o mesmo objeto: o WPF perde a leitura de um igual (ver LinhaRefeita).
                Achados = Buscando ? [.. _busca.Buscar(value).Select(p => Achados.FirstOrDefault(p.Equals) ?? p)] : [];
                BuscaAberta = true;
                AvisarABusca();
            }
        }
    }

    public IReadOnlyList<ProdutoEncontrado> Achados
    {
        get => _achados;
        private set => Mudar(ref _achados, value);
    }

    /// <summary>Falso quando a pessoa foi para outro lugar: a lista fecha e o texto fica.</summary>
    public bool BuscaAberta
    {
        get => _buscaAberta;
        set
        {
            if (Mudar(ref _buscaAberta, value))
            {
                AvisarABusca();
            }
        }
    }

    public bool ListaAberta => BuscaAberta && Buscando;

    public bool MostrarAchados => ListaAberta && Achados.Count > 0;

    public bool NadaEncontrado => ListaAberta && Achados.Count == 0;

    public string SemAchado => $"Não achei \"{TextoDaBusca.Trim()}\". Tente o código {(Servico ? "NBS que está na nota de serviço" : "NCM que está na nota de compra")}.";

    public ProdutoEncontrado? Produto
    {
        get => _produto;
        set
        {
            if (value is not null && value.Servico != Servico)
            {
                TrocarTipo(value.Servico);
            }
            if (value?.Codigo != _produto?.Codigo)
            {
                EsquecerDoProdutoAnterior();
            }
            _produto = value;
            _tributacao = value?.Classificacao ?? _tabelas.Classificacao(RegraGeral);
            _textoDaBusca = "";
            _achados = [];
            SeguirARegra();
            AtualizarIcms();
            AvisarTudo();
        }
    }

    public bool TemProduto => Produto is not null;

    /// <summary>"1006.30, sem CBS e IBS", ao lado do nome nas buscas.</summary>
    public static string Detalhar(ProdutoEncontrado p) => $"{p.CodigoFormatado}, {Resumir(p.Classificacao, p.Seletivo)}";

    /// <summary>O que a busca mostra embaixo do campo, para quem não vê a lista.</summary>
    public string BuscaEmVoz => !ListaAberta ? "" : NadaEncontrado ? SemAchado : $"{Achados.Count} na lista. Seta para baixo para escolher";

    /// <summary>"NCM 1006.30", embaixo do campo.</summary>
    public string CodigoDoProduto => Produto?.CodigoComSigla ?? "";

    public string NomeDoItem => Servico ? "Serviço" : "Produto";

    /// <summary>O produto escolhido ou, sem ele, o que dá para procurar.</summary>
    public string DicaDaBusca => Produto?.Nome ?? (Servico ? "Nome ou NBS" : "Nome ou NCM");

    public string NomeDaBusca => Produto is null ? $"{NomeDoItem}: buscar por nome, NCM ou NBS" : $"{NomeDoItem}: {Produto.Nome}";

    /// <summary>O nome curto é do programa. O da tabela, que é o que vale para a lei, aparece ao passar o mouse.</summary>
    public string TextoDaTabela => Produto?.NomeInteiro ?? NomeDaBusca;

    /// <summary>As tributações que cabem no produto ou, sem produto, todas as que o programa calcula.</summary>
    public IReadOnlyList<Classificacao> Tributacoes
    {
        get
        {
            // A mesma lista enquanto o produto for o mesmo: trocar de lista faz a caixa perder a escolha.
            if (_tributacoes is not { } atual || atual.Produto != Produto?.Codigo || !atual.Lista.Contains(_tributacao))
            {
                IEnumerable<Classificacao> lista = Produto is { } p
                    ? _busca.Tributacoes(p.Codigo).Append(_tributacao).DistinctBy(c => c.Codigo)
                    : _tabelas.Classificacoes.Where(c => c.TemConta || c == _tributacao).OrderBy(c => c.Codigo, StringComparer.Ordinal);
                _tributacoes = atual = (Produto?.Codigo, [.. lista]);
            }
            return atual.Lista;
        }
    }

    public Classificacao Tributacao
    {
        get => _tributacao;
        set
        {
            // A caixa manda nulo por um instante quando a lista troca.
            if (value is not null && value != _tributacao)
            {
                // Dois produtos com o mesmo código têm nomes diferentes: com a regra do pão francês, o produto é o pão francês.
                _produto = _produto is { } p ? _busca.PorCodigo(p.Codigo, p.Seletivo?.Id, value.Codigo) : null;
                Escolher(ref _tributacao, value);
            }
        }
    }

    /// <summary>"sem CBS e IBS", "redução de 60%" ou "tributação integral".</summary>
    public static string Resumir(Classificacao c, ProdutoDoSeletivo? seletivo)
    {
        var regra = c switch
        {
            { TemConta: false } => "ainda sem cálculo",
            { ReducaoCbs: 0, ReducaoIbs: 0 } => Integral,
            { ReducaoCbs: 100, ReducaoIbs: 100 } => "sem CBS e IBS",
            _ when c.ReducaoCbs == c.ReducaoIbs => $"redução de {FormatoBr.Porcento(c.ReducaoCbs)}",
            _ => $"redução de {FormatoBr.Porcento(c.ReducaoCbs)} na CBS e {FormatoBr.Porcento(c.ReducaoIbs)} no IBS",
        };
        return seletivo switch
        {
            null => regra,
            { Aliquota: { } a } => $"{regra} e Seletivo de {FormatoBr.Porcento(a.Valor)}",
            _ => $"{regra} e Seletivo ainda sem cálculo",
        };
    }

    public string NomeDoValor { get; }

    /// <summary>Em Comparar, diz que os campos são os de B.</summary>
    public string Titulo { get; }

    /// <summary>Só em Comparar: as compras, que abatem o imposto dos dois lados.</summary>
    public ComprasDaComparacaoVM? Compras { get; init; }

    public bool PedeCompras => Compras is not null;

    /// <summary>Os campos errados, com o nome que está na tela.</summary>
    public IReadOnlyList<string> CamposErrados => [.. Erros.Campos.Select(c => c == NomesDosCampos["Valor"] ? NomeDoValor : c)];

    /// <summary>O que está errado em cada campo.</summary>
    public ErrosDoFormulario Erros { get; private set; } = new([]);

    /// <summary>Zera o frete e os outros. Escondido, o valor continuaria na conta sem ninguém ver.</summary>
    public void TirarDetalhes()
    {
        (Frete, Seguro, Outras, Desconto) = ("", "", "", "");
        Detalhes = false;
    }

    public void VoltarAoPadraoDoEstado()
    {
        SugerirIcms();
        AvisarTudo();
    }

    /// <summary>Troca o que está em aberto por causa do produto. Falso quando o ponto não é do formulário.</summary>
    public bool Trocar(string ponto)
    {
        if (ponto == Regra?.Ponto)
        {
            MudarImposto(true, PagaIcms ? ServicoSemIss.Nenhum : ServicoSemIss.Icms);
            return true;
        }
        if (_tabelas.DuvidaDoProduto(Produto?.Codigo) is { } duvida && ponto == duvida.Ponto)
        {
            Tributacao = _tabelas.Classificacao(Tributacao.Codigo == duvida.Classificacao ? RegraGeral : duvida.Classificacao);
            return true;
        }
        return false;
    }

    /// <summary>A venda pronta para o motor, ou nulo quando algum campo está errado.</summary>
    public Operacao? Montar(Hipoteses h)
    {
        var erros = new Dictionary<string, string>();
        decimal Ler(string campo, bool visivel = true)
        {
            var texto = _textos[campo].Trim();
            if (!visivel || texto.Length == 0)
            {
                return 0;
            }
            if (FormatoBr.Ler(texto) is { } numero)
            {
                return numero;
            }
            erros[campo] = NaoEntendi;
            return 0;
        }

        var op = new Operacao
        {
            Tipo = Servico ? TipoOperacao.Servico : TipoOperacao.Mercadoria,
            SemIss = Servico && Completo ? _semIss : null,
            Valor = Ler("Valor"),
            Frete = Ler("Frete"),
            Seguro = Ler("Seguro"),
            Outras = Ler("Outras"),
            Desconto = Ler("Desconto"),
            Vendedor = Vendedor,
            VendedorNaoContribuinte = VendedorPessoa,
            Papel = Mercadoria ? Papel : PapelDoVendedor.Revende,
            Revenda = Mercadoria && Papel == PapelDoVendedor.Revende ? _revenda : null,
            AtividadeDoComprador = Mercadoria && VerUsoDaCompra ? _atividade : null,
            ProdutoImportado = VerImportado && ProdutoImportado,
            Comprador = Comprador,
            CompradorRevende = VerUsoDaCompra && CompradorRevende,
            Origem = Origem,
            Destino = Destino,
            Classificacao = Tributacao.Codigo,
            Produto = Produto?.Codigo,
            CategoriaDoSeletivo = Produto?.Seletivo?.Id,
            Hoje = new TributosDeHoje
            {
                Icms = Ler("Icms", TemIcms),
                IcmsInterestadual = _icmsInterestadual,
                Fcp = Ler("Fcp", TemIcms),
                ReducaoDaBase = Ler("ReducaoDaBase", TemIcms),
                Ipi = Ler("Ipi", Mercadoria && Completo && Papel != PapelDoVendedor.Revende),
                Iss = Ler("Iss", Servico && Completo && PagaIss),
                PisCofins = VendedorPessoa ? PisCofinsHoje.Zero : Completo ? PisCofins : PisCofinsHoje.Normal,
                // A marca da empresa salva antes é deduzida na hora: nunca vai para o arquivo.
                RegraDoPisCofins = (Completo || VerNaListaNoSimples) && _marcaDoPisCofins != "declarado.antigo" ? _marcaDoPisCofins : null,
                PisInformado = Ler("Pis", Completo && PisCofins == PisCofinsHoje.Informado),
                CofinsInformado = Ler("Cofins", Completo && PisCofins == PisCofinsHoje.Informado),
            },
            Simples = NoSimples ? new DadosDoSimples(Anexo, Ler("Receita12Meses"), Ler("ReceitaDoMes")) : null,
        };
        foreach (var erro in Validador.Validar(op, h).Where(e => e.Campo != "Cenario"))
        {
            erros.TryAdd(erro.Campo, erro.Texto);
        }
        Erros = new(erros);
        Avisar(nameof(Erros));
        return erros.Count > 0 ? null : op;
    }

    /// <summary>Preenche a tela com uma venda guardada.</summary>
    public void Carregar(Operacao op)
    {
        static string N(decimal v) => v == 0 ? "" : FormatoBr.Aliquota(v);
        _servico = op.Tipo == TipoOperacao.Servico;
        _vendedorPessoa = op.VendedorNaoContribuinte;
        (_vendedor, _papel, _importado, _comprador) = (op.Vendedor, op.Papel, op.ProdutoImportado, op.Comprador);
        _revende = op.CompradorRevende || !op.CompradorEhEmpresa;
        (_origem, _destino, _pisCofins, _icmsInterestadual) = (op.Origem, op.Destino, op.Hoje.PisCofins, op.Hoje.IcmsInterestadual);
        _marcaDoPisCofins = op.Hoje.RegraDoPisCofins;
        (_revenda, _atividade) = (op.Revenda, op.AtividadeDoComprador);
        _daEfd = _marcaDoPisCofins is { } marca && DaEfd(marca) ? (marca, _pisCofins) : null;
        _textos["Valor"] = FormatoBr.Numero(op.Valor);
        (_textos["Frete"], _textos["Seguro"], _textos["Outras"], _textos["Desconto"]) = (N(op.Frete), N(op.Seguro), N(op.Outras), N(op.Desconto));
        _detalhes = (op.Frete, op.Seguro, op.Outras, op.Desconto) != (0, 0, 0, 0);
        _anexo = op.Simples?.Anexo ?? Anexos[0].Valor;
        if (op.Simples is { } s)
        {
            (_textos["Receita12Meses"], _textos["ReceitaDoMes"]) = (FormatoBr.Numero(s.Receita12Meses), FormatoBr.Numero(s.ReceitaDoMes));
        }
        _tributacao = _tabelas.Classificacao(op.Classificacao);
        _produto = op.Produto is { } codigo ? _busca.PorCodigo(codigo, op.CategoriaDoSeletivo, op.Classificacao) : null;
        if (op.Simples is null || _guardaTudo)
        {
            _semIss = op.SemIss;
        }
        else
        {
            // Quem está no Simples não guarda a escolha: ela volta da tabela.
            SeguirARegra();
        }
        SugerirIcms();
        if (TemIcms)
        {
            _icmsInformado = (op.Hoje.Icms, op.Hoje.Fcp) != IcmsSugerido();
            (_textos["Icms"], _textos["Fcp"]) = (FormatoBr.Aliquota(op.Hoje.Icms), N(op.Hoje.Fcp));
        }
        (_textos["ReducaoDaBase"], _textos["Ipi"]) = (N(op.Hoje.ReducaoDaBase), N(op.Hoje.Ipi));
        _textos["Iss"] = op.Hoje.Iss == 0 ? "5,00" : FormatoBr.Aliquota(op.Hoje.Iss);
        if (op.Hoje.PisCofins == PisCofinsHoje.Informado)
        {
            (_textos["Pis"], _textos["Cofins"]) = (FormatoBr.Aliquota(op.Hoje.PisInformado), FormatoBr.Aliquota(op.Hoje.CofinsInformado));
        }
        _textoDaBusca = "";
        _achados = [];
        AvisarTudo();
    }

    /// <summary>Os impostos de hoje entram na venda, mesmo que o Simples os esconda.</summary>
    private bool Completo => ForaDoSimples || _guardaTudo;

    private bool TemIcms => Completo && (Mercadoria || PagaIcms);

    // Um botão de opção avisa também quando se apaga. Só interessa o que acendeu.
    private void MudarTipo(bool acendeu, bool servico)
    {
        if (acendeu && servico != _servico)
        {
            TrocarTipo(servico);
            Produto = null;
        }
    }

    private void MudarImposto(bool acendeu, ServicoSemIss? imposto)
    {
        if (acendeu && imposto != _semIss)
        {
            _semIss = imposto;
            _pisCofins = Regra?.PisCofins(imposto, _pisCofins) ?? _pisCofins;
            AvisarTudo();
        }
    }

    private void MudarEstado(ref string campo, string estado)
    {
        if (estado != campo)
        {
            campo = estado;
            _icmsInterestadual = null;
            AtualizarIcms();
            AvisarTudo();
        }
    }

    private void TrocarTipo(bool servico)
    {
        _servico = servico;
        _anexo = Anexos[0].Valor;
        _icmsInformado = false;
    }

    private RegraDoServico? Regra => Servico ? _tabelas.RegraDoServico(Produto?.Codigo) : null;

    /// <summary>O que o serviço escolhido paga hoje. A pessoa pode trocar depois.</summary>
    private void SeguirARegra()
    {
        _semIss = Regra?.SemIss;
        if (Regra is { Cumulativo: true })
        {
            _pisCofins = PisCofinsHoje.Cumulativo;
        }
        else if (_pisCofins == PisCofinsHoje.Cumulativo)
        {
            _pisCofins = PisCofinsHoje.Normal;
        }
    }

    // O ICMS sugerido acompanha a venda. O que a pessoa digitou, não.
    private void AtualizarIcms()
    {
        if (!_icmsInformado)
        {
            SugerirIcms();
        }
    }

    private void SugerirIcms()
    {
        _icmsInformado = false;
        var (icms, fcp) = IcmsSugerido();
        _textos["Icms"] = FormatoBr.Aliquota(icms);
        _textos["Fcp"] = fcp == 0 ? "" : FormatoBr.Aliquota(fcp);
    }

    private (decimal Icms, decimal Fcp) IcmsSugerido() => Servico
        ? _tabelas.IcmsDoServico(Produto?.Codigo, Origem, Destino)
        : (_tabelas.IcmsInterno(Destino).Valor, _tabelas.Fcp(Destino).Valor);

    // Com uma letra a lista não diria nada.
    private bool Buscando => TextoDaBusca.Trim().Length >= 2;

    private void AvisarABusca()
    {
        Avisar(nameof(ListaAberta));
        Avisar(nameof(MostrarAchados));
        Avisar(nameof(NadaEncontrado));
        Avisar(nameof(SemAchado));
    }

    private string Texto([CallerMemberName] string campo = "") => _textos[campo];

    private void Gravar(string valor, [CallerMemberName] string campo = "")
    {
        if (_textos[campo] != valor)
        {
            _textos[campo] = valor;
            Avisar(campo);
            Mudou?.Invoke(campo);
        }
    }

    // Alíquota digitada por cima do que veio da EFD passa a ser da pessoa.
    private void GravarAliquota(string valor, [CallerMemberName] string campo = "")
    {
        if (_textos[campo] != valor && _marcaDoPisCofins is { } m && DaEfd(m))
        {
            _marcaDoPisCofins = PisCofinsDaPessoa;
            Avisar(nameof(PisCofinsEscolhido));
        }
        Gravar(valor, campo);
    }

    private static bool DaEfd(string marca) => marca.StartsWith("declarado", StringComparison.Ordinal) || marca.StartsWith("operacao", StringComparison.Ordinal);

    /// <summary>A regra de PIS e Cofins do código escolhido. Só em mercadoria.</summary>
    private RegraDoPisCofins? RegraDoProduto => Mercadoria ? _tabelas.RegraDoPisCofins(Produto?.Codigo) : null;

    private List<Opcao<EscolhaDoPisCofins>> ListarEscolhas(RegraDoPisCofins? regra)
    {
        var deHoje = regra switch
        {
            null => "Sem regra para este código: vale a comum",
            { Confirmar: false, Tratamento: TratamentoDoPisCofins.Zero } => $"Alíquota zero: {regra.Nome} ({regra.Lei})",
            { Confirmar: false, Tratamento: TratamentoDoPisCofins.ZeroComCorte } => $"Zero com o corte: {regra.Nome} ({regra.Lei})",
            _ => "O código sozinho não responde",
        };
        List<Opcao<EscolhaDoPisCofins>> lista = [new(EscolhaDoPisCofins.PelaRegra, "Pela regra", deHoje)];
        if (regra is { Confirmar: true, Tratamento: not TratamentoDoPisCofins.Escolher })
        {
            lista.Add(new(EscolhaDoPisCofins.DaLei, "É o da lei", $"{regra.Nome} ({regra.Lei})"));
        }
        if (_daEfd is not null)
        {
            var daNota = _daEfd.Value.Marca == "operacao.nota";
            lista.Add(new(EscolhaDoPisCofins.ComoNaEfd, daNota ? "Como na nota" : "Como na EFD", $"O que {(daNota ? "a nota" : "o arquivo")} declarou, sem passar por cima da lei"));
        }
        lista.AddRange(OpcoesDePisCofins.Select(o => new Opcao<EscolhaDoPisCofins>(Enum.Parse<EscolhaDoPisCofins>($"{o.Valor}"), o.Nome, o.Detalhe)));
        return lista;
    }

    // Outro código: o que a EFD declarou, ou a confirmação, era do anterior.
    private void EsquecerDoProdutoAnterior()
    {
        _daEfd = null;
        // No Simples, a escolha da pessoa é o "Não" de "É da lista?", e era sobre o produto anterior.
        if (_marcaDoPisCofins is not null && (NoSimples || _marcaDoPisCofins != PisCofinsDaPessoa))
        {
            (_marcaDoPisCofins, _pisCofins) = (null, PisCofinsHoje.Normal);
        }
    }

    private void Informar(string valor, [CallerMemberName] string campo = "")
    {
        if (_textos[campo] != valor)
        {
            _icmsInformado = true;
            Avisar(nameof(NotaDoIcms));
            Avisar(nameof(IcmsInformado));
            Gravar(valor, campo);
        }
    }

    // Uma escolha pode mostrar ou esconder campos: por isso avisa tudo.
    private void Escolher<T>(ref T campo, T valor)
    {
        if (!EqualityComparer<T>.Default.Equals(campo, valor))
        {
            campo = valor;
            AvisarTudo();
        }
    }

    // O WPF entrega o "mudou tudo" em ordem sorteada a cada abertura do programa. Nas caixas que trocam de lista a
    // ordem importa: a escolhida por item (SelectedItem) precisa chegar antes da lista; a escolhida por valor, depois.
    private void AvisarTudo()
    {
        Avisar(nameof(Tributacao));
        Avisar(nameof(Anexos));
        Avisar();
        Mudou?.Invoke("");
    }
}
