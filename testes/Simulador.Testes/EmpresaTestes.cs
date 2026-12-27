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
            // A sobra é o dinheiro do mês; com o saldo credor, fecha a soma de sempre, que o arquivo ainda leva.
            Assert.All(r.Periodos.Prepend(r.Hoje), m => Assert.Equal((m.Vendas - m.Compras - m.ARecolher, m.Vendas - m.Compras - m.ARecolher + m.SaldoCredor), (m.Sobra, m.SobraComSaldo)));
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

    /// <summary>Decisão do ciclo 2: no Simples, dentro ou fora do DAS, o preço do fornecedor não muda.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void No_Simples_o_preco_de_compra_e_o_de_hoje(bool porFora)
    {
        // Arrange
        var loja = Loja.NoSimples with { PorForaDoDas = porFora };

        // Act
        var repassando = CalculoDaEmpresa.Calcular(loja, H, T);
        var semRepasse = CalculoDaEmpresa.Calcular(loja with { RepasseDosFornecedores = 0 }, H, T);

        // Assert
        Assert.All(repassando.Periodos, m => Assert.Equal(repassando.Hoje.Compras, m.Compras));
        Assert.Equal(semRepasse.Periodos.Select(m => m.Sobra), repassando.Periodos.Select(m => m.Sobra));
    }

    /// <summary>O relato A6: a ferramenta dava R$ 2.602,46 a mais em 2033, e a empresa, R$ 2.917,70.</summary>
    [Fact]
    public void Sair_do_DAS_custa_o_mesmo_na_empresa_e_na_ferramenta()
    {
        // Arrange
        var loja = Loja.NoSimples with { Grupos = [Loja.Venda(50_000), Loja.Mercadoria(30_000)] };

        // Act: com o preço de venda de hoje, que é a conta da ferramenta.
        var dentro = CalculoDaEmpresa.Calcular(loja, Segurando, T);
        var fora = CalculoDaEmpresa.Calcular(loja with { PorForaDoDas = true }, Segurando, T);
        var ferramenta = SimplesForaDoDas.Calcular(loja.Simples!, [new(30_000, 18)], H, T);

        // Assert
        Assert.All(ferramenta, f => Assert.InRange(Mes(dentro, f.Periodo).Sobra - Mes(fora, f.Periodo).Sobra, f.Diferenca - 0.02m, f.Diferenca + 0.02m));
        Assert.InRange(Mes(dentro, "2033").Sobra - Mes(fora, "2033").Sobra, 2602.44m, 2602.48m);
    }

    [Fact]
    public void E6_loja_no_Simples_dentro_do_DAS()
    {
        var r = CalculoDaEmpresa.Calcular(Loja.NoSimples, H, T);
        Assert.Equal(14405.02m, r.Hoje.Sobra);
        Iguais(Enumerable.Repeat(3594.98m, 9), r.Periodos.Select(m => m.Impostos[Imposto.Das].ARecolher));
        Iguais(Enumerable.Repeat(14405.02m, 6), Cobrados.Select(p => Mes(r, p).Sobra));
    }

    private const string PremissaDoPrecoMaior = "Supõe que os clientes aceitam o preço maior, com a mesma quantidade vendida. Para comparar com ficar no DAS, use o mesmo preço.";

    [Theory]
    [InlineData("visao")]
    [InlineData("caixa")]
    [InlineData("resultado")]
    [InlineData("todos")]
    public void Por_fora_repassando_a_sobra_vem_com_a_premissa_do_preco_maior(string qual)
    {
        // Arrange
        var contas = new ContasDaEmpresa(Loja.NoSimples with { PorForaDoDas = true }, H, T);

        // Act
        var pagina = qual switch
        {
            "visao" => PaginasDaEmpresa.VisaoGeral(contas, "2033"),
            "caixa" => PaginasDaEmpresa.Caixa(contas, "2033"),
            "resultado" => PaginasDaEmpresa.Resultado(contas, "2033"),
            _ => PaginasDaEmpresa.Transicao(contas, "2033"),
        };

        // Assert
        Assert.Contains(PremissaDoPrecoMaior, pagina.Limite);
        Assert.Contains(PremissaDoPrecoMaior, pagina.Avisos);
    }

    [Fact]
    public void Por_fora_segurando_a_premissa_acompanha_a_sobra_repassando()
    {
        // Act
        var pagina = PaginasDaEmpresa.VisaoGeral(new(Loja.NoSimples with { PorForaDoDas = true }, Segurando, T), "2033");

        // Assert
        Assert.Contains("Repassando tudo", pagina.Complemento);
        Assert.EndsWith(PremissaDoPrecoMaior, pagina.Complemento);
        Assert.DoesNotContain(PremissaDoPrecoMaior, pagina.Limite);
    }

    [Theory]
    [InlineData(RegimeVendedor.SimplesNacional)]
    [InlineData(RegimeVendedor.LucroPresumido)]
    public void Sem_Simples_por_fora_nao_ha_premissa_do_preco_maior(RegimeVendedor regime)
    {
        foreach (var hipoteses in new[] { H, Segurando })
        {
            // Act
            var pagina = PaginasDaEmpresa.VisaoGeral(new(Loja.NoSimples with { Regime = regime, PorForaDoDas = false }, hipoteses, T), "2033");

            // Assert
            Assert.DoesNotContain(PremissaDoPrecoMaior, pagina.Limite + pagina.Complemento);
        }
    }

    /// <summary>
    /// Repassando, o preço sobe até a venda deixar o mesmo de hoje (R$ 54.819,13 em março de 2027), e o crédito das compras
    /// fica com a empresa, como nos outros regimes. Com o preço de dentro do DAS, o número saía sem repasse nenhum.
    /// </summary>
    [Fact]
    public void E7_loja_no_Simples_por_fora()
    {
        var r = CalculoDaEmpresa.Calcular(Loja.NoSimples with { PorForaDoDas = true }, H, T);
        Iguais([5908.42m, 5886.32m, 6243.34m, 6594.18m, 6939.05m, 8890.27m], Cobrados.Select(p => Mes(r, p).ARecolher));
        Iguais([16910.76m, 17091.53m, 17557.51m, 18026.65m, 18498.76m, 21387.42m], Cobrados.Select(p => Mes(r, p).Sobra));
        Assert.Equal(14405.02m, Mes(r, "2027-01").Sobra);
    }

    /// <summary>A receita do mês escrita junto com o anexo é de outra conta: aqui vale a soma das vendas.</summary>
    [Fact]
    public void O_DAS_nao_usa_a_receita_do_mes_digitada()
    {
        var outra = Loja.NoSimples with { Simples = Loja.NoSimples.Simples! with { ReceitaDoMes = 1_000 } };
        Assert.Equal(CalculoDaEmpresa.Calcular(Loja.NoSimples, H, T).Periodos.Select(p => p.ARecolher), CalculoDaEmpresa.Calcular(outra, H, T).Periodos.Select(p => p.ARecolher));
    }

    [Fact]
    public void Compra_com_pergunta_em_aberto_entra_sem_credito()
    {
        var e = Loja.Presumido with { Grupos = [Loja.Venda(100_000), Loja.Mercadoria(60_000) with { FaltaResponder = true }] };
        var r = CalculoDaEmpresa.Calcular(e, H, T);
        Assert.All(r.Periodos.Prepend(r.Hoje), m => Assert.Equal((0m, m.Compras), (m.Valor("creditos"), m.CustoDepoisDoCredito)));
        Assert.Contains(r.Avisos, a => a.Codigo == "falta-responder");
    }

    /// <summary>O preço de hoje é o que a pessoa digitou: não é projeção nem depende de lei.</summary>
    [Fact]
    public void Vendas_e_compras_de_hoje_sao_o_que_a_pessoa_informou()
    {
        var hoje = CalculoDaEmpresa.Calcular(Loja.Presumido, H, T).Hoje;
        Assert.All(hoje.Memoria.Where(l => l.Id is "vendas" or "compras"), l => Assert.Equal((Situacao.Informado, T.Norma("usuario")), (l.Situacao, Assert.Single(l.Fontes))));
    }

    [Fact]
    public void O_DAS_e_sobre_a_receita_somada()
    {
        var varios = Loja.NoSimples with { Grupos = [.. Enumerable.Range(0, 1_000).Select(i => Loja.Venda(50, $"v{i}"))] };
        Assert.Equal(3594.98m, CalculoDaEmpresa.Calcular(varios, H, T).Hoje.ARecolher);
    }
}

public class RepasseEEmpateTestes
{
    private static readonly TabelasEmbutidas T = Casos.Tabelas;
    private static readonly Hipoteses H = new();
    private static readonly string[] Cobrados = ["2027-03", "2029", "2030", "2031", "2032", "2033"];

    private static void Iguais(decimal esperado, decimal achado, decimal folga = 0.01m) => Assert.InRange(achado, esperado - folga, esperado + folga);

    private static MesDaEmpresa Mes(DadosDaEmpresa e, string periodo) => CalculoDaEmpresa.Calcular(e, H, T).Periodos.Single(p => p.Periodo == periodo);

    [Theory]
    [InlineData(100, 27675.56, 27743.54, 28302.20)]
    [InlineData(50, 27882.44, 27564.67, 27464.31)]
    [InlineData(0, 28089.30, 27385.79, 26626.42)]
    public void E4_repasse_dos_fornecedores(decimal repasse, decimal em2027, decimal em2029, decimal em2033)
    {
        var loja = Loja.Presumido with { RepasseDosFornecedores = repasse };
        Iguais(em2027, Mes(loja, "2027-03").Sobra, 0.03m);
        Iguais(em2029, Mes(loja, "2029").Sobra, 0.03m);
        Iguais(em2033, Mes(loja, "2033").Sobra, 0.03m);
        Assert.Equal(22807, Mes(loja, "2027-01").Sobra);
    }

    [Fact]
    public void E4_sem_repasse_o_preco_de_compra_e_o_de_hoje() =>
        Assert.All(CalculoDaEmpresa.Calcular(Loja.Presumido with { RepasseDosFornecedores = 0 }, H, T).Periodos, m => Assert.Equal(67_000, m.Compras));

    [Fact]
    public void E5_reajuste_de_empate()
    {
        var empate = Reajuste.Empate(Loja.Presumido, H, T).Where(x => Cobrados.Contains(x.Periodo)).ToList();
        Assert.All(empate.Zip([99906.07m, 98183.14m, 97656.29m, 97148.18m, 96657.66m, 94028.95m]), x => Iguais(x.Second, x.First.Vendas, 0.04m));
        Assert.Equal([-0.09m, -1.82m, -2.34m, -2.85m, -3.34m, -5.97m], empate.Select(x => x.Porcentagem));
        Assert.Equal(0, Reajuste.Empate(Loja.Presumido, H, T)[0].Porcentagem);
    }

    [Fact]
    public void O_empate_da_loja_no_Simples()
    {
        Assert.All(Reajuste.Empate(Loja.NoSimples, H, T), x => Assert.Equal(0, x.Porcentagem));
        Assert.Equal(3.72m, Reajuste.Empate(Loja.NoSimples with { PorForaDoDas = true }, H, T).Single(x => x.Periodo == "2027-03").Porcentagem);
    }

    [Fact]
    public void Segurar_ou_repassar_nao_muda_o_empate() =>
        Assert.Equal(Reajuste.Empate(Loja.Presumido, H, T), Reajuste.Empate(Loja.Presumido, H with { Preco = HipoteseDePreco.SegurarPreco }, T));

    [Fact]
    public void Empresa_sem_venda_nao_tem_empate() => Assert.Empty(Reajuste.Empate(Loja.Presumido with { Grupos = [Loja.Mercadoria(100)] }, H, T));

    [Fact]
    public void Prova_6_no_empate_a_sobra_volta_a_de_hoje()
    {
        Grupo[] vendas = [Loja.Venda(40_000, "a"), Loja.Venda(35_000, "b"), Loja.Venda(25_000, "c")];
        var loja = Loja.Presumido with { Grupos = [.. vendas, Loja.Mercadoria(60_000), Loja.Servicos(5_000)] };
        var hoje = CalculoDaEmpresa.Calcular(loja, H, T).Hoje;
        foreach (var x in Reajuste.Empate(loja, H, T).Where(x => Cobrados.Contains(x.Periodo)))
        {
            // A mesma loja vendendo pelo preço do empate, com a conta feita de trás para a frente.
            var segurando = CalculoDaEmpresa.Calcular(loja, H with { Preco = HipoteseDePreco.SegurarPreco }, T).Periodos.Single(m => m.Periodo == x.Periodo);
            var fica = segurando.Sobra + segurando.CustoDepoisDoCredito;
            Iguais(hoje.Sobra, fica * x.Vendas / segurando.Vendas - segurando.CustoDepoisDoCredito, 0.05m);
        }
    }

    // Os cinco produtos de AE 6.2: venda, compra, preço de 2027 e de 2033.
    [Theory]
    [InlineData("Potes de plástico", 18000, 10500, 18090.78, 17171.72)]
    [InlineData("Panelas de alumínio", 15000, 9200, 15029.67, 14266.10)]
    [InlineData("Travessas de inox", 12000, 7100, 12050.30, 11438.12)]
    [InlineData("Copos de vidro", 10500, 6300, 10535.07, 9999.85)]
    [InlineData("Toalhas de cozinha", 4500, 2800, 4504.82, 4275.95)]
    public void E9_preco_para_sobrar_o_mesmo_por_produto(string nome, decimal venda, decimal compra, decimal em2027, decimal em2033)
    {
        var loja = Loja.Presumido with { Grupos = [Loja.Venda(venda, "v") with { Nome = nome }, Loja.Mercadoria(compra, "c") with { Nome = nome.ToUpperInvariant() }, Loja.Energia(2_000)] };
        var precos = Reajuste.PrecoQueMantemASobra(loja, "v", H, T)!;
        Iguais(em2027, precos.Single(p => p.Periodo == "2027-03").PrecoFinal);
        Iguais(em2033, precos.Single(p => p.Periodo == "2033").PrecoFinal);
        Iguais(venda, precos[0].PrecoFinal);
    }

    [Fact]
    public void Produto_sem_compra_nao_tem_preco_para_sobrar_o_mesmo()
    {
        Assert.Null(Reajuste.PrecoQueMantemASobra(Loja.Presumido, "vendas", H, T));
        Assert.Null(Reajuste.PrecoQueMantemASobra(Loja.Presumido, "mercadorias", H, T));
    }

    [Fact]
    public void E10_parte_das_compras_no_Simples()
    {
        var loja = Loja.Presumido with { Grupos = [Loja.Mercadoria(48_000), Loja.Mercadoria(12_000, "do Simples", RegimeVendedor.SimplesNacional)] };
        Iguais(51070.96m, CalculoDaEmpresa.Calcular(loja, H, T).Hoje.CustoDepoisDoCredito);
        Iguais(47296.42m, Mes(loja, "2027-03").CustoDepoisDoCredito);
    }

    [Fact]
    public void Mudar_de_estado_leva_o_que_e_de_dentro_e_o_ICMS_de_la()
    {
        var digitada = Loja.Venda(100, "digitada") with { Operacao = Casos.Mercadoria() with { Hoje = new() { Icms = 12 } } };
        var deFora = Loja.Mercadoria(50, "de fora") with { Operacao = Casos.Mercadoria() with { Origem = "PR" } };
        var rio = (Loja.Presumido with { Grupos = [Loja.Venda(1000), digitada, deFora, Loja.Servicos(10)] }).ComEstado("RJ", T);
        Assert.Equal("RJ", rio.Uf);
        Assert.Equal([("RJ", "RJ"), ("RJ", "RJ"), ("PR", "RJ"), ("RJ", "RJ")], rio.Grupos.Select(g => (g.Operacao.Origem, g.Operacao.Destino)));
        var doRio = (T.IcmsInterno("RJ").Valor, T.Fcp("RJ").Valor);
        Assert.Equal([doRio, (12m, 0m), doRio, (0m, 0m)], rio.Grupos.Select(g => (g.Operacao.Hoje.Icms, g.Operacao.Hoje.Fcp)));
        Assert.Equal(5, rio.Grupos[3].Operacao.Hoje.Iss);
        Assert.Same(rio, rio.ComEstado("RJ", T));
    }

    [Fact]
    public void E8_doze_produtos()
    {
        decimal[] vendas = [18000, 15000, 12000, 10500, 9000, 8000, 7000, 6000, 5000, 4500, 3000, 2000];
        var loja = Loja.Presumido with { Grupos = [.. vendas.Select((v, i) => Loja.Venda(v, $"v{i}"))] };
        Iguais(106466.77m, Mes(loja, "2027-03").Vendas, 0.12m);
    }
}

public class ArquivoDaEmpresaTestes
{
    private static readonly TabelasEmbutidas T = Casos.Tabelas;

    private static readonly EmpresaSalva Salva = new(
        Loja.Presumido with
        {
            Nome = "Loja da Esquina",
            RepasseDosFornecedores = 50,
            OutrasDespesas = 19_470,
            DiasParaReceber = 30,
            Grupos = [Loja.Venda(100_000), Loja.Mercadoria(60_000) with { Fornecedor = "Fulano Ltda.", DeOnde = "EFD, C170", Origem = OrigemDoDado.Lido }, Loja.Energia(2_000)],
        },
        new Hipoteses { Cenario = "teto" });

    [Fact]
    public void Ida_e_volta()
    {
        var json = ArquivoDaEmpresa.Escrever(Salva);
        var lida = ArquivoDaEmpresa.Ler(json, T)!;
        Assert.Equal(json, ArquivoDaEmpresa.Escrever(lida));
        Assert.Equal(Salva.Empresa.Grupos, lida.Empresa.Grupos);
        Assert.Equal(Salva.Hipoteses, lida.Hipoteses);
        Assert.Contains("\"tipo\": \"empresa\"", json);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(3000)]
    public void Ida_e_volta_guarda_o_ST_fora_da_conta(int? valor)
    {
        var salva = Salva with { Empresa = Salva.Empresa with { VendasComStFora = valor, ComprasComStFora = valor } };

        var json = ArquivoDaEmpresa.Escrever(salva, semNomes: true);
        var lida = ArquivoDaEmpresa.Ler(json, T)!.Empresa;

        Assert.Equal((valor, valor), ((int?)lida.VendasComStFora, (int?)lida.ComprasComStFora));
        // Nulo não é escrito; zero é.
        Assert.Equal(valor is not null, json.Contains("vendasComStFora", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("\"vendasComStFora\": \"-1\"")]
    [InlineData("\"comprasComStFora\": \"-1\"")]
    public void ST_negativo_e_recusado(string campo)
    {
        var json = ArquivoDaEmpresa.Escrever(Salva).Replace("\"repasseDosFornecedores\"", $"{campo},\n    \"repasseDosFornecedores\"", StringComparison.Ordinal);

        Assert.Contains(campo, json);
        Assert.Null(ArquivoDaEmpresa.Ler(json, T));
    }

    [Fact]
    public void Empresa_no_Simples_ida_e_volta() => Assert.Equal(Loja.NoSimples.Simples, ArquivoDaEmpresa.Ler(ArquivoDaEmpresa.Escrever(new(Loja.NoSimples, new())), T)!.Empresa.Simples);

    [Theory]
    [InlineData("\"formato\": 1", "\"formato\": 2")]
    [InlineData("\"tipo\": \"empresa\"", "\"tipo\": \"outra\"")]
    [InlineData("\"uf\": \"SP\"", "\"uf\": \"XX\"")]
    [InlineData("\"repasseDosFornecedores\": \"50\"", "\"repasseDosFornecedores\": \"101\"")]
    [InlineData("\"valor\": \"60000\"", "\"valor\": \"-1\"")]
    [InlineData("\"valor\": \"60000\"", "\"valor\": 60000")]
    [InlineData("\"id\": \"energia\"", "\"id\": \"vendas\"")]
    [InlineData("\"regime\": \"lucroPresumido\"", "\"regime\": \"simplesNacional\"")]
    [InlineData("\"cenario\": \"teto\"", "\"cenario\": \"nenhum\"")]
    [InlineData("\"nome\": \"Loja da Esquina\"", "\"nome\": \" \"")]
    [InlineData("\"grupos\": [", "\"grupos\": [ null,")]
    [InlineData("{", "")]
    public void Arquivo_que_nao_serve_e_recusado(string de, string para)
    {
        var json = ArquivoDaEmpresa.Escrever(Salva);
        var i = json.IndexOf(de, StringComparison.Ordinal);
        Assert.True(i >= 0, de);
        Assert.Null(ArquivoDaEmpresa.Ler(json[..i] + para + json[(i + de.Length)..], T));
    }

    [Fact]
    public void Dados_do_Simples_em_empresa_de_outro_regime_sao_recusados() =>
        Assert.Null(ArquivoDaEmpresa.Ler(ArquivoDaEmpresa.Escrever(new(Loja.Presumido with { Simples = Loja.NoSimples.Simples }, new())), T));

    [Fact]
    public void Salvar_sem_nomes_tira_empresa_e_fornecedor_e_nao_muda_a_conta()
    {
        var json = ArquivoDaEmpresa.Escrever(Salva, semNomes: true);
        Assert.DoesNotContain("Esquina", json);
        Assert.DoesNotContain("Fulano", json);
        var antes = CalculoDaEmpresa.Calcular(Salva.Empresa, Salva.Hipoteses, T);
        var depois = CalculoDaEmpresa.Calcular(ArquivoDaEmpresa.Ler(json, T)!.Empresa, Salva.Hipoteses, T);
        Assert.Equal(antes.Periodos.Select(p => p.Sobra), depois.Periodos.Select(p => p.Sobra));
    }

    [Fact]
    public void Um_tipo_de_arquivo_nao_abre_como_outro()
    {
        var empresa = ArquivoDaEmpresa.Escrever(Salva);
        var venda = Relatorio.ArquivoDeCaso.Escrever(new(Casos.Mercadoria(), new()));
        Assert.Null(Relatorio.ArquivoDeCaso.Ler(empresa, T));
        Assert.Null(Relatorio.ArquivoDeCaso.LerComparacao(empresa, T));
        Assert.Null(ArquivoDaEmpresa.Ler(venda, T));
    }

    [Fact]
    public void Credito_a_mao_nao_entra_no_arquivo_de_venda()
    {
        var com = Relatorio.ArquivoDeCaso.Escrever(new(Casos.Mercadoria() with { Creditos = new(false, false, false) }, new()));
        Assert.Null(Relatorio.ArquivoDeCaso.Ler(com, T)!.Operacao.Creditos);
    }
}
