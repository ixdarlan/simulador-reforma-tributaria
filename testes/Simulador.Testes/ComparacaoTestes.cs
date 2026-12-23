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

    [Fact]
    public void Segurando_o_preco_todos_os_periodos_ficam_iguais() => Assert.All(
        Comparar(Casos.Servico(), new() { Preco = HipoteseDePreco.SegurarPreco }).Periodos, p => Assert.Equal(1000m, p.PrecoFinal + p.SobraDeArredondamento));
}
