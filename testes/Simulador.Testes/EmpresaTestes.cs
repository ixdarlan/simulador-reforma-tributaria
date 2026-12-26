using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Testes;

/// <summary>A loja de exemplo do plano, com um grupo para cada linha.</summary>
internal static class Loja
{
    public static Grupo Venda(decimal valor, string id = "vendas") =>
        new(id, id, Area.Vendas, Casos.Mercadoria() with { Valor = valor });

    public static Grupo Mercadoria(decimal valor, string id = "mercadorias", RegimeVendedor fornecedor = RegimeVendedor.LucroReal) =>
        new(id, id, Area.Compras, Casos.Mercadoria() with { Valor = valor, Vendedor = fornecedor, CompradorRevende = true, Simples = fornecedor == RegimeVendedor.SimplesNacional ? new(AnexoSimples.I, 600_000, 50_000) : null });

    public static Grupo Servicos(decimal valor) => new("servicos", "Serviços", Area.Despesas, Casos.Servico() with { Valor = valor });

    /// <summary>Quem só ilumina a loja não toma o ICMS da conta de luz. PIS e Cofins, no Lucro Real, toma.</summary>
    public static Grupo Energia(decimal valor) => new("energia", "Energia", Area.Despesas,
        Casos.Mercadoria() with { Valor = valor, Creditos = new(Icms: false, PisCofins: true, CbsEIbs: null) });

    public static DadosDaEmpresa Presumido => new()
    {
        Nome = "Loja",
        Regime = RegimeVendedor.LucroPresumido,
        Uf = "SP",
        Grupos = [Venda(100_000), Mercadoria(60_000), Servicos(5_000), Energia(2_000)],
        Estoque = 120_000,
    };

    public static DadosDaEmpresa NoSimples => Presumido with
    {
        Regime = RegimeVendedor.SimplesNacional,
        Simples = new(AnexoSimples.I, 600_000, 50_000),
        Grupos = [Venda(50_000), Mercadoria(30_000), Servicos(1_000), Energia(1_000)],
    };
}

public class EmpresaTestes
{
    private static readonly TabelasEmbutidas T = Casos.Tabelas;
    private static readonly Hipoteses H = new();
    private static readonly Hipoteses Segurando = H with { Preco = HipoteseDePreco.SegurarPreco };
    private static readonly string[] Cobrados = ["2027-03", "2029", "2030", "2031", "2032", "2033"];

    private static MesDaEmpresa Mes(ResultadoDaEmpresa r, string periodo) => r.Periodos.Prepend(r.Hoje).Single(p => p.Periodo == periodo);

    /// <summary>Os números do plano saíram de um grupo por linha, antes de arredondar imposto por imposto: um centavo de folga.</summary>
    private static void Iguais(IEnumerable<decimal> esperados, IEnumerable<decimal> achados) =>
        Assert.All(esperados.Zip(achados), x => Assert.InRange(x.Second, x.First - 0.01m, x.First + 0.01m));

    private static decimal ARecolher(MesDaEmpresa m, Imposto i) => m.Impostos.TryGetValue(i, out var x) ? x.ARecolher : 0;

    [Fact]
    public void Energia_sem_credito_de_ICMS_desconta_o_ICMS_da_base()
    {
        var energia = Casos.Mercadoria() with { Valor = 2000, Comprador = TipoComprador.LucroReal, Creditos = new(false, true, null) };
        Assert.Equal(151.70m, Comparador.Comparar(energia, H, T).Custos[0].Creditos);
    }

    [Fact]
    public void Credito_corrigido_a_mao_vale_mais_que_a_regra()
    {
        var compra = Casos.Mercadoria() with { Comprador = TipoComprador.LucroReal, CompradorRevende = true };
        decimal Credito(CreditosDaCompra? c, int periodo) => Comparador.Comparar(compra with { Creditos = c }, H, T).Custos[periodo].Creditos;
        Assert.Equal(Credito(null, 0), Credito(new(true, true, true), 0));
        Assert.Equal(180m, Credito(new(null, false, null), 0));
        Assert.Equal(0, Credito(new(false, false, false), 0));
        Assert.Equal(0, Credito(new(false, false, false), 9));
        Assert.Equal(180.50m, Credito(new(null, null, false), 3));
    }

    [Fact]
    public void Telefone_e_internet_nao_dao_ICMS_a_nao_ser_que_a_pessoa_diga()
    {
        var internet = Casos.Internet() with { Comprador = TipoComprador.LucroPresumido, CompradorRevende = true };
        Assert.Equal(0, Comparador.Comparar(internet, H, T).Custos[0].Creditos);
        Assert.Equal(90, Comparador.Comparar(internet with { Creditos = new(true, null, null) }, H, T).Custos[0].Creditos);
    }

    [Theory]
    [InlineData("hoje", 100000, 67000, 7200, 2993, 0, 0, 10193, 22807)]
    [InlineData("2026", 100000, 67000, 7200, 2993, 0, 0, 10193, 22807)]
    [InlineData("2027-01", 100000, 67000, 7200, 2993, 0, 0, 10193, 22807)]
    [InlineData("2027-03", 106466.74, 67485.52, 8333.91, 0, 2943.43, 28.32, 11305.66, 27675.56)]
    [InlineData("2028", 106466.74, 67485.52, 8333.91, 0, 2943.43, 28.32, 11305.66, 27675.56)]
    [InlineData("2029", 104726.69, 66469.34, 7377.93, 0, 2606.63, 529.25, 10513.81, 27743.54)]
    [InlineData("2030", 104250.47, 66252.54, 6528.34, 0, 2606.63, 1058.51, 10193.48, 27804.45)]
    [InlineData("2031", 103793.86, 66046.56, 5687.28, 0, 2606.63, 1587.76, 9881.67, 27865.63)]
    [InlineData("2032", 103355.67, 65850.73, 4854.23, 0, 2606.63, 2116.99, 9577.85, 27927.09)]
    [InlineData("2033", 101057.85, 64856.52, 0, 0, 2606.63, 5292.50, 7899.13, 28302.20)]
    public void E1_loja_no_Presumido_repassando(string periodo, decimal vendas, decimal compras, decimal icms, decimal pisCofins, decimal cbs, decimal ibs, decimal aRecolher, decimal sobra)
    {
        var m = Mes(CalculoDaEmpresa.Calcular(Loja.Presumido, H, T), periodo);
        Assert.Equal((vendas, compras, icms, pisCofins), (m.Vendas, m.Compras, ARecolher(m, Imposto.Icms), ARecolher(m, Imposto.PisCofins)));
        Assert.Equal((cbs, ibs, aRecolher, sobra), (ARecolher(m, Imposto.Cbs), ARecolher(m, Imposto.Ibs), m.ARecolher, m.Sobra));
    }

    [Fact]
    public void E2_a_mesma_loja_mantendo_o_preco()
    {
        var r = CalculoDaEmpresa.Calcular(Loja.Presumido, Segurando, T);
        Assert.All(r.Periodos, p => Assert.Equal(100_000, p.Vendas));
        Iguais([9637.77m, 9353.00m, 9164.27m, 8975.67m, 8787.33m, 7668.32m], Cobrados.Select(p => Mes(r, p).ARecolher));
        Iguais([22876.71m, 24177.66m, 24583.19m, 24977.77m, 25361.95m, 27475.17m], Cobrados.Select(p => Mes(r, p).Sobra));
    }

    [Fact]
    public void E3_a_mesma_loja_no_Lucro_Real()
    {
        var r = CalculoDaEmpresa.Calcular(Loja.Presumido with { Regime = RegimeVendedor.LucroReal }, H, T);
        string[] periodos = ["hoje", .. Cobrados];
        Assert.Equal([10082.30m, 9709.68m, 9018.95m, 8726.31m, 8441.02m, 8162.68m, 6617.51m], periodos.Select(p => Mes(r, p).ARecolher));
        Assert.Equal([22917.70m, 23083.56m, 23151.54m, 23212.45m, 23273.63m, 23335.09m, 23710.20m], periodos.Select(p => Mes(r, p).Sobra));
    }

    [Fact]
    public void E17_sem_energia()
    {
        var r = CalculoDaEmpresa.Calcular(Loja.Presumido with { Grupos = [.. Loja.Presumido.Grupos.Where(g => g.Id != "energia")] }, H, T);
        string[] periodos = ["hoje", "2027-03", "2029", "2033"];
        Iguais([10193.00m, 11461.91m, 10678.72m, 8314.53m], periodos.Select(p => Mes(r, p).ARecolher));
        Iguais([24807.00m, 29524.86m, 29551.43m, 29790.50m], periodos.Select(p => Mes(r, p).Sobra));
    }

    [Fact]
    public void Saldo_credor_nao_vira_imposto_negativo()
    {
        var m = CalculoDaEmpresa.Calcular(Loja.Presumido with { Grupos = [Loja.Venda(1_000), Loja.Mercadoria(60_000)] }, H, T);
        Assert.All(m.Periodos.Prepend(m.Hoje), p =>
        {
            Assert.True(p.ARecolher >= 0);
            Assert.True(p.SaldoCredor > 0);
        });
        Assert.Equal(10_620, m.Hoje.Impostos[Imposto.Icms].SaldoCredor);
        Assert.Contains(m.Avisos, a => a.Codigo == "saldo-credor");
    }

    [Fact]
    public void Grupo_sem_conta_fica_fora_de_todos_os_periodos()
    {
        var gas = Loja.Mercadoria(3_000, "gas");
        gas = gas with { Operacao = gas.Operacao with { Classificacao = T.ClassificacoesDoProduto("27111910").First(c => !c.TemConta).Codigo, Produto = "27111910" } };
        var r = CalculoDaEmpresa.Calcular(Loja.Presumido with { Grupos = [.. Loja.Presumido.Grupos, gas] }, H, T);
        Assert.Equal("gas", Assert.Single(r.ForaDaConta).Id);
        Assert.Equal((67_000, 27675.56m), (r.Hoje.Compras, Mes(r, "2027-03").Sobra));
        Assert.Contains(r.Avisos, a => a.Codigo == "fora-da-conta" && a.Texto.Contains("gas"));
    }

    [Fact]
    public void Empresa_vazia_da_zero_em_tudo() =>
        Assert.All(CalculoDaEmpresa.Calcular(Loja.Presumido with { Grupos = [] }, H, T).Periodos, p => Assert.Equal((0, 0, 0, 0), (p.Vendas, p.Compras, p.ARecolher, p.Sobra)));

    [Fact]
    public void Todo_numero_do_mes_tem_conta()
    {
        var m = Mes(CalculoDaEmpresa.Calcular(Loja.Presumido, H, T), "2027-03");
        decimal Linha(string id) => m.Memoria.Single(l => l.Id == id).Valor;
        Assert.Equal((m.Vendas, m.Compras, m.ARecolher, m.Sobra, m.Creditos), (Linha("vendas"), Linha("compras"), Linha("aRecolher"), Linha("sobra"), Linha("creditos")));
        Assert.Equal((m.Impostos[Imposto.Icms].Debito, m.Impostos[Imposto.Icms].Credito, 8333.91m), (Linha("icms.debito"), Linha("icms.credito"), Linha("icms.aRecolher")));
        Assert.All(m.Memoria, l => Assert.NotEmpty(l.Fontes));
    }

    // As provas que valem para qualquer empresa.
    private static IEnumerable<(DadosDaEmpresa Empresa, Hipoteses H)> AoAcaso(int quantas)
    {
        var acaso = new Random(20261226);
        string[] ncms = ["", "10063021", "34011190", "96190000", "39241000"];
        for (var i = 0; i < quantas; i++)
        {
            var regime = (RegimeVendedor)(i % 3);
            var simples = new DadosDoSimples((AnexoSimples)acaso.Next(2), acaso.Next(1, 3_600_000), 1);
            Grupo Novo(int n)
            {
                var area = n == 0 ? Area.Vendas : (Area)acaso.Next(3);
                var fornecedor = (RegimeVendedor)acaso.Next(3);
                var servico = acaso.Next(3) == 0;
                var op = (servico ? Casos.Servico() : Casos.Mercadoria()) with
                {
                    Valor = acaso.Next(1, 9_000_000) / 100m,
                    Vendedor = fornecedor,
                    Simples = simples,
                    Comprador = (TipoComprador)acaso.Next(4),
                    CompradorRevende = acaso.Next(2) == 0,
                    Hoje = new() { Icms = acaso.Next(0, 26), Iss = acaso.Next(2, 6), ReducaoDaBase = acaso.Next(3) * 10 },
                    Classificacao = acaso.Next(4) == 0 ? "200003" : "000001",
                };
                return new($"g{n}", $"g{n}", area, op);
            }
            yield return (new()
            {
                Nome = $"{i}",
                Regime = regime,
                Uf = "SP",
                Simples = regime == RegimeVendedor.SimplesNacional ? simples : null,
                PorForaDoDas = i % 2 == 0,
                RepasseDosFornecedores = acaso.Next(0, 5) * 25,
                Grupos = [.. Enumerable.Range(0, acaso.Next(1, 8)).Select(Novo)],
            }, i % 4 == 0 ? Segurando : H);
        }
    }

    [Fact]
    public void Prova_1_a_soma_fecha_em_qualquer_empresa() =>
        Assert.All(AoAcaso(200), x =>
        {
            var r = CalculoDaEmpresa.Calcular(x.Empresa, x.H, T);
            Assert.All(r.Periodos.Prepend(r.Hoje), m => Assert.Equal(m.Sobra, m.Vendas - m.Compras - m.ARecolher + m.SaldoCredor));
        });

    [Fact]
    public void Prova_2_repassando_a_venda_sem_impostos_nao_muda() =>
        Assert.All(AoAcaso(200).Where(x => x.H == H && x.Empresa.Regime != RegimeVendedor.SimplesNacional), x =>
        {
            var r = CalculoDaEmpresa.Calcular(x.Empresa, x.H, T);
            Assert.All(r.Periodos, m => Assert.Equal(r.Hoje.Vendas - r.Hoje.Debitos, m.Vendas - m.Debitos));
        });

    [Fact]
    public void Prova_3_uma_venda_so_da_o_mesmo_que_uma_venda() =>
        Assert.All(AoAcaso(200).Where(x => x.Empresa.Regime != RegimeVendedor.SimplesNacional), x =>
        {
            var g = x.Empresa.Grupos[0];
            var empresa = CalculoDaEmpresa.Calcular(x.Empresa with { Grupos = [g] }, x.H, T);
            var venda = Comparador.Comparar(g.Operacao with { Vendedor = x.Empresa.Regime, Simples = null }, x.H, T);
            Assert.Equal(venda.Periodos.Select(a => (a.Periodo, x.H == H ? a.PrecoFinal : venda.Hoje.PrecoFinal, a.TotalTributos)), empresa.Periodos.Select(m => (m.Periodo, m.Vendas, m.Debitos)));
        });

    [Fact]
    public void Provas_4_e_5_a_ordem_e_o_grupo_vazio_nao_mudam_nada() =>
        Assert.All(AoAcaso(200), x =>
        {
            (decimal, decimal, decimal)[] Numeros(IEnumerable<Grupo> grupos) =>
                [.. CalculoDaEmpresa.Calcular(x.Empresa with { Grupos = [.. grupos] }, x.H, T).Periodos.Select(m => (m.Vendas, m.ARecolher, m.Sobra))];
            var certo = Numeros(x.Empresa.Grupos);
            Assert.Equal(certo, Numeros(x.Empresa.Grupos.Reverse()));
            Assert.Equal(certo, Numeros(x.Empresa.Grupos.Append(Loja.Mercadoria(0, "vazio")).Append(Loja.Venda(0, "nada"))));
        });

    [Fact]
    public void Cinco_mil_grupos_em_menos_de_cinco_segundos()
    {
        var empresa = Loja.Presumido with { Grupos = [.. Enumerable.Range(1, 5_000).Select(i => i % 2 == 0 ? Loja.Venda(i, $"v{i}") : Loja.Mercadoria(i, $"c{i}"))] };
        var relogio = System.Diagnostics.Stopwatch.StartNew();
        CalculoDaEmpresa.Calcular(empresa, H, T);
        Assert.InRange(relogio.Elapsed.TotalSeconds, 0, 5);
    }

    [Fact]
    public void E6_loja_no_Simples_dentro_do_DAS()
    {
        var r = CalculoDaEmpresa.Calcular(Loja.NoSimples, H, T);
        Assert.Equal(14405.02m, r.Hoje.Sobra);
        Iguais(Enumerable.Repeat(3594.98m, 9), r.Periodos.Select(m => m.Impostos[Imposto.Das].ARecolher));
        Iguais([14256.07m, 14764.15m, 14890.92m, 15012.12m, 15128.04m, 15729.45m], Cobrados.Select(p => Mes(r, p).Sobra));
    }

    [Fact]
    public void E7_loja_no_Simples_por_fora()
    {
        var r = CalculoDaEmpresa.Calcular(Loja.NoSimples with { PorForaDoDas = true }, H, T);
        Iguais([5156.33m, 5139.40m, 5313.36m, 5467.09m, 5601.50m, 6050.04m], Cobrados.Select(p => Mes(r, p).ARecolher));
        Iguais([12694.72m, 13219.73m, 13172.54m, 13140.02m, 13121.53m, 13274.39m], Cobrados.Select(p => Mes(r, p).Sobra));
        Assert.Equal(14405.02m, Mes(r, "2027-01").Sobra);
    }

    [Fact]
    public void O_DAS_e_sobre_a_receita_somada()
    {
        var varios = Loja.NoSimples with { Grupos = [.. Enumerable.Range(0, 1_000).Select(i => Loja.Venda(50, $"v{i}"))] };
        Assert.Equal(3594.98m, CalculoDaEmpresa.Calcular(varios, H, T).Hoje.ARecolher);
    }
}
