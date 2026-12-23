using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Testes;

/// <summary>As vendas de exemplo, sempre com as tabelas congeladas de 2026-12-23.</summary>
internal static class Casos
{
    public static TabelasEmbutidas Tabelas { get; } = TabelasEmbutidas.DePasta(Path.Combine(Repositorio.Raiz, "testes", "tabelas-congeladas", "2026-12-23"));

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
        private static Parametro<decimal> P(string id, decimal valor) => new(id, valor, Situacao.Oficial, "teste", [Tabelas.Norma("metodo")]);

        public string Versao => Tabelas.Versao;
        public IReadOnlyList<Periodo> Periodos(DateOnly inicio) => Tabelas.Periodos(inicio);
        public AliquotasDoPeriodo Aliquotas(Periodo p, Hipoteses h) => new(P("cbs", cbs), P("ibsEstado", estado), P("ibsMunicipio", municipio), Tabelas.Aliquotas(p, h).FatorIcmsIss);
        public Parametro<decimal> RedutorDoGoverno(Periodo p) => Tabelas.RedutorDoGoverno(p);
        public Classificacao Classificacao(string codigo) => Tabelas.Classificacao(codigo);
        public IReadOnlyList<Classificacao> ClassificacoesDoProduto(string codigo) => Tabelas.ClassificacoesDoProduto(codigo);
        public ProdutoDoSeletivo? Seletivo(string? ncm, string? categoria, Periodo p) => seletivo == 0 ? null : new("teste", "Teste", P("seletivo", seletivo), null);
        public Parametro<decimal> IcmsInterno(string uf) => Tabelas.IcmsInterno(uf);
        public Parametro<decimal> Fcp(string uf) => Tabelas.Fcp(uf);
        public decimal IcmsInterestadual(string origem, string destino, bool importado) => Tabelas.IcmsInterestadual(origem, destino, importado);
        public Parametro<decimal> Pis(RegimeVendedor regime, PisCofinsHoje modo) => Tabelas.Pis(regime, modo);
        public Parametro<decimal> Cofins(RegimeVendedor regime, PisCofinsHoje modo) => Tabelas.Cofins(regime, modo);
        public TabelaDoSimples Simples(AnexoSimples anexo, Periodo p) => Tabelas.Simples(anexo, p);
        public Fonte Norma(string id) => Tabelas.Norma(id);
    }
}
