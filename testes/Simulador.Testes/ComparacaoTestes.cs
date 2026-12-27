using Simulador.Motor;

namespace Simulador.Testes;

public class ComparacaoTestes
{
    private static Resultado Comparar(Operacao op, Hipoteses? h = null) => Comparador.Comparar(op, h ?? new(), Casos.Tabelas);

    private static CustoDoComprador Custo(Resultado r, string periodo) => r.Custos.Single(c => c.Periodo == periodo);

    [Fact]
    public void Linha_do_tempo_da_mercadoria()
    {
        var r = Comparar(Casos.Mercadoria());
        Assert.Equal([1000.00m, 1000.00m, 1002.78m, 1002.78m, 986.40m, 981.92m, 977.61m, 973.49m, 951.85m], r.Periodos.Select(p => p.PrecoFinal));
        Assert.Equal(Situacao.Projecao, r.Periodos[^1].Situacao);
    }

    [Fact]
    public void Linha_do_tempo_do_servico() => Assert.Equal(
        [1000.00m, 1000.00m, 1062.55m, 1062.55m, 1062.52m, 1074.79m, 1086.92m, 1098.93m, 1168.45m], Comparar(Casos.Servico()).Periodos.Select(p => p.PrecoFinal));

    [Fact]
    public void Empresa_do_lucro_real_que_revende()
    {
        var r = Comparar(Casos.Mercadoria() with { Comprador = TipoComprador.LucroReal, CompradorRevende = true });
        Assert.Equal((255.85m, 258.63m, 207.70m), (Custo(r, "hoje").Creditos, Custo(r, "2027-03").Creditos, Custo(r, "2033").Creditos));
        Assert.All(new[] { "hoje", "2027-03", "2033" }, p => Assert.Equal(744.15m, Custo(r, p).Custo));
    }

    [Fact]
    public void Servico_para_empresa_do_presumido()
    {
        var r = Comparar(Casos.Servico() with { Comprador = TipoComprador.LucroPresumido });
        Assert.Equal((1000m, 913.50m), (Custo(r, "hoje").Custo, Custo(r, "2033").Custo));
    }

    [Fact]
    public void Compra_para_uso_da_empresa()
    {
        var r = Comparar(Casos.Mercadoria() with { Comprador = TipoComprador.LucroReal });
        Assert.Equal((0m, 78.13m, 207.70m), (Custo(r, "hoje").Creditos, Custo(r, "2027-03").Creditos, Custo(r, "2033").Creditos));
    }

    [Theory]
    [InlineData("200047", "sem-credito")]
    [InlineData("200003", "reducao-100")]
    public void Sem_credito_de_CBS_e_IBS(string classe, string aviso)
    {
        var r = Comparar(Casos.Mercadoria() with { Comprador = TipoComprador.LucroReal, Classificacao = classe });
        Assert.Equal(0m, Custo(r, "2033").Creditos);
        Assert.Contains(r.Avisos, a => a.Codigo == aviso);
    }

    [Fact]
    public void Compra_de_vendedor_do_Simples()
    {
        var op = Casos.DoSimples(AnexoSimples.I, 600_000, 50_000) with { Valor = 10_000, Comprador = TipoComprador.LucroReal, CompradorRevende = true };
        var r = Comparar(op);
        Assert.Equal((8834.14m, 9647.70m, 9647.70m), (Custo(r, "2026").Custo, Custo(r, "2027-03").Custo, Custo(r, "2033").Custo));
    }

    private static void Efeito(Resultado r, string ponto, string periodo, decimal menor, decimal maior) =>
        Assert.Contains(new EfeitoDePonto(ponto, periodo, menor, maior), r.Abertos);

    [Fact]
    public void Efeito_dos_pontos_em_aberto_na_mercadoria()
    {
        var r = Comparar(Casos.Mercadoria());
        Efeito(r, "A1", "2027-01", 0, 2.78m);
        Efeito(r, "A9", "2027-03", -17.15m, 0);
        Efeito(r, "A4", "2033", -10.49m, 9.60m);
        Assert.DoesNotContain(r.Abertos, e => e.Ponto == "A14");
        Assert.DoesNotContain(r.Abertos, e => e is { Ponto: "A9", Periodo: "2033" });
    }

    [Fact]
    public void Efeito_do_ISS_fora_do_PIS_e_da_Cofins() => Efeito(Comparar(Casos.Servico()), "A14", "2033", 0, 2.34m);

    [Fact]
    public void Efeito_do_inicio_quando_a_hipotese_ja_e_janeiro() =>
        Efeito(Comparar(Casos.Mercadoria(), new() { InicioDaCobranca = Hipoteses.Janeiro }), "A1", "2027", -2.78m, 0);

    [Theory]
    [InlineData("200003", 0, 207.70)]
    [InlineData("000001", -207.70, 0)]
    public void Efeito_do_file_que_a_base_oficial_recusa(string classe, double menor, double maior) =>
        Efeito(Comparar(Casos.Peixe() with { Classificacao = classe }), "A31", "2033", (decimal)menor, (decimal)maior);

    /// <summary>Salmão, que a lei tira da cesta, e noz, que ela não diz se é regional: de 207,70 para 83,07.</summary>
    [Theory]
    [InlineData("03021400", "A33", "000001", -124.63, 0)]
    [InlineData("03021400", "A33", "200036", 0, 124.63)]
    [InlineData("08023200", "A34", "000001", -124.63, 0)]
    [InlineData("08023200", "A34", "200034", 0, 124.63)]
    public void Efeito_do_desconto_que_a_lei_nao_deixa_claro(string ncm, string ponto, string classe, double menor, double maior) =>
        Efeito(Comparar(Casos.Mercadoria() with { Produto = ncm, Classificacao = classe, Hoje = new() { Icms = 18, RegraDoPisCofins = "manual" } }), ponto, "2033", (decimal)menor, (decimal)maior);

    /// <summary>Com ICMS é telecomunicação, e PIS e Cofins são cumulativos: 505,29. Sem ele, 9,25%: 580,39. Com ISS de 5%: 548,42.</summary>
    [Theory]
    [InlineData(ServicoSemIss.Icms, 0, 75.10)]
    [InlineData(ServicoSemIss.Nenhum, -75.10, 0)]
    [InlineData(null, -43.13, 31.97)]
    public void Efeito_do_ICMS_na_internet(ServicoSemIss? paga, double menor, double maior)
    {
        var hoje = paga == ServicoSemIss.Icms ? Casos.Internet().Hoje : new TributosDeHoje { Iss = paga is null ? 5 : 0 };
        Efeito(Comparar(Casos.Internet() with { SemIss = paga, Hoje = hoje }), "A32", "2033", (decimal)menor, (decimal)maior);
    }

    [Fact]
    public void Ponto_do_produto_so_aparece_no_produto_dele() => Assert.All(
        new[] { Casos.Mercadoria(), Casos.Frete(), Casos.Aluguel(), Casos.Peixe() with { Produto = "03043100" }, Casos.Internet() with { Produto = "117021000" }, Casos.DoSimples(AnexoSimples.III, 600_000, 0) with { Produto = "117022200" } },
        op => Assert.DoesNotContain(Comparar(op).Abertos, e => e.Ponto is "A31" or "A32" or "A33" or "A34"));

    [Fact]
    public void Aliquota_zero_em_duvida_e_interpretacao()
    {
        static Situacao Da(Operacao op, string periodo, string linha) => Comparar(op).Periodos.Single(p => p.Periodo == periodo).Memoria.Single(l => l.Id == linha).Situacao;
        foreach (var (periodo, linha) in new[] { ("2026", "cbsTeste"), ("2027-03", "cbs"), ("2027-03", "ibsEstado") })
        {
            Assert.Equal(Situacao.Interpretacao, Da(Casos.Peixe(), periodo, linha));
            Assert.Equal(Situacao.Oficial, Da(Casos.Peixe() with { Produto = "03043100" }, periodo, linha));
        }
        Assert.Equal(Situacao.Projecao, Da(Casos.Peixe(), "2033", "cbs"));
    }

    [Fact]
    public void Segurando_o_preco_todos_os_periodos_ficam_iguais() => Assert.All(
        Comparar(Casos.Servico(), new() { Preco = HipoteseDePreco.SegurarPreco }).Periodos, p => Assert.Equal(1000m, p.PrecoFinal + p.SobraDeArredondamento));
}
