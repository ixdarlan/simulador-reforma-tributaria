using System.Globalization;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Testes;

public class ReformaTestes
{
    private static decimal D(string texto) => decimal.Parse(texto, CultureInfo.InvariantCulture);

    private static Apuracao Calcular(decimal liquido, Operacao op, string periodo, Hipoteses? h = null, ITabelas? t = null) =>
        CalculoReforma.Calcular(liquido, op, Casos.Periodo(periodo), h ?? new(), t ?? Casos.Tabelas);

    // seletivo, cbs, ibs estado, ibs município, icms, difal, iss, final
    private static void Conferir(Apuracao a, params decimal[] esperado)
    {
        Assert.Equal((IEnumerable<decimal>)esperado,
        [
            a.Valor(Tributo.Seletivo), a.Valor(Tributo.Cbs), a.Valor(Tributo.IbsEstado), a.Valor(Tributo.IbsMunicipio),
            a.Valor(Tributo.Icms), a.Valor(Tributo.Difal), a.Valor(Tributo.Iss), a.PrecoFinal,
        ]);
        Assert.Equal(a.PrecoFinal, a.PrecoLiquido + a.Tributos.Values.Sum());
    }

    [Theory]
    [InlineData("8.8123", "60", "0", "3.5249")]
    [InlineData("10.4", "0", "39.7", "6.2712")]
    [InlineData("0.05", "0", "39.7", "0.0302")]
    [InlineData("9.21", "70", "0", "2.763")]
    public void Efetiva_com_reducao_e_redutor(string aliquota, string reducao, string redutor, string esperada) =>
        Assert.Equal(D(esperada), AliquotaEfetiva.Calcular(D(aliquota), D(reducao), D(redutor), MidpointRounding.ToEven));

    [Fact]
    public void R1_marco_de_2027_com_CBS_e_IBS_na_base_do_ICMS()
    {
        var a = Calcular(744.15m, Casos.Mercadoria(), "2027-03");
        Conferir(a, 0, 77.39m, 0.37m, 0.37m, 180.50m, 0, 0, 1002.78m);
        Assert.Equal(Situacao.EmDisputa, a.Situacao);
    }

    /// <summary>A disputa é se CBS e IBS entram na base do ICMS. No produto sem CBS e IBS, o ICMS fica como hoje.</summary>
    [Fact]
    public void Sem_CBS_nem_IBS_o_ICMS_nao_esta_em_disputa()
    {
        foreach (var venda in new[] { Casos.Mercadoria(), Casos.ParaBahia() })
        {
            var op = venda with { Produto = "10063021", Classificacao = "200003" };
            var (hoje, a) = (CalculoHoje.Calcular(op, new(), Casos.Tabelas), Calcular(93, op, "2027-03"));
            Assert.Equal(0, a.Valor(Tributo.Cbs));
            Assert.Equal((hoje.Situacoes[Tributo.Icms], Situacao.Informado), (a.Situacoes[Tributo.Icms], a.Situacao));
        }
    }

    [Fact]
    public void R2_com_CBS_e_IBS_fora_da_base() =>
        Conferir(Calcular(744.15m, Casos.Mercadoria(), "2027-03", new() { NovosNaBaseDoIcmsEIss = false }), 0, 77.39m, 0.37m, 0.37m, 163.35m, 0, 0, 985.63m);

    [Fact]
    public void R3_2029() => Conferir(Calcular(744.15m, Casos.Mercadoria(), "2029"), 0, 68.54m, 11.79m, 2.12m, 159.80m, 0, 0, 986.40m);

    [Fact]
    public void R4_2032() => Conferir(Calcular(744.15m, Casos.Mercadoria(), "2032"), 0, 68.54m, 47.18m, 8.48m, 105.14m, 0, 0, 973.49m);

    [Fact]
    public void R5_2033() => Conferir(Calcular(744.15m, Casos.Mercadoria(), "2033"), 0, 68.54m, 117.95m, 21.21m, 0, 0, 0, 951.85m);

    [Fact]
    public void R6_servico_em_2027() => Conferir(Calcular(913.50m, Casos.Servico(), "2027-03"), 0, 95, 0.46m, 0.46m, 0, 0, 53.13m, 1062.55m);

    [Fact]
    public void R7_servico_com_reducao_de_30() =>
        Conferir(Calcular(913.50m, Casos.Servico() with { Classificacao = "200052" }, "2033"), 0, 58.89m, 101.35m, 18.22m, 0, 0, 0, 1091.96m);

    [Fact]
    public void R8_interestadual_em_2029() => Conferir(Calcular(360.73m, Casos.ParaBahia(), "2029"), 0, 33.22m, 5.72m, 1.03m, 30.96m, 59.70m, 0, 491.36m);

    [Fact]
    public void R9_cerveja() => Conferir(Calcular(150, Cerveja(PapelDoVendedor.Fabrica), "2027-03"), 6.30m, 16.26m, 0.08m, 0.08m, 37.91m, 0, 0, 210.63m);

    [Fact]
    public void R10_governo() =>
        Conferir(Calcular(1000, Casos.Mercadoria() with { Comprador = TipoComprador.Governo }, "2027-03"), 0, 62.71m, 0.30m, 0.30m, 233.41m, 0, 0, 1296.72m);

    [Fact]
    public void R11_servico_segurando_o_preco()
    {
        var a = CalculoReforma.CalcularComPrecoFinal(1000, Casos.Servico(), Casos.Periodo("2033"), new(), Casos.Tabelas);
        Assert.Equal((781.80m, 72.00m, 146.20m, 1000m), (a.PrecoLiquido, a.Valor(Tributo.Cbs), a.Ibs, a.PrecoFinal));
    }

    [Fact]
    public void R12_mercadoria_segurando_o_preco()
    {
        var a = CalculoReforma.CalcularComPrecoFinal(1000, Casos.Mercadoria(), Casos.Periodo("2027-03"), new(), Casos.Tabelas);
        Assert.Equal((742.08m, 77.18m, 0.74m, 180m, 1000m), (a.PrecoLiquido, a.Valor(Tributo.Cbs), a.Ibs, a.Valor(Tributo.Icms), a.PrecoFinal));
    }

    [Theory]
    // Em jan–fev/2027 a nota destaca a CBS de 10,4%, ainda sem recolher (comunicado RFB/CGIBS).
    [InlineData("2026", 6.70)]
    [InlineData("2027-01", 77.39)]
    public void Periodo_de_teste_tem_o_preco_de_hoje(string periodo, double cbs)
    {
        var a = Calcular(744.15m, Casos.Mercadoria(), periodo);
        Assert.Equal((1000m, 0m), (a.PrecoFinal, a.Valor(Tributo.Cbs)));
        Assert.Equal((decimal)cbs, a.Memoria.Single(l => l.Titulo == "CBS de teste").Valor);
        Assert.Equal(0.74m, a.Memoria.Single(l => l.Titulo == "IBS de teste").Valor);
    }

    [Fact]
    public void O5_reducao_com_quatro_casas() =>
        Assert.Equal(35_249m, Calcular(1_000_000, Reduzido60(), "2033", t: Casos.ComAliquotas(8.8123m, 0, 0, 0)).Valor(Tributo.Cbs));

    [Fact]
    public void O6_educacao()
    {
        var a = Calcular(1200, Reduzido60(), "2033", t: Casos.ComAliquotas(8.8m, 0.05m, 0.05m, 0));
        Assert.Equal((42.24m, 0.24m, 0.24m), (a.Valor(Tributo.Cbs), a.Valor(Tributo.IbsEstado), a.Valor(Tributo.IbsMunicipio)));
    }

    [Fact]
    public void O7_seletivo_entra_na_base()
    {
        var a = Calcular(150, Cerveja(PapelDoVendedor.Fabrica), "2033", t: Casos.ComAliquotas(9, 0, 0, 10));
        Assert.Equal((15m, 165m), (a.Valor(Tributo.Seletivo), a.Memoria.Single(l => l.Id == "baseNova").Valor));
    }

    [Theory]
    [InlineData(PapelDoVendedor.Revende, "seletivo-revenda")]
    [InlineData(PapelDoVendedor.Importa, "seletivo-importacao")]
    public void Seletivo_so_na_venda_do_fabricante(PapelDoVendedor papel, string aviso)
    {
        var r = Comparador.Comparar(Cerveja(papel), new(), Casos.Tabelas);
        Assert.All(r.Periodos, p => Assert.Equal(0, p.Valor(Tributo.Seletivo)));
        Assert.Contains(r.Avisos, a => a.Codigo == aviso);
    }

    [Fact]
    public void Classificacao_sem_conta_devolve_aviso_e_nenhum_valor()
    {
        var r = Comparador.Comparar(Casos.Mercadoria() with { Classificacao = "620001" }, new(), Casos.Tabelas);
        Assert.Empty(r.Periodos);
        Assert.StartsWith("Combustíveis", Assert.Single(r.Avisos).Texto);
    }

    /// <summary>A tela só manda ver "o que falta na lei" quando é a lei que falta, e não o programa.</summary>
    [Fact]
    public void Ponto_em_aberto_so_onde_o_valor_ainda_nao_saiu()
    {
        foreach (var c in Casos.Tabelas.Classificacoes.Where(c => !c.TemConta))
        {
            Assert.Equal(c.MotivoSemConta!.Contains("ainda não saiu") ? "A21" : null, Textos.PontoQueFalta(Casos.Mercadoria() with { Classificacao = c.Codigo }));
        }
    }

    /// <summary>A primeira frase é o motivo, em letra grande. A outra vai embaixo.</summary>
    [Fact]
    public void Motivo_vem_em_uma_frase()
    {
        foreach (var c in Casos.Tabelas.Classificacoes.Where(c => !c.TemConta))
        {
            var (motivo, resto) = Textos.FraseEmDuas(Comparador.Comparar(Casos.Mercadoria() with { Classificacao = c.Codigo }, new(), Casos.Tabelas), new());
            Assert.Equal((c.MotivoSemConta, true, true), ($"{motivo} {resto}", motivo.IndexOf(". ") < 0, resto.EndsWith('.')));
        }
    }

    [Fact]
    public void Cigarro_e_carro_de_fabrica_dizem_por_que_nao_tem_conta()
    {
        foreach (var ncm in new[] { "24022000", "87032100" })
        {
            var op = Casos.Mercadoria() with { Produto = ncm, Papel = PapelDoVendedor.Fabrica };
            Assert.Equal("sem-conta", Assert.Single(Comparador.Comparar(op, new(), Casos.Tabelas).Avisos).Codigo);
            Assert.NotEmpty(Comparador.Comparar(op with { Papel = PapelDoVendedor.Revende }, new(), Casos.Tabelas).Periodos);
        }
    }

    private static Operacao Cerveja(PapelDoVendedor papel) =>
        Casos.Mercadoria() with { Produto = "22030000", Papel = papel, Revenda = papel == PapelDoVendedor.Revende ? TipoDeRevenda.Varejo : null };

    private static Operacao Reduzido60() => Casos.Servico() with { Classificacao = "200028" };
}

public class ProvaPorSorteio
{
    private static readonly string[] Cenarios = ["teto", "cgibs", "mantida"];

    private static IEnumerable<(Operacao Op, Hipoteses H, Periodo P)> Sortear(int quantas)
    {
        var s = new Random(20261223);
        var periodos = Casos.Tabelas.Periodos(Hipoteses.Marco).Where(p => !p.EhTeste).ToArray();
        bool Moeda() => s.Next(2) == 0;
        for (var i = 0; i < quantas; i++)
        {
            var servico = s.Next(3) == 0;
            ServicoSemIss? semIss = servico ? new ServicoSemIss?[] { null, ServicoSemIss.Icms, ServicoSemIss.Nenhum }[s.Next(3)] : null;
            var entreEstados = Moeda();
            var op = (servico ? Casos.Servico() : Casos.Mercadoria()) with
            {
                SemIss = semIss,
                Valor = 10 + s.Next(0, 999_900) / 100m,
                Vendedor = Moeda() ? RegimeVendedor.LucroReal : RegimeVendedor.LucroPresumido,
                Comprador = (TipoComprador)s.Next(5),
                CompradorRevende = Moeda(),
                Destino = entreEstados ? "BA" : "SP",
                Papel = PapelDoVendedor.Fabrica,
                Produto = s.Next(4) == 0 ? "22030000" : null,
                Classificacao = new[] { "000001", "200028", "200052" }[s.Next(3)],
                Hoje = servico && semIss is null
                    ? new() { Iss = s.Next(200, 501) / 100m }
                    : new() { Icms = s.Next(12, 24), Fcp = s.Next(3), Ipi = Moeda() ? 0 : s.Next(1, 16), ReducaoDaBase = Moeda() ? 0 : s.Next(10, 60) },
            };
            var h = new Hipoteses { Cenario = Cenarios[s.Next(3)], NovosNaBaseDoIcmsEIss = Moeda(), IssForaDoPisCofins = Moeda() };
            yield return (op, h, periodos[s.Next(periodos.Length)]);
        }
    }

    [Fact]
    public void Passo_a_passo_e_forma_fechada_concordam()
    {
        foreach (var (op, h, p) in Sortear(6000))
        {
            var hoje = CalculoHoje.Calcular(op, h, Casos.Tabelas);
            var reforma = CalculoReforma.Calcular(hoje.PrecoLiquido, op, p, h, Casos.Tabelas);
            Assert.InRange(hoje.PrecoFinal - hoje.PrecoLiquido * FormaFechada.FatorHoje(op, h, Casos.Tabelas), -0.05m, 0.05m);
            Assert.InRange(reforma.PrecoFinal - hoje.PrecoLiquido * FormaFechada.FatorReforma(op, p, h, Casos.Tabelas), -0.05m, 0.05m);
        }
    }

    [Fact]
    public void Preco_fixo_sobra_no_maximo_dois_centavos()
    {
        foreach (var (op, h, p) in Sortear(1500))
        {
            var a = CalculoReforma.CalcularComPrecoFinal(op.Valor, op, p, h, Casos.Tabelas);
            Assert.InRange(a.SobraDeArredondamento, -0.02m, 0.02m);
            Assert.Equal(op.Valor, a.PrecoFinal + a.SobraDeArredondamento);
        }
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("999999999.99")]
    public void Extremos_fecham(string valor)
    {
        var v = decimal.Parse(valor, CultureInfo.InvariantCulture);
        foreach (var venda in new[] { Casos.Mercadoria(), Casos.Servico(), Casos.Frete(), Casos.Aluguel(), Casos.DoSimples(AnexoSimples.I, 600_000, 0) })
        {
            var op = venda with { Valor = v };
            foreach (var preco in Enum.GetValues<HipoteseDePreco>())
            {
                var r = Comparador.Comparar(op, new() { Preco = preco }, Casos.Tabelas);
                Assert.All(r.Periodos, p => Assert.Equal(p.PrecoFinal, p.PrecoLiquido + p.Tributos.Values.Sum()));
            }
        }
    }
}
