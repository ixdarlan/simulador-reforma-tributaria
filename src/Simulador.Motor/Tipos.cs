namespace Simulador.Motor;

public enum TipoOperacao { Mercadoria, Servico }

public enum RegimeVendedor { LucroReal, LucroPresumido, SimplesNacional }

/// <summary>O IPI é de quem fabrica ou importa. O Seletivo, na venda, só de quem fabrica.</summary>
public enum PapelDoVendedor { Revende, Fabrica, Importa }

public enum TipoComprador { ConsumidorFinal, LucroReal, LucroPresumido, SimplesNacional, Governo }
public enum TipoDeRevenda { Atacado, Varejo }
public enum AtividadeDoComprador { Fabricante, Atacado, Varejo }

/// <summary>Cumulativo: a receita que paga 0,65% e 3% mesmo no Lucro Real, como a de telefonia.</summary>
public enum PisCofinsHoje { Normal, Zero, ZeroComCorte, Informado, Cumulativo }

/// <summary>O que um serviço paga hoje quando não paga ISS.</summary>
public enum ServicoSemIss { Icms, Nenhum }

public enum HipoteseDePreco { RepassarTudo, SegurarPreco }

public enum AnexoSimples { I, II, III, IV, V }

/// <summary>No DAS, o IBS vem sem divisão entre estado e município: é o <see cref="IbsDoDas"/>.</summary>
public enum Tributo { Ipi, Icms, Difal, Fcp, Iss, Pis, Cofins, Cbs, IbsEstado, IbsMunicipio, IbsDoDas, Seletivo, Irpj, Csll, Cpp }

/// <summary>Da mais firme para a mais fraca. Num cálculo com várias, vale a maior.</summary>
public enum Situacao { Oficial, Informado, Interpretacao, EmDisputa, Projecao }

/// <summary>A venda. Dinheiro em reais e alíquota em porcentagem (18, não 0,18).</summary>
public sealed record Operacao
{
    public required TipoOperacao Tipo { get; init; }

    /// <summary>Só em serviço. Nulo = paga ISS.</summary>
    public ServicoSemIss? SemIss { get; init; }
    public required decimal Valor { get; init; }
    public decimal Frete { get; init; }
    public decimal Seguro { get; init; }
    public decimal Outras { get; init; }
    public decimal Desconto { get; init; }
    public required RegimeVendedor Vendedor { get; init; }
    public PapelDoVendedor Papel { get; init; }

    /// <summary>Só para quem revende. Nulo: ninguém respondeu.</summary>
    public TipoDeRevenda? Revenda { get; init; }
    public bool ProdutoImportado { get; init; }
    public required TipoComprador Comprador { get; init; }

    /// <summary>Compra para revender, industrializar ou usar como insumo.</summary>
    public bool CompradorRevende { get; init; }

    /// <summary>O que o comprador faz, quando a alíquota de hoje depende disso. Nulo: ninguém respondeu.</summary>
    public AtividadeDoComprador? AtividadeDoComprador { get; init; }
    public required string Origem { get; init; }
    public required string Destino { get; init; }
    public string Classificacao { get; init; } = "000001";

    /// <summary>NCM ou NBS, só com números.</summary>
    public string? Produto { get; init; }

    /// <summary>Produto do Seletivo, quando a NCM sozinha não basta (vinho comum e vinho do Porto têm a mesma).</summary>
    public string? CategoriaDoSeletivo { get; init; }
    public required TributosDeHoje Hoje { get; init; }
    public DadosDoSimples? Simples { get; init; }

    /// <summary>Crédito de quem compra, corrigido à mão. Nulo = as regras de sempre. Só na conta da empresa: não vai para o arquivo de venda.</summary>
    public CreditosDaCompra? Creditos { get; init; }

    /// <summary>
    /// Quem vende não é contribuinte de CBS e IBS (LC 214, art. 164): o preço depois da reforma fica o de hoje, sem os dois
    /// e sem o Seletivo. O ICMS segue a transição.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool VendedorNaoContribuinte { get; init; }

    public decimal ValorDaOperacao => Valor + Frete + Seguro + Outras - Desconto;

    public bool CompradorEhEmpresa =>
        Comprador is TipoComprador.LucroReal or TipoComprador.LucroPresumido or TipoComprador.SimplesNacional;

    public bool PagaIss => Tipo == TipoOperacao.Servico && SemIss is null;

    public bool PagaIcms => Tipo == TipoOperacao.Mercadoria || SemIss == ServicoSemIss.Icms;

    /// <summary>Só mercadoria. No serviço, vale a alíquota do campo, e o DIFAL fica de fora.</summary>
    public bool EntreEstados => Tipo == TipoOperacao.Mercadoria && Origem != Destino;

    /// <summary>Paga o ICMS da origem e, no destino, o DIFAL e o FCP.</summary>
    public bool TemDifal => EntreEstados && !(CompradorEhEmpresa && CompradorRevende);
}

public sealed record TributosDeHoje
{
    /// <summary>Alíquota interna do estado de destino.</summary>
    public decimal Icms { get; init; }

    /// <summary>Nulo = calculada pelos estados.</summary>
    public decimal? IcmsInterestadual { get; init; }
    public decimal Fcp { get; init; }
    public decimal ReducaoDaBase { get; init; }
    public decimal Ipi { get; init; }
    public decimal Iss { get; init; }
    public PisCofinsHoje PisCofins { get; init; }

    /// <summary>
    /// De onde vem o PisCofins: "manual", "declarado", "operacao" ou a regra que a pessoa confirmou. O que vem depois do ponto é o motivo.
    /// Nulo: a regra do produto decide.
    /// </summary>
    public string? RegraDoPisCofins { get; init; }
    public decimal PisInformado { get; init; }
    public decimal CofinsInformado { get; init; }
}

/// <summary>Nulo em cada um = a regra decide.</summary>
public sealed record CreditosDaCompra(bool? Icms, bool? PisCofins, bool? CbsEIbs);

public sealed record DadosDoSimples(AnexoSimples Anexo, decimal Receita12Meses, decimal ReceitaDoMes);

/// <summary>O que a lei ainda não decidiu e o usuário pode trocar.</summary>
public sealed record Hipoteses
{
    public static readonly DateOnly Marco = new(2027, 3, 1);
    public static readonly DateOnly Janeiro = new(2027, 1, 1);

    public DateOnly InicioDaCobranca { get; init; } = Marco;

    /// <summary>teto, cgibs, mantida ou personalizado.</summary>
    public string Cenario { get; init; } = "cgibs";
    public decimal? CbsPersonalizada { get; init; }
    public decimal? IbsPersonalizado { get; init; }
    public bool NovosNaBaseDoIcmsEIss { get; init; } = true;
    public bool IssForaDoPisCofins { get; init; }

    /// <summary>Verdadeiro: a revenda de monofásico paga 10% da alíquota normal (LC 224). Nulo: paga zero, que é o padrão.</summary>
    public bool? CorteNaRevendaDeMonofasicos { get; init; }
    public HipoteseDePreco Preco { get; init; } = HipoteseDePreco.RepassarTudo;
    public MidpointRounding Arredondamento { get; init; } = MidpointRounding.ToEven;
}

public sealed record Apuracao
{
    /// <summary>"hoje", "2026", "2027-01", "2027-03", "2028" … "2033".</summary>
    public required string Periodo { get; init; }
    public required decimal PrecoLiquido { get; init; }
    public required decimal PrecoFinal { get; init; }
    public required IReadOnlyDictionary<Tributo, decimal> Tributos { get; init; }

    /// <summary>A situação da alíquota de cada tributo. É ela que o ponto vazado do gráfico segue.</summary>
    public required IReadOnlyDictionary<Tributo, Situacao> Situacoes { get; init; }
    public required IReadOnlyList<LinhaDeMemoria> Memoria { get; init; }
    public required Situacao Situacao { get; init; }

    /// <summary>Só ao segurar o preço: centavos que nenhum preço líquido fecha.</summary>
    public decimal SobraDeArredondamento { get; init; }

    public decimal TotalTributos => PrecoFinal - PrecoLiquido;

    public decimal Valor(Tributo tributo) => Tributos.GetValueOrDefault(tributo);

    public decimal Ibs => Valor(Tributo.IbsEstado) + Valor(Tributo.IbsMunicipio) + Valor(Tributo.IbsDoDas);
}

/// <param name="Memoria">Os créditos e o custo, com a conta. Vazia para quem não pode tomar crédito: o custo é o preço final.</param>
public sealed record CustoDoComprador(string Periodo, decimal PrecoPago, decimal Creditos, decimal Custo, IReadOnlyList<LinhaDeMemoria> Memoria)
{
    /// <summary>Os créditos, um a um. A soma é <see cref="Creditos"/>.</summary>
    public IReadOnlyDictionary<Tributo, decimal> PorTributo { get; init; } = new Dictionary<Tributo, decimal>();
}

/// <summary>Quanto o preço do período muda se o ponto em aberto se resolver de outro jeito.</summary>
public sealed record EfeitoDePonto(string Ponto, string Periodo, decimal Menor, decimal Maior);

public sealed record Aviso(string Codigo, string Texto)
{
    /// <summary>Na empresa, o nome do item de que o aviso fala. O texto já começa por ele.</summary>
    public string? De { get; init; }
}

public sealed record ErroDeEntrada(string Campo, string Texto);

/// <summary>Sem períodos quando a venda não pode ser calculada: o motivo está nos avisos.</summary>
public sealed record Resultado(
    Apuracao Hoje,
    IReadOnlyList<Apuracao> Periodos,
    IReadOnlyList<CustoDoComprador> Custos,
    IReadOnlyList<EfeitoDePonto> Abertos,
    IReadOnlyList<Aviso> Avisos)
{
    /// <summary>A conta inteira de um período, ou a de "hoje": a de quem vende e, embaixo, a de quem compra.</summary>
    public IReadOnlyList<LinhaDeMemoria> MemoriaDe(string periodo) =>
        [.. Periodos.Prepend(Hoje).First(a => a.Periodo == periodo).Memoria, .. Custos.FirstOrDefault(c => c.Periodo == periodo)?.Memoria ?? []];
}
