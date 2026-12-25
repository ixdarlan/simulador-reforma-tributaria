using System.Globalization;
using Simulador.Motor;

namespace Simulador.Testes;

public class ArredondamentoTestes
{
    private static decimal D(string texto) => decimal.Parse(texto, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("0.225", "0.22")]
    [InlineData("0.235", "0.24")]
    [InlineData("-0.225", "-0.22")]
    public void Metade_vai_para_o_par(string valor, string esperado) => Assert.Equal(D(esperado), Arredondamento.Dinheiro(D(valor), MidpointRounding.ToEven));

    [Fact]
    public void Metade_para_cima_quando_pedido() => Assert.Equal(0.23m, Arredondamento.Dinheiro(0.225m, MidpointRounding.AwayFromZero));

    [Theory]
    [InlineData("25", "0.9", "0.22")]
    [InlineData("12", "0.05", "0.01")]
    [InlineData("14", "0.9", "0.13")]
    [InlineData("2315.79", "0.9", "20.84")]
    [InlineData("690.52", "0.9", "6.21")]
    public void O1_a_O4_como_na_calculadora_oficial(string valor, string aliquota, string esperado) =>
        Assert.Equal(D(esperado), Arredondamento.Dinheiro(D(valor) * Arredondamento.Fracao(D(aliquota)), MidpointRounding.ToEven));

    [Fact]
    public void Memoria_recusa_linha_sem_fonte() =>
        Assert.Throws<ArgumentException>(() => new Memoria().Registrar("x", "X", "", [], 1, Situacao.Oficial, []));
}

public class HojeTestes
{
    /// <summary>De SP para a BA vão 7%. Produto com 4% lá dentro paga os 7%, e não devolve a diferença.</summary>
    [Fact]
    public void Aliquota_do_destino_menor_que_a_da_origem_nao_vira_DIFAL_negativo()
    {
        var op = Casos.ParaBahia() with { Valor = 1000, Hoje = new() { Icms = 4 } };
        var r = Comparador.Comparar(op, new(), Casos.Tabelas);
        Assert.Equal((70m, 0m), (r.Hoje.Valor(Tributo.Icms), r.Hoje.Valor(Tributo.Difal)));
        Assert.DoesNotContain(r.Hoje.Memoria, l => l.Id == "difal");
        var de2032 = r.Periodos.Single(a => a.Periodo == "2032");
        Assert.Equal((0m, 4.2m), (de2032.Valor(Tributo.Difal), decimal.Round(de2032.Valor(Tributo.Icms) / de2032.PrecoFinal * 100, 2)));
    }

    // icms, difal, fcp, iss, ipi, pis, cofins, líquido, final
    private static void Conferir(Operacao op, Hipoteses h, params decimal[] esperado)
    {
        var a = CalculoHoje.Calcular(op, h, Casos.Tabelas);
        Assert.Equal((IEnumerable<decimal>)esperado,
        [
            a.Valor(Tributo.Icms), a.Valor(Tributo.Difal), a.Valor(Tributo.Fcp), a.Valor(Tributo.Iss), a.Valor(Tributo.Ipi),
            a.Valor(Tributo.Pis), a.Valor(Tributo.Cofins), a.PrecoLiquido, a.PrecoFinal,
        ]);
        Assert.Equal(a.PrecoFinal, a.PrecoLiquido + a.Tributos.Values.Sum());
        Assert.All(a.Tributos.Keys, t => Assert.Contains(a.Memoria, l => l.Id == Memoria.IdDe(t) && l.Fontes.Count > 0));
    }

    private static decimal Base(Operacao op, string id) => CalculoHoje.Calcular(op, new(), Casos.Tabelas).Memoria.Single(l => l.Id == id).Valor;

    [Fact]
    public void H1_mercadoria_lucro_real_dentro_do_estado() =>
        Conferir(Casos.Mercadoria(), new(), 180, 0, 0, 0, 0, 13.53m, 62.32m, 744.15m, 1000);

    [Fact]
    public void H2_lucro_presumido() =>
        Conferir(Casos.Mercadoria() with { Vendedor = RegimeVendedor.LucroPresumido }, new(), 180, 0, 0, 0, 0, 5.33m, 24.60m, 790.07m, 1000);

    [Fact]
    public void H3_com_IPI_frete_seguro_e_desconto()
    {
        var op = Casos.Mercadoria() with { Frete = 50, Seguro = 10, Desconto = 60, Papel = PapelDoVendedor.Fabrica, Hoje = new() { Icms = 18, Ipi = 10 } };
        Conferir(op, new(), 198, 0, 0, 0, 100, 13.23m, 60.95m, 727.82m, 1100);
        Assert.Equal((1100m, 802m), (Base(op, "baseIcms"), Base(op, "basePisCofins")));
    }

    [Fact]
    public void H4_base_do_ICMS_reduzida()
    {
        var op = Casos.Mercadoria() with { Hoje = new() { Icms = 18, ReducaoDaBase = 33.33m } };
        Conferir(op, new(), 120.01m, 0, 0, 0, 0, 14.52m, 66.88m, 798.59m, 1000);
        Assert.Equal(666.70m, Base(op, "baseIcms"));
    }

    [Fact]
    public void H5_interestadual_para_consumidor() => Conferir(Casos.ParaBahia(), new(), 35, 67.50m, 0, 0, 0, 6.56m, 30.21m, 360.73m, 500);

    [Fact]
    public void H6_interestadual_com_FCP() => Conferir(
        Casos.Mercadoria() with { Destino = "RJ", Vendedor = RegimeVendedor.LucroPresumido, Hoje = new() { Icms = 20, Fcp = 2 } },
        new(), 120, 80, 20, 0, 0, 5.07m, 23.40m, 751.53m, 1000);

    [Fact]
    public void H7_interestadual_para_empresa_que_revende() => Conferir(
        Casos.Mercadoria() with { Destino = "MG", Comprador = TipoComprador.LucroReal, CompradorRevende = true },
        new(), 120, 0, 0, 0, 0, 14.52m, 66.88m, 798.60m, 1000);

    [Fact]
    public void H8_servico() => Conferir(Casos.Servico(), new(), 0, 0, 0, 50, 0, 6.50m, 30, 913.50m, 1000);

    [Fact]
    public void H9_servico_com_ISS_fora_do_PIS_e_da_Cofins() =>
        Conferir(Casos.Servico(), new() { IssForaDoPisCofins = true }, 0, 0, 0, 50, 0, 6.18m, 28.50m, 915.32m, 1000);

    [Fact]
    public void Empresa_que_compra_para_uso_proprio_segue_a_conta_do_consumidor()
    {
        var op = Casos.ParaBahia() with { Comprador = TipoComprador.LucroReal };
        Conferir(op, new(), 35, 67.50m, 0, 0, 0, 6.56m, 30.21m, 360.73m, 500);
        Assert.Contains(Comparador.Comparar(op, new(), Casos.Tabelas).Avisos, a => a.Codigo == "difal-comprador");
    }
}

public class ValidadorTestes
{
    private static void Erro(string campo, string texto, Operacao op) => Assert.Contains(new ErroDeEntrada(campo, texto), Validador.Validar(op, new()));

    [Fact]
    public void Venda_certa_nao_tem_erro()
    {
        Assert.Empty(Validador.Validar(Casos.Mercadoria(), new()));
        Assert.Empty(Validador.Validar(Casos.Servico(), new()));
        Assert.Empty(Validador.Validar(Casos.DoSimples(AnexoSimples.I, 0, 0), new()));
        Assert.Empty(Validador.Validar(Casos.Frete(), new()));
        Assert.Empty(Validador.Validar(Casos.Aluguel(), new()));
    }

    [Fact]
    public void Desconto_maior_que_a_venda_e_erro() => Erro("Desconto", "O desconto não pode ser maior que o valor da venda.", Casos.Mercadoria() with { Desconto = 1000 });

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Valor_zero_ou_negativo_e_erro(int valor) => Erro("Valor", "Informe um valor maior que zero.", Casos.Mercadoria() with { Valor = valor });

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void Iss_fora_de_2_a_5_e_erro(int iss) => Erro("Iss", "O ISS vai de 2% a 5%.", Casos.Servico() with { Hoje = new() { Iss = iss } });

    [Fact]
    public void Servico_que_paga_ICMS_confere_a_aliquota_dele() =>
        Erro("Icms", "Confira a alíquota: passou de 40%.", Casos.Frete() with { Hoje = new() { Icms = 41 } });

    [Fact]
    public void Receita_acima_do_limite_do_simples_e_erro() =>
        Erro("Receita12Meses", "O Simples vai até R$ 4.800.000,00 em 12 meses.", Casos.DoSimples(AnexoSimples.I, 4_800_000.01m, 0));
}
