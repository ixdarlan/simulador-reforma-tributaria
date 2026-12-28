using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.Testes;

/// <summary>O que cada página da empresa diz, com a loja do plano.</summary>
public class PaginasDaEmpresaTestes
{
    private const string Marco = "2027-03";
    private static readonly TabelasEmbutidas T = Casos.Tabelas;
    private static readonly Hipoteses H = new();
    private static readonly Hipoteses Segurando = H with { Preco = HipoteseDePreco.SegurarPreco };

    // Energia antes de serviços, como no plano.
    private static readonly DadosDaEmpresa Empresa = Loja.Presumido with { Grupos = [Loja.Venda(100_000), Loja.Mercadoria(60_000), Loja.Energia(2_000), Loja.Servicos(5_000)] };

    private static ContasDaEmpresa Contas(DadosDaEmpresa? e = null, Hipoteses? h = null) => new(e ?? Empresa, h ?? H, T);

    private static string[][] Linhas(PaginaDaEmpresa p) => [.. p.Tabela.Linhas.Select(l => (string[])[l.Titulo, .. l.Celulas.Select(c => c.Texto), l.Texto])];

    [Fact]
    public void Visao_geral_do_plano_palavra_por_palavra()
    {
        var p = PaginasDaEmpresa.VisaoGeral(Contas(), Marco);
        Assert.Equal("Em março de 2027 você recolhe R$ 1.112,66 a mais por mês, e ainda sobram R$ 4.868,56 a mais.", p.Resposta);
        // A sobra a mais é o que as compras e as despesas custam a menos: 4.551,00 + 317,56.
        Assert.Equal("O imposto a mais entra no preço. A sobra a mais vem das compras: depois do crédito, compras e despesas custam R$ 4.868,56 a menos. "
            + "Preço 6,5% maior. Mantendo o de hoje, sobram R$ 22.876,71, quase o mesmo.", p.Complemento);
        Assert.Equal(PaginasDaEmpresa.Estimativa, p.Limite);
        Assert.Equal(["Hoje", "mar–dez/27", "Diferença"], p.Tabela.Colunas);
        Assert.Equal(
        [
            ["Vendas", "100.000,00", "106.466,74", "+6,5%", "Preço com o imposto todo repassado"],
            ["Compras", "49.200,00", "44.649,00", "−9,3%", "O fornecedor passa a dar crédito de CBS"],
            ["Despesas", "7.000,00", "6.682,44", "−4,5%", "Energia e serviços dão crédito"],
            ["Fiscal", "10.193,00", "11.305,66", "+10,9%", "ICMS maior: CBS e IBS entram na base dele"],
            ["Caixa", "—", "8.295,73", "", "Sai no recebimento, quando o split chegar"],
            ["Estoque", "—", "925,00", "", "9 das 12 parcelas caem em 2027"],
            ["Resultado", "22.807,00", "27.675,56", "+21,3%", "Antes de folha, IRPJ e CSLL"],
        ], Linhas(p));
        Assert.Equal([("A recolher", 11305.66m), ("Sobra do mês", 27675.56m), ("Créditos", 16154.08m)], p.Numeros.Take(3).Select(n => (n.Titulo, n.Valor)));
        Assert.InRange(p.Numeros[3].Valor, 99906.03m, 99906.11m);
    }

    [Fact]
    public void Visao_geral_segurando_o_preco()
    {
        var p = PaginasDaEmpresa.VisaoGeral(Contas(h: Segurando), Marco);
        Assert.StartsWith("Em março de 2027 você recolhe R$ 555,23 a menos por mês, e sobram R$ 69,71 a mais.", p.Resposta);
        Assert.Equal("Sem os impostos, as vendas rendem R$ 4.798,85 a menos, e compras e despesas, depois do crédito, custam R$ 4.868,56 a menos. "
            + "Preço de hoje. Repassando tudo, o preço fica 6,5% maior e sobram R$ 27.675,56.", p.Complemento);
        Assert.Equal("Preço mantido", p.Tabela.Linhas[0].Texto);
    }

    [Fact]
    public void Sem_compras_nenhuma_frase_fala_em_credito()
    {
        var soVende = Loja.Presumido with { Grupos = [Loja.Venda(100_000)] };
        foreach (var h in new[] { H, Segurando })
        {
            var contas = Contas(soVende, h);
            foreach (var periodo in new[] { Marco, "2029", "2033" })
            {
                Assert.DoesNotContain("crédito", PaginasDaEmpresa.VisaoGeral(contas, periodo).Complemento, StringComparison.Ordinal);
                Assert.DoesNotContain("crédito", PaginasDaEmpresa.Vendas(contas, periodo).Complemento, StringComparison.Ordinal);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void O_motivo_da_sobra_fecha_com_a_diferenca(bool segurando)
    {
        var c = Contas(h: segurando ? Segurando : H);
        foreach (var m in c.Resultado.Periodos)
        {
            var vendas = m.Valor("vendaSemImpostos") - c.Hoje.Valor("vendaSemImpostos");
            var compras = m.CustoDepoisDoCredito - c.Hoje.CustoDepoisDoCredito;
            Assert.InRange(m.Sobra - c.Hoje.Sobra - (vendas - compras), -0.02m, 0.02m);
        }
    }

    [Fact]
    public void Antes_da_cobranca_nada_muda()
    {
        var p = PaginasDaEmpresa.VisaoGeral(Contas(), "2026");
        Assert.Equal("Em 2026, o mês da empresa fica igual ao de hoje.", p.Resposta);
        Assert.Equal(["Vendas", "Compras", "Despesas", "Fiscal", "Resultado"], p.Tabela.Linhas.Select(l => l.Titulo));
        Assert.All(p.Tabela.Linhas, l => Assert.Equal("0%", l.Celulas[2].Texto));
    }

    [Fact]
    public void E12_estoque_de_abertura()
    {
        Assert.Equal(11_100, EstoqueDeAbertura.Total(120_000));
        Assert.Equal(925, EstoqueDeAbertura.Parcela(11_100));
        Assert.DoesNotContain(PaginasDaEmpresa.VisaoGeral(Contas(), "2029").Tabela.Linhas, l => l.Titulo == "Estoque");
    }

    // Os cinco produtos do plano, com as compras de mesmo nome.
    private static readonly (string Nome, decimal Venda, decimal Compra)[] Produtos =
        [("Potes de plástico", 18000, 10500), ("Panelas de alumínio", 15000, 9200), ("Travessas de inox", 12000, 7100), ("Copos de vidro", 10500, 6300), ("Toalhas de cozinha", 4500, 2800)];

    private static DadosDaEmpresa ComProdutos => Loja.Presumido with
    {
        Grupos = [.. Produtos.Select((p, i) => Loja.Venda(p.Venda, $"v{i}") with { Nome = p.Nome }), .. Produtos.Select((p, i) => Loja.Mercadoria(p.Compra, $"c{i}") with { Nome = p.Nome })],
    };

    [Fact]
    public void Vendas_diz_quanto_cada_preco_precisa_mudar()
    {
        var p = PaginasDaEmpresa.Vendas(Contas(ComProdutos), Marco);
        Assert.Equal("Para sobrar o mesmo de hoje, seus preços mudam de +0,1% a +0,5% em março de 2027.", p.Resposta);
        Assert.Equal("Repassando tudo, subiriam 6,5%. Não precisa subir tanto: depois do crédito, as compras custam menos.", p.Complemento);
        Assert.Equal(["Potes de plástico", "18.000,00", "19.164,01", "+6,5%", "18.090,78", "+0,50%", ""], Linhas(p)[0]);
        Assert.Equal(["Toalhas de cozinha", "4.500,00", "4.791,01", "+6,5%", "4.504,82", "+0,11%", ""], Linhas(p)[4]);
        Assert.Equal("Total", p.Tabela.Linhas[^1].Titulo);
    }

    [Fact]
    public void Preco_para_sobrar_de_todos_de_uma_vez_e_o_mesmo_de_um_por_um()
    {
        foreach (var periodo in new[] { Marco, "2029", "2033" })
        {
            var todos = Contas(ComProdutos).PrecosQueMantemASobra(periodo);
            Assert.Equal(5, todos.Count);
            Assert.All(todos, x => Assert.Equal(Reajuste.PrecoQueMantemASobra(ComProdutos, x.Key, H, T)!.Single(p => p.Periodo == periodo).PrecoFinal, x.Value));
        }
    }

    [Fact]
    public void Venda_sem_compra_de_mesmo_nome_explica_o_que_falta()
    {
        var p = PaginasDaEmpresa.Vendas(Contas(), Marco);
        Assert.Equal("Repassando todo o imposto, suas vendas vão de R$ 100.000,00 para R$ 106.466,74 em março de 2027.", p.Resposta);
        Assert.Contains("mesmo nome em Vendas e em Compras", p.Complemento);
        Assert.Equal("—", p.Tabela.Linhas[0].Celulas[3].Texto);
    }

    /// <summary>Um só de fora ainda aparece: a tabela tem que somar o total.</summary>
    [Fact]
    public void Tabela_nunca_deixa_uma_linha_sumir()
    {
        var tres = Loja.Presumido with { Grupos = [.. Enumerable.Range(1, 3).Select(i => Loja.Venda(i * 100, $"v{i}")), .. Enumerable.Range(1, 3).Select(i => Loja.Mercadoria(i * 50, $"c{i}"))] };
        foreach (var pagina in new[] { PaginasDaEmpresa.Vendas(Contas(tres), Marco, 2), PaginasDaEmpresa.Compras(Contas(tres), Marco, 2) })
        {
            Assert.Equal(FormatoBr.Ler(pagina.Tabela.Linhas[^1].Celulas[0].Texto), pagina.Tabela.Linhas.SkipLast(1).Sum(l => FormatoBr.Ler(l.Celulas[0].Texto)));
        }
    }

    [Fact]
    public void Tabela_comprida_mostra_as_maiores_e_soma_o_resto()
    {
        var muitos = Loja.Presumido with { Grupos = [.. Enumerable.Range(1, 30).Select(i => Loja.Venda(i * 100, $"v{i}")), .. Enumerable.Range(1, 30).Select(i => Loja.Mercadoria(i * 50, $"c{i}"))] };
        foreach (var (curta, inteira) in new[] { (PaginasDaEmpresa.Vendas(Contas(muitos), Marco, 10), PaginasDaEmpresa.Vendas(Contas(muitos), Marco)), (PaginasDaEmpresa.Compras(Contas(muitos), Marco, 10), PaginasDaEmpresa.Compras(Contas(muitos), Marco)) })
        {
            Assert.Equal((12, 31), (curta.Tabela.Linhas.Count, inteira.Tabela.Linhas.Count));
            Assert.Equal("Outros 20", curta.Tabela.Linhas[10].Titulo);
            for (var coluna = 0; coluna < 2; coluna++)
            {
                Assert.Equal(FormatoBr.Ler(inteira.Tabela.Linhas[^1].Celulas[coluna].Texto), curta.Tabela.Linhas.SkipLast(1).Sum(l => FormatoBr.Ler(l.Celulas[coluna].Texto)));
            }
        }
    }

    [Theory]
    [InlineData(false, "Dentro do DAS não há crédito, e o preço do fornecedor é o de hoje")]
    [InlineData(true, "Com o preço do fornecedor de hoje, o crédito de CBS e IBS abate")]
    public void No_Simples_a_tela_escreve_que_o_preco_de_compra_e_o_de_hoje(bool porFora, string porQue)
    {
        // Arrange
        var contas = Contas(Loja.NoSimples with { PorForaDoDas = porFora, RepasseDosFornecedores = 50 });

        // Act
        var (visao, compras) = (PaginasDaEmpresa.VisaoGeral(contas, Marco), PaginasDaEmpresa.Compras(contas, Marco));

        // Assert
        Assert.Contains(porQue, Linhas(visao).Single(l => l[0] == "Compras"));
        Assert.EndsWith(" A conta mantém o preço de compra de hoje.", compras.Complemento);
        Assert.DoesNotContain("repassarem", compras.Complemento);
    }

    [Fact]
    public void Compras_mostra_nota_credito_e_custo()
    {
        var p = PaginasDaEmpresa.Compras(Contas(), Marco);
        Assert.Equal("Em março de 2027 você paga R$ 67.485,52 aos fornecedores, e R$ 16.154,08 voltam como crédito.", p.Resposta);
        Assert.Equal("Depois do crédito, as compras custam R$ 51.331,44: R$ 4.868,56 a menos que hoje.", p.Complemento);
        Assert.Equal(["mercadorias", "49.200,00", "60.167,24", "15.518,24", "44.649,00", "−9,3%", ""], Linhas(p)[0]);
        Assert.Equal(["Energia", "2.000,00", "2.005,56", "156,26", "1.849,30", "−7,5%", ""], Linhas(p)[1]);
        Assert.Equal(["Serviços", "5.000,00", "5.312,72", "479,58", "4.833,14", "−3,3%", ""], Linhas(p)[2]);
        Assert.Equal(["Total", "56.200,00", "67.485,52", "16.154,08", "51.331,44", "−8,7%", ""], Linhas(p)[3]);
        Assert.Contains("repassarem 50%", PaginasDaEmpresa.Compras(Contas(Empresa with { RepasseDosFornecedores = 50 }), Marco).Complemento);
        Assert.Equal(7_000, p.Numeros.Single(n => n.Titulo == "Sem crédito").Hoje);
    }

    [Fact]
    public void Fiscal_mostra_cada_imposto_e_quando_vence()
    {
        var p = PaginasDaEmpresa.Fiscal(Contas(), Marco);
        Assert.Equal("Você recolhe R$ 11.305,66 por mês em março de 2027: R$ 1.112,66 a mais.", p.Resposta);
        Assert.Equal("O ICMS sobe R$ 1.133,91, porque CBS e IBS entram na base dele. Esse ponto ainda está em aberto.", p.Complemento);
        Assert.Equal(
        [
            ["ICMS", "7.200,00", "19.164,01", "10.830,10", "8.333,91", "Conforme o estado"],
            ["PIS e Cofins", "2.993,00", "—", "—", "—", "Acabou"],
            ["CBS", "—", "8.216,73", "5.273,30", "2.943,43", "31/05/2027"],
            ["IBS", "—", "79,00", "50,68", "28,32", "30/04/2027"],
            ["Total", "10.193,00", "27.459,74", "16.154,08", "11.305,66", ""],
        ], Linhas(p));
        Assert.Equal("Último dia útil do mês seguinte", PaginasDaEmpresa.Fiscal(Contas(), "2029").Tabela.Linhas.Single(l => l.Titulo == "CBS").Texto);
    }

    [Fact]
    public void Caixa_mostra_o_mes_e_o_giro_do_split()
    {
        var p = PaginasDaEmpresa.Caixa(Contas(Empresa with { DiasParaReceber = 30 }), Marco);
        Assert.Equal("Quando o split começar, a empresa perde cerca de R$ 4.147,86 de giro, uma vez.", p.Resposta);
        Assert.StartsWith("Ele ainda não tem data para as vendas ao consumidor.", p.Complemento);
        Assert.Equal(
        [
            ["Entra das vendas", "100.000,00", "106.466,74", "+6.466,74", ""],
            ["Sai para fornecedores e despesas", "67.000,00", "67.485,52", "+485,52", ""],
            ["Sai para impostos", "10.193,00", "11.305,66", "+1.112,66", ""],
            ["Fica", "22.807,00", "27.675,56", "+4.868,56", ""],
            ["Split: no máximo, por mês", "—", "8.295,73", "", ""],
            ["Split: no mínimo, se o crédito já abateu", "—", "2.971,75", "", ""],
            ["Giro, se o cliente paga à vista", "—", "−12.443,60", "", ""],
            ["Giro, se o cliente paga em 30 dias", "—", "−4.147,86", "", ""],
            ["Giro, se o cliente paga em 60 dias", "—", "+4.147,86", "", ""],
        ], Linhas(p));
        Assert.Contains("ganha cerca de R$ 4.147,86", PaginasDaEmpresa.Caixa(Contas(Empresa with { DiasParaReceber = 60 }), Marco).Resposta);
        Assert.Contains("como hoje", PaginasDaEmpresa.Caixa(Contas(), "2027-01").Resposta);
    }

    [Fact]
    public void Resultado_vai_ate_antes_do_IRPJ()
    {
        var p = PaginasDaEmpresa.Resultado(Contas(Empresa with { OutrasDespesas = 19_470 }), Marco);
        Assert.Equal("No fim do mês sobram R$ 27.675,56 em março de 2027: R$ 4.868,56 a mais que hoje.", p.Resposta);
        Assert.Equal("Depois de pessoal, juros e outras despesas, ficam R$ 8.205,56 antes de IRPJ e CSLL.", p.Complemento);
        Assert.Equal(
        [
            ["Vendas", "100.000,00", "106.466,74", "101.057,85", ""],
            ["Impostos das vendas", "−20.993,00", "−27.459,74", "−22.050,85", ""],
            ["Venda sem impostos", "79.007,00", "79.007,00", "79.007,00", ""],
            ["Mercadorias, depois do crédito", "−49.200,00", "−44.649,00", "−44.649,00", ""],
            ["Despesas, depois do crédito", "−7.000,00", "−6.682,44", "−6.055,80", ""],
            ["Sobra do mês", "22.807,00", "27.675,56", "28.302,20", ""],
            ["Pessoal, juros e outras despesas", "−19.470,00", "−19.470,00", "−19.470,00", ""],
            ["Antes de IRPJ e CSLL", "3.337,00", "8.205,56", "8.832,20", ""],
        ], Linhas(p));
        Assert.Equal(6, PaginasDaEmpresa.Resultado(Contas(), Marco).Tabela.Linhas.Count);
        Assert.Equal(["Hoje", "2033"], PaginasDaEmpresa.Resultado(Contas(), "2033").Tabela.Colunas);
    }

    public static TheoryData<string> Periodos => [.. T.Periodos(H.InicioDaCobranca).Select(p => p.Id)];

    /// <summary>Todo número que se clica abre uma linha que existe e tem o mesmo valor.</summary>
    [Theory]
    [MemberData(nameof(Periodos))]
    public void Todo_numero_abre_a_conta_dele(string periodo)
    {
        DadosDaEmpresa[] empresas =
        [
            Empresa with { OutrasDespesas = 1_000 }, ComProdutos, Loja.NoSimples, Loja.NoSimples with { PorForaDoDas = true }, Empresa with { Regime = RegimeVendedor.LucroReal },
            Loja.Presumido with { Grupos = [Loja.Venda(1_000), Loja.Mercadoria(60_000)] }, Empresa with { RepasseDosFornecedores = 50 }, Loja.Presumido with { Grupos = [] },
        ];
        foreach (var c in empresas.SelectMany(e => new[] { Contas(e), Contas(e, Segurando) }))
        {
            foreach (var p in new[] { PaginasDaEmpresa.VisaoGeral(c, periodo), PaginasDaEmpresa.Vendas(c, periodo), PaginasDaEmpresa.Compras(c, periodo), PaginasDaEmpresa.Fiscal(c, periodo), PaginasDaEmpresa.Caixa(c, periodo), PaginasDaEmpresa.Resultado(c, periodo) })
            {
                Assert.InRange(p.Numeros.Count, 2, 4);
                Assert.Equal(p.Numeros.Count, p.Numeros.Select(n => n.Medida).Distinct().Count());
                Assert.All(p.Tabela.Linhas, l => Assert.Equal(p.Tabela.Colunas.Count, l.Celulas.Count));
                foreach (var (celula, coluna) in p.Tabela.Linhas.SelectMany(l => l.Celulas.Zip(p.Tabela.Colunas)).Where(x => x.First.Linha.Length > 0))
                {
                    var linha = c.Memoria(celula.Periodo, celula.Grupo).First(l => l.Id == celula.Linha);
                    Assert.NotEmpty(linha.Fontes);
                    // A diferença abre a conta do valor novo.
                    if (coluna != "Diferença" && !celula.Texto.StartsWith('+'))
                    {
                        Assert.Equal(FormatoBr.Numero(Math.Abs(linha.Valor)), celula.Texto.TrimStart('−'));
                    }
                }
            }
        }
    }

    [Fact]
    public void O_que_fica_fora_da_conta_aparece_em_todas_as_paginas()
    {
        var gas = Loja.Mercadoria(3_000, "gas") with { Nome = "Gás de cozinha" };
        gas = gas with { Operacao = gas.Operacao with { Classificacao = T.ClassificacoesDoProduto("27111910").First(k => !k.TemConta).Codigo, Produto = "27111910" } };
        var c = Contas(Empresa with { Grupos = [.. Empresa.Grupos, gas] });
        Assert.StartsWith("Gás de cozinha ficou fora da conta: R$ 3.000,00 por mês (", PaginasDaEmpresa.VisaoGeral(c, Marco).Limite);
        Assert.DoesNotContain(PaginasDaEmpresa.Compras(c, Marco).Tabela.Linhas, l => l.Titulo == "Gás de cozinha");
    }

    [Fact]
    public void O_que_fica_fora_da_conta_diz_a_parte_de_cada_area()
    {
        // Arrange
        var gas = Loja.Mercadoria(3_000, "gas") with { Nome = "Gás de cozinha" };
        gas = gas with { Operacao = gas.Operacao with { Classificacao = T.ClassificacoesDoProduto("27111910").First(k => !k.TemConta).Codigo, Produto = "27111910" } };
        var umaArea = Loja.Presumido with { Grupos = [Loja.Venda(100_000), Loja.Mercadoria(57_000), gas] };
        var duas = umaArea with { Grupos = [.. umaArea.Grupos, gas with { Id = "gas2", Area = Area.Despesas }] };

        // Act
        var (so, mais) = (PaginasDaEmpresa.Avisos(Contas(umaArea))[0], PaginasDaEmpresa.Avisos(Contas(duas))[0]);

        // Assert
        Assert.Equal("Gás de cozinha ficou fora da conta: R$ 3.000,00 por mês (5% das compras).", so);
        Assert.Equal("2 itens ficaram fora da conta: R$ 6.000,00 por mês (5% das compras e 100% das despesas).", mais);
    }

    [Fact]
    public void No_Simples_centavos_de_arredondamento_nao_viram_a_menos()
    {
        // Arrange: com vários produtos, o arredondamento de cada um se soma e passa de dois centavos.
        static Grupo Com(Grupo g, string ncm) => g with { Operacao = g.Operacao with { Produto = ncm } };
        var c = Contas(Loja.NoSimples with
        {
            Simples = new(AnexoSimples.II, 2_752_348, 50_000),
            Grupos =
            [
                Loja.Venda(10_289.26m), Com(Loja.Mercadoria(4_326.555m, "c1"), "10063021"),
                Com(Loja.Mercadoria(9_572.315m, "c2", RegimeVendedor.SimplesNacional), "73239300"),
                Com(Loja.Mercadoria(9_589.52m, "c3", RegimeVendedor.LucroPresumido), "33030010"),
                Com(Loja.Mercadoria(275.875m, "c4", RegimeVendedor.LucroPresumido), "73239300"),
            ],
        });
        Assert.InRange(c.Mes(Marco).Sobra - c.Hoje.Sobra, -1m, -0.0201m);

        // Act
        var paginas = ComAviso(c);
        var sobra = paginas.SelectMany(p => p.Numeros).First(n => n.Medida == Medida.SobraDoMes);

        // Assert
        Assert.All(paginas, p => Assert.DoesNotMatch(@"0,0\d a (menos|mais)", p.Resposta + " " + p.Complemento));
        Assert.Contains("quase", paginas[0].Resposta);
        Assert.True(sobra.QuaseIgual);
        Assert.Equal("quase igual a hoje", Textos.Contra(sobra, sobra.Valor));
    }

    private static PaginaDaEmpresa[] ComAviso(ContasDaEmpresa c) =>
    [
        PaginasDaEmpresa.VisaoGeral(c, Marco), PaginasDaEmpresa.Vendas(c, Marco), PaginasDaEmpresa.Compras(c, Marco),
        PaginasDaEmpresa.Fiscal(c, Marco), PaginasDaEmpresa.Caixa(c, Marco), PaginasDaEmpresa.Resultado(c, Marco),
    ];

    [Theory]
    [InlineData(360_000_000, false)]
    [InlineData(360_000_001, true)]
    public void Receita_acima_do_sublimite_e_avisada_em_toda_pagina(long receitaEmCentavos, bool avisa)
    {
        var c = Contas(Loja.NoSimples with { Simples = new(AnexoSimples.I, receitaEmCentavos / 100m, 50_000) });

        var paginas = ComAviso(c);

        Assert.All(paginas, p => Assert.Equal(avisa, p.Limite.Contains("sublimite", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(600_000, 150_000, null)]
    [InlineData(600_000, 150_001, "três vezes")]
    [InlineData(3_000_000, 400_000, null)]
    [InlineData(3_000_000, 500_000, "limite do Simples")]
    public void No_Simples_a_venda_do_mes_incompativel_e_avisada_sem_bloquear(int receita12Meses, int vendaDoMes, string? esperado)
    {
        // Arrange
        var c = Contas(Loja.NoSimples with { Simples = new(AnexoSimples.I, receita12Meses, 50_000), Grupos = [Loja.Venda(vendaDoMes)] });

        // Act
        var paginas = ComAviso(c);

        // Assert
        Assert.All(paginas, p => Assert.Equal(esperado is not null, p.Limite.Contains("Confira", StringComparison.Ordinal)));
        if (esperado is not null)
        {
            Assert.Contains(esperado, paginas[0].Limite);
        }
        Assert.NotEmpty(c.Resultado.Grupos);
    }

    [Theory]
    [InlineData(6_500_000, false)]
    [InlineData(6_500_001, true)]
    public void No_Presumido_o_mes_acima_do_limite_do_ano_e_avisado(int vendaDoMes, bool avisa)
    {
        // Arrange
        var c = Contas(Loja.Presumido with { Grupos = [Loja.Venda(vendaDoMes)] });

        // Act
        var paginas = ComAviso(c);

        // Assert
        Assert.All(paginas, p => Assert.Equal(avisa, p.Limite.Contains("R$ 78.000.000,00", StringComparison.Ordinal)));
    }

    [Fact]
    public void O_limite_conta_tambem_o_que_a_EFD_deixou_fora_por_ICMS_ST()
    {
        var c = Contas(Loja.Presumido with { Grupos = [Loja.Venda(6_000_000)], VendasComStFora = 600_000 });

        var avisos = PaginasDaEmpresa.Avisos(c);

        Assert.Contains(avisos, a => a.Contains("R$ 6.600.000,00", StringComparison.Ordinal));
    }

    [Fact]
    public void Compra_com_pergunta_em_aberto_e_avisada_ate_responder()
    {
        const string aviso = "Compra com pergunta em aberto entrou sem crédito.";
        var aberta = Loja.Presumido with { Grupos = [Loja.Venda(100_000), Loja.Mercadoria(60_000) with { FaltaResponder = true }] };
        var respondida = aberta with { Grupos = [.. aberta.Grupos.Select(g => g with { FaltaResponder = false })] };

        var (antes, depois) = (ComAviso(Contas(aberta)), ComAviso(Contas(respondida)));

        Assert.All(antes, p => Assert.Contains(aviso, p.Limite));
        Assert.All(depois, p => Assert.DoesNotContain(aviso, p.Limite));
    }

    /// <summary>Fiscal e Caixa já dizem do saldo com as palavras delas. Onde não dizem, o aviso entra.</summary>
    [Fact]
    public void Saldo_credor_e_avisado_uma_vez_em_cada_pagina()
    {
        var c = Contas(Loja.Presumido with { Grupos = [Loja.Venda(1_000), Loja.Mercadoria(60_000)] });
        static int Vezes(PaginaDaEmpresa p) =>
            new[] { p.Complemento, p.Limite }.Concat(p.Tabela.Linhas.Select(l => l.Titulo))
                .Count(t => t.Contains("saldo credor", StringComparison.Ordinal) || t.Contains("de crédito, a devolver", StringComparison.Ordinal));

        var paginas = ComAviso(c);

        Assert.All(paginas, p => Assert.Equal(1, Vezes(p)));
        // Em 2026 a Fiscal fala de outra coisa, e o aviso volta.
        Assert.Contains("saldo credor", PaginasDaEmpresa.Fiscal(c, "2026").Limite);
    }

    [Fact]
    public void Sem_saldo_credor_nao_ha_aviso_dele() => Assert.All(ComAviso(Contas()), p => Assert.DoesNotContain("saldo credor", p.Limite));

    [Fact]
    public void Avisos_vem_em_ordem_e_antes_do_limite_da_pagina()
    {
        var gas = Loja.Mercadoria(3_000, "gas") with { Nome = "Gás de cozinha" };
        gas = gas with { Operacao = gas.Operacao with { Classificacao = T.ClassificacoesDoProduto("27111910").First(k => !k.TemConta).Codigo, Produto = "27111910" } };
        var c = Contas(Loja.NoSimples with
        {
            PorForaDoDas = true,
            Simples = new(AnexoSimples.I, 4_000_000, 50_000),
            Grupos = [Loja.Venda(1_000), Loja.Mercadoria(60_000), Loja.Energia(1_000) with { FaltaResponder = true }, gas],
        });

        var p = PaginasDaEmpresa.VisaoGeral(c, Marco);

        string[] trechos = ["fora da conta", "sublimite", "pergunta em aberto", "saldo credor", "aceitam o preço maior", PaginasDaEmpresa.Estimativa];
        var lugares = trechos.Select(t => p.Limite.IndexOf(t, StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, lugares);
        Assert.Equal(lugares.Order(), lugares);
        // O quinto é a premissa de quem está por fora, repassando: vem depois do que muda o total.
        Assert.Equal(5, p.Avisos.Count);
        Assert.Equal(string.Join(' ', p.Avisos.Append(PaginasDaEmpresa.Estimativa)), p.Limite);
    }

    // O calendário do Ato Conjunto RFB/CGIBS 15/2026, e a regra que vem depois dele.
    [Theory]
    [InlineData("2027-03-01", "2027-05-31", "2027-04-30")]
    [InlineData("2027-04-01", "2027-06-30", "2027-06-30")]
    [InlineData("2027-06-01", "2027-08-13", "2027-08-13")]
    [InlineData("2027-10-01", "2027-12-15", "2027-12-15")]
    [InlineData("2027-11-01", "2027-12-31", "2027-12-31")]
    [InlineData("2027-12-01", "2028-01-31", "2028-01-31")]
    [InlineData("2028-01-01", "2028-02-25", "2028-02-25")]
    public void E16_vencimentos(string mes, string cbs, string ibs) => Assert.Equal((DateOnly.Parse(cbs), DateOnly.Parse(ibs)),
        (Calendario.Vence(Imposto.Cbs, DateOnly.Parse(mes), T), Calendario.Vence(Imposto.Ibs, DateOnly.Parse(mes), T)));

    [Fact]
    public void Agenda_tem_um_compromisso_por_vencimento()
    {
        var ics = Calendario.ParaAgenda(T, new(2026, 12, 26, 10, 0, 0, TimeSpan.Zero));
        var linhas = ics.Split("\r\n");
        Assert.Equal(("BEGIN:VCALENDAR", "END:VCALENDAR", ""), (linhas[0], linhas[^2], linhas[^1]));
        Assert.Equal((20, 20), (linhas.Count(l => l == "BEGIN:VEVENT"), linhas.Count(l => l == "END:VEVENT")));
        Assert.Equal(20, linhas.Where(l => l.StartsWith("UID:")).Distinct().Count());
        Assert.Contains("DTSTART;VALUE=DATE:20270531", linhas);
        Assert.Contains("SUMMARY:CBS das vendas de 03/2027", linhas);
        Assert.All(linhas, l => Assert.InRange(System.Text.Encoding.UTF8.GetByteCount(l), 0, 75));
        var inteiro = ics.Replace("\r\n ", "").Split("\r\n").Where(l => l.StartsWith("DESCRIPTION:")).ToList();
        Assert.Equal((2, 18), (inteiro.Count(l => l.Contains("banco não abre")), inteiro.Count(l => l.EndsWith("pode adiantar o dia. Confirme."))));
    }

    [Fact]
    public void ST_fora_da_conta_e_avisado_com_valor_e_parte_sem_mudar_os_numeros()
    {
        // Arrange
        var sem = Loja.Presumido with { Grupos = [Loja.Venda(22_000), Loja.Mercadoria(9_000)] };
        var com = sem with { VendasComStFora = 3_000, ComprasComStFora = 1_000 };

        // Act
        var paginas = ComAviso(Contas(com));

        // Assert
        Assert.All(paginas, p => Assert.Contains("A EFD trouxe R$ 3.000,00 por mês de vendas com ICMS-ST (12% das vendas), que ficaram fora da conta.", p.Limite));
        Assert.All(paginas, p => Assert.Contains("de compras com ICMS-ST (10% das compras)", p.Limite));
        Assert.Equal(Linhas(PaginasDaEmpresa.VisaoGeral(Contas(sem), Marco)), Linhas(PaginasDaEmpresa.VisaoGeral(Contas(com), Marco)));
    }

    [Theory]
    [InlineData(OrigemDoDado.Lido, "EFD ICMS/IPI, C170", true)]
    [InlineData(OrigemDoDado.Lido, "ECD, custo e estoque", false)]
    [InlineData(OrigemDoDado.Informado, null, false)]
    public void Arquivo_da_EFD_sem_o_valor_diz_que_nao_sabe(OrigemDoDado origem, string? deOnde, bool avisa)
    {
        var empresa = Loja.Presumido with { Grupos = [Loja.Venda(22_000) with { Origem = origem, DeOnde = deOnde }] };

        var p = PaginasDaEmpresa.VisaoGeral(Contas(empresa), Marco);

        Assert.Equal(avisa, p.Limite.Contains("não guarda se havia vendas com ICMS-ST", StringComparison.Ordinal));
    }
}
