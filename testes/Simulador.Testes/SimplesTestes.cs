using Simulador.Motor;

namespace Simulador.Testes;

public class SimplesTestes
{
    private static void Conferir(AnexoSimples anexo, decimal receita, decimal mes, string periodo, decimal efetiva, decimal total, params (Tributo, decimal)[] valores)
    {
        var das = SimplesNacional.Calcular(new(anexo, receita, mes), Casos.Periodo(periodo), Casos.Tabelas);
        Assert.Equal(efetiva, decimal.Round(das.Efetiva, 4));
        Assert.Equal(valores.OrderBy(v => v.Item1), das.Valores.Where(v => v.Value != 0).Select(v => (v.Key, v.Value)).OrderBy(v => v.Key));
        Assert.Equal(total, das.Total);
    }

    private static readonly (Tributo, decimal)[] Fixos = [(Tributo.Irpj, 197.72m), (Tributo.Csll, 125.82m), (Tributo.Cpp, 1509.90m)];

    [Fact]
    public void S1_comercio_em_2026() => Conferir(AnexoSimples.I, 600_000, 50_000, "2026", 7.19m, 3594.98m,
        [.. Fixos, (Tributo.Cofins, 458m), (Tributo.Pis, 99.22m), (Tributo.Icms, 1204.32m)]);

    [Fact]
    public void S2_comercio_em_2027() => Conferir(AnexoSimples.I, 600_000, 50_000, "2027-03", 7.19m, 3594.98m,
        [.. Fixos, (Tributo.Cbs, 551.11m), (Tributo.Icms, 1204.32m), (Tributo.IbsDoDas, 6.11m)]);

    [Fact]
    public void S3_comercio_em_2029() => Conferir(AnexoSimples.I, 600_000, 50_000, "2029", 7.19m, 3594.98m,
        [.. Fixos, (Tributo.Cbs, 557.22m), (Tributo.Icms, 1083.89m), (Tributo.IbsDoDas, 120.43m)]);

    [Fact]
    public void S4_comercio_em_2033() => Conferir(AnexoSimples.I, 600_000, 50_000, "2033", 7.19m, 3594.98m,
        [.. Fixos, (Tributo.Cbs, 557.22m), (Tributo.IbsDoDas, 1204.32m)]);

    [Fact]
    public void S5_servico_com_ISS_no_teto() => Conferir(AnexoSimples.III, 3_000_000, 250_000, "2026", 16.812m, 42_030m,
        (Tributo.Iss, 12_500m), (Tributo.Irpj, 1777.71m), (Tributo.Csll, 1553.28m), (Tributo.Cofins, 5693.38m), (Tributo.Pis, 1234.35m), (Tributo.Cpp, 19_271.28m));

    [Fact]
    public void S6_teto_do_ISS_em_2029() => Conferir(AnexoSimples.III, 3_000_000, 250_000, "2029", 16.812m, 42_029.99m,
        (Tributo.Iss, 11_250m), (Tributo.Irpj, 1763.69m), (Tributo.Csll, 1542.08m), (Tributo.Cbs, 6873.17m), (Tributo.Cpp, 19_123.61m), (Tributo.IbsDoDas, 1477.44m));

    [Fact]
    public void S7_sexta_faixa_sem_ICMS_nem_IBS()
    {
        Conferir(AnexoSimples.I, 4_800_000, 400_000, "2027-03", 11.025m, 44_100m,
            (Tributo.Irpj, 5988.78m), (Tributo.Csll, 4436.46m), (Tributo.Cbs, 15_002.82m), (Tributo.Cpp, 18_671.94m));
        Assert.Contains(Comparador.Comparar(Casos.DoSimples(AnexoSimples.I, 4_800_000, 400_000), new(), Casos.Tabelas).Avisos, a => a.Codigo == "sublimite");
    }

    [Fact]
    public void S8_o_preco_da_venda_nao_muda()
    {
        var r = Comparador.Comparar(Casos.DoSimples(AnexoSimples.I, 600_000, 50_000), new(), Casos.Tabelas);
        var a = r.Periodos[^1];
        Assert.Equal((11.14m, 24.09m, 71.90m, 928.10m), (a.Valor(Tributo.Cbs), a.Ibs, a.TotalTributos, a.PrecoLiquido));
        Assert.All(r.Periodos, p => Assert.Equal(1000m, p.PrecoFinal));
    }

    [Fact]
    public void Limites_de_faixa_nao_dao_salto()
    {
        foreach (var anexo in Enum.GetValues<AnexoSimples>())
        {
            var tabela = Casos.Tabelas.Simples(anexo, Casos.Periodo("2026"));
            foreach (var limite in new[] { 180_000m, 360_000m, 720_000m, 1_800_000m })
            {
                var salto = SimplesNacional.Efetiva(tabela, limite + 0.01m) - SimplesNacional.Efetiva(tabela, limite);
                Assert.InRange(salto, -0.0001m, 0.0001m);
            }
        }
    }

    [Fact]
    public void Sem_receita_usa_a_nominal_da_primeira_faixa() =>
        Assert.Equal(4m, SimplesNacional.Efetiva(Casos.Tabelas.Simples(AnexoSimples.I, Casos.Periodo("2026")), 0));

    [Fact]
    public void Vendedor_do_Simples_nao_tem_DIFAL()
    {
        var op = Casos.DoSimples(AnexoSimples.I, 600_000, 50_000) with { Destino = "BA" };
        Assert.Equal(0, CalculoHoje.Calcular(op, new(), Casos.Tabelas).Valor(Tributo.Difal));
    }

    [Theory]
    [InlineData("2027-03", 77.7)]
    [InlineData("2029", 75.8)]
    [InlineData("2033", 65.6)]
    public void Ponto_de_empate(string periodo, double esperado) => Assert.Equal((decimal)esperado,
        decimal.Round(SimplesNacional.ComprasParaEmpatar(new(AnexoSimples.I, 600_000, 0), Casos.Periodo(periodo), new(), Casos.Tabelas), 1));

    /// <summary>O mesmo empate, medido pelo valor da nota de compra: é o número que a empresa conhece.</summary>
    [Theory]
    [InlineData("2027-03", 18, 104.7)]
    [InlineData("2027-03", 12, 97.6)]
    [InlineData("2027-03", 7, 92.3)]
    [InlineData("2029", 18, 100.5)]
    [InlineData("2031", 18, 96.2)]
    [InlineData("2033", 18, 83.9)]
    [InlineData("2033", 7, 83.9)]
    public void Empate_pelo_valor_da_nota(string periodo, int icms, double esperado) => Assert.Equal((decimal)esperado,
        decimal.Round(SimplesNacional.ComprasNaNotaParaEmpatar(new(AnexoSimples.I, 600_000, 0), Casos.Periodo(periodo), new(), Casos.Tabelas, icms), 1));

    /// <summary>Prova pelo caminho comprido: no empate, o que se paga por fora é igual ao que sai do DAS.</summary>
    [Theory]
    [InlineData("2027-03", 18, true)]
    [InlineData("2027-03", 18, false)]
    [InlineData("2030", 12, true)]
    [InlineData("2032", 20.5, false)]
    [InlineData("2033", 18, true)]
    public void No_empate_dentro_e_fora_do_DAS_custam_o_mesmo(string periodo, double icms, bool novosNaBase)
    {
        const decimal receita = 1_000_000;
        var (p, h, t) = (Casos.Periodo(periodo), new Hipoteses { NovosNaBaseDoIcmsEIss = novosNaBase }, Casos.Tabelas);
        var dados = new DadosDoSimples(AnexoSimples.I, 600_000, receita);
        var das = SimplesNacional.Calcular(dados, p, t).Percentuais;
        decimal NoDas(params Tributo[] tributos) => tributos.Sum(x => das.GetValueOrDefault(x)) / 100;
        var aliquotas = t.Aliquotas(p, h);
        var novos = (aliquotas.Cbs.Valor + aliquotas.IbsEstado.Valor + aliquotas.IbsMunicipio.Valor) / 100;

        var nota = receita * SimplesNacional.ComprasNaNotaParaEmpatar(dados, p, h, t, (decimal)icms) / 100;
        var compra = CalculoReforma.CalcularComPrecoFinal(decimal.Round(nota, 2),
            Casos.Mercadoria() with { Hoje = new() { Icms = (decimal)icms } }, p, h with { Preco = HipoteseDePreco.SegurarPreco }, t);

        var debito = receita * (1 - NoDas(Tributo.Icms)) / (1 + novos) * novos;
        var credito = compra.Valor(Tributo.Cbs) + compra.Ibs;
        Assert.InRange(debito - credito - receita * NoDas(Tributo.Cbs, Tributo.IbsDoDas), -1m, 1m);
    }
}
