using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Testes;

/// <summary>As vendas de exemplo, sempre com as tabelas congeladas de 2026-12-24.</summary>
internal static class Casos
{
    public static TabelasEmbutidas Tabelas { get; } = TabelasEmbutidas.DePasta(Path.Combine(Repositorio.Raiz, "testes", "tabelas-congeladas", "2026-12-24"));

    public static Operacao Mercadoria() => new()
    {
        Tipo = TipoOperacao.Mercadoria,
        Valor = 1000,
        Vendedor = RegimeVendedor.LucroReal,
        Comprador = TipoComprador.ConsumidorFinal,
        Origem = "SP",
        Destino = "SP",
        Hoje = new TributosDeHoje { Icms = 18 },
    };

    public static Operacao Servico() => new()
    {
        Tipo = TipoOperacao.Servico,
        Valor = 1000,
        Vendedor = RegimeVendedor.LucroPresumido,
        Comprador = TipoComprador.ConsumidorFinal,
        Origem = "SP",
        Destino = "SP",
        Hoje = new TributosDeHoje { Iss = 5 },
    };

    /// <summary>Entre cidades, por estrada.</summary>
    public static Operacao Frete() => Servico() with
    {
        Vendedor = RegimeVendedor.LucroReal,
        SemIss = ServicoSemIss.Icms,
        Produto = "105011210",
        Hoje = new TributosDeHoje { Icms = 12 },
    };

    public static Operacao Internet() => Servico() with
    {
        Valor = 500,
        Vendedor = RegimeVendedor.LucroReal,
        SemIss = ServicoSemIss.Icms,
        Produto = "117022200",
        Hoje = new TributosDeHoje { Icms = 18, PisCofins = PisCofinsHoje.Cumulativo },
    };

    public static Operacao Aluguel() => Servico() with
    {
        Valor = 5000,
        Comprador = TipoComprador.LucroPresumido,
        SemIss = ServicoSemIss.Nenhum,
        Produto = "110022000",
        Classificacao = "200027",
        Hoje = new TributosDeHoje(),
    };

    /// <summary>Filé de merluza: a lei dá alíquota zero, e a base oficial não.</summary>
    /// <summary>Com PIS e Cofins comuns, escolhidos à mão: o caso é sobre a reforma, e não sobre a regra de hoje do pescado.</summary>
    public static Operacao Peixe() => Mercadoria() with { Produto = "03047400", Classificacao = "200003", Hoje = new() { Icms = 18, RegraDoPisCofins = "manual" } };

    /// <summary>H5: SP para BA, 500,00.</summary>
    public static Operacao ParaBahia() => Mercadoria() with { Valor = 500, Destino = "BA", Hoje = new TributosDeHoje { Icms = 20.5m } };

    public static Operacao DoSimples(AnexoSimples anexo, decimal receita, decimal mes) =>
        (anexo is AnexoSimples.I or AnexoSimples.II ? Mercadoria() : Servico()) with
        {
            Vendedor = RegimeVendedor.SimplesNacional,
            Simples = new DadosDoSimples(anexo, receita, mes),
        };

    public static Periodo Periodo(string id) =>
        Tabelas.Periodos(id == "2027" ? Hipoteses.Janeiro : Hipoteses.Marco).Single(p => p.Id == id);

    public static ITabelas ComAliquotas(decimal cbs, decimal estado, decimal municipio, decimal seletivo) => new Trocadas(cbs, estado, municipio, seletivo);

    private sealed class Trocadas(decimal cbs, decimal estado, decimal municipio, decimal seletivo) : ITabelas
    {
        public IReadOnlyList<Vencimento> Vencimentos => Tabelas.Vencimentos;

        private static Parametro<decimal> P(string id, decimal valor) => new(id, valor, Situacao.Oficial, "teste", [Tabelas.Norma("metodo")]);

        public string Versao => Tabelas.Versao;
        public IReadOnlyList<Periodo> Periodos(DateOnly inicio) => Tabelas.Periodos(inicio);
        public AliquotasDoPeriodo Aliquotas(Periodo p, Hipoteses h) => new(P("cbs", cbs), P("ibsEstado", estado), P("ibsMunicipio", municipio), Tabelas.Aliquotas(p, h).FatorIcmsIss);
        public Parametro<decimal> Encargo(string nome, DateOnly dia) => Tabelas.Encargo(nome, dia);
        public Parametro<decimal> RedutorDoGoverno(Periodo p) => Tabelas.RedutorDoGoverno(p);
        public Classificacao Classificacao(string codigo) => Tabelas.Classificacao(codigo);
        public IReadOnlyList<Classificacao> ClassificacoesDoProduto(string codigo) => Tabelas.ClassificacoesDoProduto(codigo);
        public ProdutoDoSeletivo? Seletivo(string? ncm, string? categoria, Periodo p) => seletivo == 0 ? null : new("teste", "Teste", P("seletivo", seletivo), null);
        public DuvidaDoProduto? DuvidaDoProduto(string? ncm) => Tabelas.DuvidaDoProduto(ncm);
        public RegraDoServico? RegraDoServico(string? nbs) => Tabelas.RegraDoServico(nbs);
        public (decimal Icms, decimal Fcp) IcmsDoServico(string? nbs, string origem, string destino) => Tabelas.IcmsDoServico(nbs, origem, destino);
        public Parametro<decimal> IcmsInterno(string uf) => Tabelas.IcmsInterno(uf);
        public Parametro<decimal> Fcp(string uf) => Tabelas.Fcp(uf);
        public decimal IcmsInterestadual(string origem, string destino, bool importado) => Tabelas.IcmsInterestadual(origem, destino, importado);
        public RegraDoPisCofins? RegraDoPisCofins(string? ncm) => Tabelas.RegraDoPisCofins(ncm);
        public RegraDoPisCofins? RegraDoPisCofinsPorId(string id) => Tabelas.RegraDoPisCofinsPorId(id);
        public (Parametro<decimal> Pis, Parametro<decimal> Cofins) PisCofinsMonofasico(string tipo, bool menor) => Tabelas.PisCofinsMonofasico(tipo, menor);
        public (Parametro<decimal> Pis, Parametro<decimal> Cofins) PisCofinsDaBebidaDoSimples() => Tabelas.PisCofinsDaBebidaDoSimples();
        public Parametro<decimal> Pis(RegimeVendedor regime, PisCofinsHoje modo) => Tabelas.Pis(regime, modo);
        public Parametro<decimal> Cofins(RegimeVendedor regime, PisCofinsHoje modo) => Tabelas.Cofins(regime, modo);
        public TabelaDoSimples Simples(AnexoSimples anexo, Periodo p) => Tabelas.Simples(anexo, p);
        public Fonte Norma(string id) => Tabelas.Norma(id);
    }
}
