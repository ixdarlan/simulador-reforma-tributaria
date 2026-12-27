using Simulador.Motor;

namespace Simulador.Testes;

/// <summary>As quatro contas que partem da venda aberta. Os números são os do plano.</summary>
public class FerramentasTestes
{
    private static readonly Hipoteses H = new();
    private static readonly ITabelas T = Casos.Tabelas;

    private static decimal[] Precos(decimal sobra, Operacao op) =>
        [.. PrecoParaSobrar.Calcular(sobra, op, H, T).Where(p => p.Periodo is not ("2026" or "2027-01" or "2028")).Select(p => p.PrecoFinal)];

    [Fact]
    public void Preco_para_sobrar_em_mercadoria() =>
        Assert.Equal([1075.06m, 1078.05m, 1060.43m, 1055.61m, 1050.98m, 1046.55m, 1023.28m], Precos(800, Casos.Mercadoria()));

    [Fact]
    public void Preco_para_sobrar_em_servico() =>
        Assert.Equal([1094.69m, 1163.16m, 1163.14m, 1176.56m, 1189.84m, 1202.99m, 1279.10m], Precos(1000, Casos.Servico()));

    [Fact]
    public void Preco_para_sobrar_no_Simples() =>
        Assert.Equal([1023.60m, 1023.60m, 1023.61m, 1023.60m, 1023.61m, 1023.60m, 1023.60m], Precos(950, Casos.DoSimples(AnexoSimples.I, 600_000, 50_000)));

    [Fact]
    public void Fabricante_ve_o_preco_da_mercadoria_e_o_preco_com_IPI()
    {
        var venda = Casos.Mercadoria() with { Papel = PapelDoVendedor.Fabrica, Hoje = new() { Icms = 18, Ipi = 10 } };
        var hoje = PrecoParaSobrar.Calcular(800, venda, H, T)[0];
        Assert.Equal((1099.19m, 1209.11m), (hoje.Valor, hoje.PrecoFinal));
    }

    [Fact]
    public void O_frete_sai_do_valor_e_fica_no_preco()
    {
        var semFrete = PrecoParaSobrar.Calcular(800, Casos.Mercadoria(), H, T);
        var comFrete = PrecoParaSobrar.Calcular(800, Casos.Mercadoria() with { Frete = 100, Desconto = 20 }, H, T);
        Assert.Equal(semFrete.Select(p => p.PrecoFinal), comFrete.Select(p => p.PrecoFinal));
        Assert.All(semFrete.Zip(comFrete), p => Assert.Equal(p.First.Valor - 80, p.Second.Valor));
    }

    [Fact]
    public void No_periodo_de_teste_o_preco_e_o_de_hoje()
    {
        var precos = PrecoParaSobrar.Calcular(800, Casos.Mercadoria(), H, T);
        Assert.Equal(["hoje", "2026", "2027-01"], precos.Where(p => p.PrecoFinal == 1075.06m).Select(p => p.Periodo));
    }

    [Fact]
    public void Imposto_que_come_o_preco_inteiro_nao_tem_preco_para_sobrar() =>
        Assert.Empty(PrecoParaSobrar.Calcular(800, Casos.Mercadoria() with { Papel = PapelDoVendedor.Fabrica, Hoje = new() { Icms = 40, Ipi = 300 } }, H, T));

    [Fact]
    public void Menor_preco_em_que_sobra_o_pedido()
    {
        var acaso = new Random(20261225);
        string[] estados = ["SP", "RJ", "BA", "AM"];
        for (var i = 0; i < 500; i++)
        {
            var simples = i % 5 == 0;
            var servico = i % 3 == 0;
            var venda = (simples ? Casos.DoSimples((AnexoSimples)acaso.Next(5), acaso.Next(1, 3_600_000), 1) : servico ? Casos.Servico() : Casos.Mercadoria()) with
            {
                Destino = estados[acaso.Next(4)],
                Papel = (PapelDoVendedor)acaso.Next(3),
                Hoje = new() { Icms = acaso.Next(0, 26), Fcp = acaso.Next(3), Iss = acaso.Next(2, 6), Ipi = acaso.Next(0, 3) * 5, ReducaoDaBase = acaso.Next(0, 3) * 10 },
            };
            var sobra = acaso.Next(1, 500_000) / 100m;
            foreach (var preco in PrecoParaSobrar.Calcular(sobra, venda, H, T))
            {
                Assert.True(preco.Sobra >= sobra, $"{i}, {preco.Periodo}: pediu {sobra} e sobram {preco.Sobra}");
                var menos = Sobra(preco, venda, -0.01m);
                Assert.True(menos < sobra, $"{i}, {preco.Periodo}: um centavo a menos ainda deixa {menos} de {sobra}");
            }
        }
    }

    private static decimal Sobra(PrecoDoPeriodo preco, Operacao venda, decimal mais)
    {
        if (preco.Periodo is "hoje" or "2026" or "2027-01")
        {
            return CalculoHoje.Calcular(venda with { Valor = preco.Valor + mais }, H, T).PrecoLiquido;
        }
        var periodo = Casos.Periodo(preco.Periodo);
        return venda.Vendedor == RegimeVendedor.SimplesNacional
            ? CalculoReforma.CalcularComPrecoFinal(preco.PrecoFinal + mais, venda, periodo, H, T).PrecoLiquido
            // Fora do Simples nem todo preço existe: o anterior é o de um centavo a menos de sobra.
            : CalculoReforma.Calcular(preco.Sobra - 0.01m, venda, periodo, H, T) is var anterior && anterior.PrecoFinal < preco.PrecoFinal ? anterior.PrecoLiquido : preco.Sobra;
    }

    private static readonly Operacao Compra = Casos.Mercadoria() with { Comprador = TipoComprador.LucroReal, CompradorRevende = true };
    private static readonly DadosDoSimples Pequena = new(AnexoSimples.I, 600_000, 50_000);

    private static IReadOnlyList<CustoDaProposta> Comparar(params Proposta[] propostas) => CompararFornecedores.Calcular(Compra, propostas, H, T);

    [Fact]
    public void Custo_de_cada_fornecedor_depois_do_credito()
    {
        var custos = Comparar(new("A", RegimeVendedor.LucroReal, 10_000, 18), new("B", RegimeVendedor.SimplesNacional, 9_000, 18, Pequena));
        decimal[] De(string nome) => [.. custos.Where(c => c.Proposta.Nome == nome && c.Periodo is not ("2026" or "2027-01" or "2028")).Select(c => c.Custo)];
        Assert.Equal([7441.50m, 7420.81m, 7544.12m, 7578.57m, 7611.91m, 7644.19m, 7818.00m], De("A"));
        Assert.Equal([7950.72m, 8682.92m, 8682.92m, 8682.92m, 8682.93m, 8682.92m, 8682.92m], De("B"));
        Assert.Equal(7691.80m, custos.Single(c => c is { Periodo: "2027-03", Proposta.Nome: "B" }).PrecoQueEmpata);
        Assert.Equal(10_000m, custos.Single(c => c is { Periodo: "2027-03", Proposta.Nome: "A" }).PrecoQueEmpata);
    }

    [Theory]
    [InlineData("2027-03", false, 352.30, 9647.70, 7691.79)]
    [InlineData("2027-03", true, 1168.21, 8831.79, 8402.39)]
    [InlineData("2033", true, 2182.00, 7818.00, 10000)]
    public void Simples_por_fora_da_mais_credito(string periodo, bool porFora, decimal credito, decimal custo, decimal empate)
    {
        var simples = Comparar(new("A", RegimeVendedor.LucroReal, 10_000, 18), new("B", RegimeVendedor.SimplesNacional, 10_000, 18, Pequena, porFora))
            .Single(c => c.Periodo == periodo && c.Proposta.Nome == "B");
        Assert.Equal((credito, custo, empate), (simples.Credito, simples.Custo, simples.PrecoQueEmpata));
    }

    [Fact]
    public void Por_fora_so_existe_quando_a_CBS_comeca()
    {
        var custos = Comparar(new("dentro", RegimeVendedor.SimplesNacional, 10_000, 18, Pequena), new("fora", RegimeVendedor.SimplesNacional, 10_000, 18, Pequena, true));
        foreach (var periodo in new[] { "hoje", "2026", "2027-01" })
        {
            Assert.Single(custos.Where(c => c.Periodo == periodo).Select(c => c.Custo).Distinct());
            Assert.DoesNotContain(custos.Where(c => c.Periodo == periodo).SelectMany(c => c.Memoria), l => l.Id == "cbs");
        }
    }

    [Fact]
    public void A_proposta_e_uma_revenda_pelo_preco_da_nota()
    {
        Proposta[] propostas = [new("A", RegimeVendedor.LucroReal, 10_000, 18), new("B", RegimeVendedor.LucroPresumido, 9_000, 12)];
        var modelo = Compra with { Produto = "22030000", CategoriaDoSeletivo = "cerveja" };
        IEnumerable<(string, decimal, decimal)> Custos(Operacao m) => CompararFornecedores.Calcular(m, propostas, H, T).Select(c => (c.Periodo, c.Credito, c.Custo));
        var suja = modelo with { Valor = 77, Frete = 50, Seguro = 5, Outras = 3, Desconto = 2, Papel = PapelDoVendedor.Fabrica, Hoje = modelo.Hoje with { Ipi = 10, Icms = 7 } };
        Assert.Equal(Custos(modelo), Custos(suja));
    }

    [Fact]
    public void O_preco_da_proposta_fica_o_mesmo_e_a_conta_diz_isso() =>
        Assert.All(Comparar(new("A", RegimeVendedor.LucroReal, 10_000, 18), new("B", RegimeVendedor.LucroReal, 9_000, 18)).Where(c => c.Periodo == "2033"),
            c => Assert.Equal("o que leva ao preço final mantido", c.Memoria.Single(l => l.Id == "precoLiquido").Formula));

    [Fact]
    public void Por_fora_o_produto_que_nao_da_credito_continua_sem_dar()
    {
        var hotel = Compra with { Tipo = TipoOperacao.Servico, Classificacao = "200048" };
        var custos = CompararFornecedores.Calcular(hotel, [new("A", RegimeVendedor.SimplesNacional, 1000, 0, Pequena with { Anexo = AnexoSimples.III }, true), new("B", RegimeVendedor.LucroReal, 1000, 0)], H, T);
        Assert.All(custos.Where(c => c.Periodo == "2033"), c => Assert.Equal(0, c.Credito));
    }

    [Fact]
    public void Os_trechos_do_mais_barato_cobrem_todos_os_periodos_e_batem_com_o_menor_custo()
    {
        // Arrange
        var custos = Comparar(new("A", RegimeVendedor.LucroReal, 10_000, 18), new("B", RegimeVendedor.SimplesNacional, 8_600, 18, Pequena));
        var periodos = custos.Select(c => c.Periodo).Distinct().ToList();

        // Act
        var trechos = CompararFornecedores.MaisBaratas(custos);

        // Assert
        Assert.Equal((periodos[0], periodos[^1]), (trechos[0].De, trechos[^1].Ate));
        foreach (var trecho in trechos)
        {
            var dentro = periodos.Skip(periodos.IndexOf(trecho.De)).Take(periodos.IndexOf(trecho.Ate) - periodos.IndexOf(trecho.De) + 1);
            Assert.All(dentro, p => Assert.Equal(trecho.Propostas, custos.Where(c => c.Periodo == p && c.Custo == custos.Where(x => x.Periodo == p).Min(x => x.Custo)).Select(c => c.Proposta.Nome)));
        }
        Assert.All(trechos.Zip(trechos.Skip(1)), par => Assert.NotEqual(par.First.Propostas, par.Second.Propostas));
    }

    [Fact]
    public void Propostas_iguais_empatam_num_trecho_so()
    {
        // Arrange
        var custos = Comparar(new("A", RegimeVendedor.LucroReal, 10_000, 18), new("B", RegimeVendedor.LucroReal, 10_000, 18));

        // Act
        var trecho = Assert.Single(CompararFornecedores.MaisBaratas(custos));

        // Assert
        Assert.Equal(["A", "B"], trecho.Propostas);
    }

    [Theory]
    [InlineData(TipoComprador.LucroReal)]
    [InlineData(TipoComprador.ConsumidorFinal)]
    public void Comparar_vendas_leva_o_credito_e_o_custo_de_quem_compra(TipoComprador comprador)
    {
        // Arrange
        var a = Compra with { Comprador = comprador };
        var b = a with { Vendedor = RegimeVendedor.LucroPresumido };

        // Act
        var linhas = CompararVendas.Calcular(a, b, H, H, T);

        // Assert: o mesmo número que a tela da venda dá a quem compra.
        var daVenda = Comparador.Comparar(a, H, T).Custos;
        Assert.Equal(daVenda.Select(c => (c.Periodo, c.Creditos, c.Custo)), linhas.Select(l => (l.Periodo, l.CompradorDeA.Creditos, l.CompradorDeA.Custo)));
        Assert.All(linhas, l => Assert.Equal(l.B.PrecoFinal - l.CompradorDeB.Creditos, l.CompradorDeB.Custo));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void De_duas_a_quatro_propostas(int quantas) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Comparar([.. Enumerable.Range(1, quantas).Select(i => new Proposta($"{i}", RegimeVendedor.LucroReal, 100, 18))]));

    [Theory]
    [InlineData("2027-03", 557.22, 4636.69, 1741.92, 962.73, 573.13, 104.7)]
    [InlineData("2029", 677.65, 4879.27, 1693.96, 858.07, 440.13, 100.5)]
    [InlineData("2030", 798.08, 5622.16, 1879.81, 898.38, 407.67, 98.3)]
    [InlineData("2031", 918.52, 6344.76, 2041.98, 913.89, 349.85, 96.2)]
    [InlineData("2032", 1038.95, 7048.07, 2181.68, 905.86, 267.95, 94.2)]
    [InlineData("2033", 1761.54, 10910.01, 2602.46, 420.46, -670.55, 83.9)]
    public void Simples_dentro_e_fora_do_DAS(string periodo, decimal noDas, decimal debito, decimal com30, decimal com40, decimal com45, decimal empate)
    {
        DentroEFora Com(decimal compras) => SimplesForaDoDas.Calcular(Pequena, [new(compras, 18)], H, T).Single(d => d.Periodo == periodo);
        var d = Com(40_000);
        Assert.Equal((noDas, debito, empate), (d.NoDas, d.Debito, decimal.Round(d.EmpateNaNota, 1)));
        Assert.Equal((com30, com40, com45), (Com(30_000).Diferenca, d.Diferenca, Com(45_000).Diferenca));
        Assert.Equal(debito - noDas, d.CreditoDosClientes);
        Assert.Equal(d.Debito - d.Credito, d.PorFora);
    }

    /// <summary>Casos do parecer do ciclo 2: compras de R$ 30.000,00 nas notas. Tolerância de um centavo e de um centésimo.</summary>
    [Theory]
    [InlineData("2027-03", 1741.91, 4079.47, 2039.73, 4.12, 8.23, 9.24)]
    [InlineData("2029", 1693.96, 4201.62, 2100.81, 4.01, 8.03, 9.54)]
    [InlineData("2031", 2041.99, 5426.25, 2713.12, 4.98, 9.97, 12.67)]
    [InlineData("2033", 2602.46, 9148.46, 4574.23, 6.99, 13.97, 23.40)]
    public void Credito_dos_clientes_e_reajustes_seguem_a_parte_vendida_para_empresas(
        string periodo, decimal aMais, decimal credito100, decimal credito50, decimal empate100, decimal empate50, decimal maximo)
    {
        // Arrange
        DentroEFora Com(decimal parte) => SimplesForaDoDas.Calcular(Pequena, [new(30_000, 18)], H, T, parte).Single(d => d.Periodo == periodo);

        // Act
        var (toda, metade, nenhuma) = (Com(100), Com(50), Com(0));

        // Assert
        Perto(aMais, toda.Diferenca);
        Perto(credito100, toda.CreditoDosClientes);
        Perto(credito50, metade.CreditoDosClientes);
        Assert.Equal(0, nenhuma.CreditoDosClientes);
        Perto(empate100, toda.ReajusteDeEmpate!.Value);
        Perto(empate50, metade.ReajusteDeEmpate!.Value);
        Perto(maximo, toda.ReajusteMaximoDoCliente!.Value);
        Perto(maximo, metade.ReajusteMaximoDoCliente!.Value);
        Assert.Null(nenhuma.ReajusteDeEmpate);
        Assert.Null(nenhuma.ReajusteMaximoDoCliente);
    }

    // O ISS não vira crédito de ninguém: em serviço ele não sai do custo do cliente (parecer do ciclo 2).
    [Theory]
    [InlineData("2027-03", 7.63)]
    [InlineData("2032", 11.72)]
    public void Em_servico_o_reajuste_maximo_nao_desconta_o_ISS(string periodo, double maximo)
    {
        // Arrange
        DadosDoSimples servico = new(AnexoSimples.III, 1_200_000, 100_000);

        // Act
        var d = SimplesForaDoDas.Calcular(servico, [], H, T).Single(x => x.Periodo == periodo);

        // Assert
        Assert.Equal((decimal)maximo, d.ReajusteMaximoDoCliente);
        Assert.DoesNotContain("ISS", d.Memoria.Single(l => l.Id == "reajusteMaximo").ToString(), StringComparison.Ordinal);
    }

    private static void Perto(decimal esperado, decimal obtido) => Assert.InRange(obtido, esperado - 0.01m, esperado + 0.01m);

    [Fact]
    public void Sem_diferenca_a_cobrir_nao_ha_reajuste_que_empata()
    {
        // Arrange
        var compras = new ComprasDoMes(45_000, 18);

        // Act
        var d = SimplesForaDoDas.Calcular(Pequena, [compras], H, T).Single(x => x.Periodo == "2033");

        // Assert
        Assert.True(d.Diferenca < 0);
        Assert.Null(d.ReajusteDeEmpate);
        Assert.NotNull(d.ReajusteMaximoDoCliente);
    }

    /// <summary>A16: pagar por fora depende de interpretação, mesmo quando as alíquotas já são oficiais.</summary>
    [Fact]
    public void Por_fora_nunca_e_dado_como_oficial() =>
        Assert.All(SimplesForaDoDas.Calcular(Pequena, [new(40_000, 18)], H, T), d => Assert.True(d.Situacao >= Situacao.Interpretacao, d.Periodo));

    [Fact]
    public void Credito_a_mais_dos_clientes() => Assert.Equal(4079.47m, SimplesForaDoDas.Calcular(Pequena, [new(40_000, 18)], H, T)[0].CreditoDosClientes);

    [Theory]
    [InlineData(AnexoSimples.I, 600_000)]
    [InlineData(AnexoSimples.II, 1_500_000)]
    [InlineData(AnexoSimples.III, 3_600_000)]
    [InlineData(AnexoSimples.V, 90_000)]
    public void No_empate_a_diferenca_e_zero(AnexoSimples anexo, decimal receita)
    {
        var dados = new DadosDoSimples(anexo, receita, 50_000);
        foreach (var periodo in SimplesForaDoDas.Calcular(dados, [new(3_000, 18), new(1_000, 7)], H, T))
        {
            var fator = periodo.EmpateNaNota / 100 * 50_000 / 4_000;
            var noEmpate = SimplesForaDoDas.Calcular(dados, [new(decimal.Round(3_000 * fator, 2), 18), new(decimal.Round(1_000 * fator, 2), 7)], H, T);
            Assert.InRange(noEmpate.Single(p => p.Periodo == periodo.Periodo).Diferenca, -0.02m, 0.02m);
        }
        var umaTaxa = SimplesForaDoDas.Calcular(dados, [new(0, 18)], H, T)[0];
        Assert.Equal(SimplesNacional.ComprasNaNotaParaEmpatar(dados, Casos.Periodo(umaTaxa.Periodo), H, T, 18), umaTaxa.EmpateNaNota, 10);
    }

    [Fact]
    public void Acima_do_sublimite_nao_ha_conta() => Assert.Empty(SimplesForaDoDas.Calcular(Pequena with { Receita12Meses = 3_600_000.01m }, [], H, T));

    [Fact]
    public void Diferenca_entre_duas_vendas()
    {
        var a = Casos.Mercadoria();
        var linhas = CompararVendas.Calcular(a, a with { Vendedor = RegimeVendedor.LucroPresumido }, H, H, T).ToDictionary(d => d.Periodo);
        (string, decimal, decimal, decimal, decimal)[] esperado =
        [
            ("hoje", 255.85m, 209.93m, -45.92m, 0), ("2027-03", 258.63m, 274.61m, 15.98m, 61.90m),
            ("2029", 242.25m, 257.20m, 14.95m, 60.87m), ("2033", 207.70m, 220.52m, 12.82m, 58.74m),
        ];
        Assert.All(esperado, e => Assert.Equal(e, (e.Item1, linhas[e.Item1].A.TotalTributos, linhas[e.Item1].B.TotalTributos, linhas[e.Item1].Impostos, linhas[e.Item1].Preco)));
        Assert.All(linhas.Values, d => Assert.Equal(d.Preco - d.Impostos, d.Sobra));
    }

    private static Operacao NoSimplesDoExemplo => Casos.Mercadoria() with { Vendedor = RegimeVendedor.SimplesNacional, Simples = new(AnexoSimples.I, 600_000, 50_000) };

    /// <summary>Casos do parecer do ciclo 2: venda de R$ 1.000,00 no Lucro Real (A) e no Simples (B), preço mantido.</summary>
    [Theory]
    [InlineData("hoje", 600, false, 102.34, 35.23)]
    [InlineData("hoje", 900, false, 25.58, 35.23)]
    [InlineData("hoje", 1100, false, 0, 35.23)]
    [InlineData("hoje", 600, true, 147.85, 35.23)]
    [InlineData("2027-03", 600, false, 103.17, 35.23)]
    [InlineData("2033", 600, false, 87.28, 35.23)]
    public void O_credito_das_compras_abate_o_imposto_de_quem_tem_direito(string periodo, decimal valor, bool semPisCofins, decimal real, decimal simples)
    {
        // Arrange
        var segurando = H with { Preco = HipoteseDePreco.SegurarPreco };

        // Act
        var d = CompararVendas.Calcular(Casos.Mercadoria(), NoSimplesDoExemplo, segurando, segurando, T, new(valor, 18, semPisCofins)).Single(l => l.Periodo == periodo);

        // Assert
        Assert.InRange(d.APagarDeA, real - 0.01m, real + 0.01m);
        Assert.InRange(d.APagarDeB, simples - 0.01m, simples + 0.01m);
        Assert.Equal(d.APagarDeB - d.APagarDeA, d.Impostos);
        Assert.Null(d.CreditoDeB?.Usado is > 0 ? "o Simples dentro do DAS não tem crédito" : null);
    }

    /// <summary>Cada tributo abate só o seu: o que sobra é saldo credor, e não reduz os outros.</summary>
    [Fact]
    public void O_credito_que_passa_do_debito_vira_saldo_credor()
    {
        // Arrange
        var compras = new ComprasDaVenda(1100, 18);

        // Act
        var hoje = CompararVendas.Calcular(Casos.Mercadoria(), NoSimplesDoExemplo, H, H, T, compras)[0];

        // Assert
        var saldo = hoje.CreditoDeA!.Saldo;
        Assert.Equal(18.00m, saldo[CreditoDeEntrada.Icms]);
        Assert.InRange(saldo[CreditoDeEntrada.PisCofins], 7.58m, 7.60m);
        Assert.Equal(255.85m, hoje.CreditoDeA.Usado);
        Assert.Equal(hoje.SobraDeA, hoje.A.Memoria.Single(l => l.Id == "sobraDepoisDoCredito").Valor);
    }

    [Fact]
    public void Sem_compras_a_conta_e_a_de_antes()
    {
        // Arrange
        var sem = CompararVendas.Calcular(Casos.Mercadoria(), NoSimplesDoExemplo, H, H, T);

        // Act
        var zeradas = CompararVendas.Calcular(Casos.Mercadoria(), NoSimplesDoExemplo, H, H, T, new(0, 18));

        // Assert
        Assert.Equal(sem.Select(l => (l.Impostos, l.Sobra)), zeradas.Select(l => (l.Impostos, l.Sobra)));
        Assert.All(zeradas, l => Assert.Null(l.CreditoDeA));
    }

    /// <summary>Quem não é do ICMS na venda não usa o ICMS da compra (LC 87, art. 20, § 3º).</summary>
    [Fact]
    public void Venda_de_servico_nao_usa_o_ICMS_da_compra()
    {
        // Arrange
        var servico = Casos.Servico();

        // Act
        var hoje = CompararVendas.Calcular(servico, servico with { Vendedor = RegimeVendedor.LucroPresumido }, H, H, T, new(600, 18))[0];

        // Assert
        Assert.DoesNotContain(CreditoDeEntrada.Icms, hoje.CreditoDeA!.Saldo.Keys);
        Assert.Equal(hoje.ImpostosDeA - hoje.CreditoDeA.Usado, hoje.APagarDeA);
    }

    [Fact]
    public void Iguais_nao_tem_diferenca() =>
        Assert.All(CompararVendas.Calcular(Casos.Servico(), Casos.Servico(), H, H, T), d => Assert.Equal((0m, 0m, 0m), (d.Impostos, d.Preco, d.Sobra)));

    [Fact]
    public void O_inicio_da_cobranca_e_o_de_A_nos_dois_lados()
    {
        var a = Casos.Mercadoria();
        var linhas = CompararVendas.Calcular(a, a, H with { InicioDaCobranca = Hipoteses.Janeiro }, H, T);
        Assert.All(linhas, d => Assert.Equal((d.Periodo, d.Periodo, 0m), (d.A.Periodo, d.B.Periodo, d.Impostos)));
        Assert.Contains(linhas, d => d.Periodo == "2027");
    }

    [Fact]
    public void Venda_sem_conta_na_reforma_so_tem_hoje()
    {
        var semConta = T.ClassificacoesDoProduto("27111910")[0].Codigo;
        var gas = Casos.Mercadoria() with { Produto = "27111910", Classificacao = semConta };
        Assert.Equal("hoje", Assert.Single(PrecoParaSobrar.Calcular(100, gas, H, T)).Periodo);
        Assert.Equal("hoje", Assert.Single(CompararVendas.Calcular(Casos.Mercadoria(), gas, H, H, T)).Periodo);
        Assert.All(CompararFornecedores.Calcular(gas, [new("A", RegimeVendedor.LucroReal, 10, 18), new("B", RegimeVendedor.LucroReal, 12, 18)], H, T), c => Assert.Equal("hoje", c.Periodo));
    }

    [Fact]
    public void Todo_numero_das_ferramentas_tem_conta()
    {
        void Tem(IReadOnlyList<LinhaDeMemoria> memoria, string id, decimal valor) => Assert.Equal(valor, memoria.Single(l => l.Id == id).Valor);
        foreach (var p in PrecoParaSobrar.Calcular(800, Casos.Mercadoria(), H, T))
        {
            Tem(p.Conta.Memoria, "precoFinal", p.PrecoFinal);
            Tem(p.Conta.Memoria, "precoLiquido", p.Sobra);
        }
        foreach (var c in Comparar(new("A", RegimeVendedor.LucroReal, 10_000, 18), new("B", RegimeVendedor.SimplesNacional, 9_000, 18, Pequena, true)))
        {
            Tem(c.Memoria, "creditos", c.Credito);
            Tem(c.Memoria, "custo", c.Custo);
            Tem(c.Memoria, "empate", c.PrecoQueEmpata);
        }
        foreach (var d in SimplesForaDoDas.Calcular(Pequena, [new(40_000, 18)], H, T))
        {
            Tem(d.Memoria, "noDas", d.NoDas);
            Tem(d.Memoria, "debito", d.Debito);
            Tem(d.Memoria, "credito", d.Credito);
            Tem(d.Memoria, "porFora", d.PorFora);
            Tem(d.Memoria, "diferenca", d.Diferenca);
            Tem(d.Memoria, "empate", decimal.Round(d.EmpateNaNota, 1));
            Tem(d.Memoria, "creditoDosClientes", d.CreditoDosClientes);
        }
    }
    /// <summary>LC 123, art. 13: o DAS junta IRPJ, CSLL e CPP, que a conta de fora dele não tem.</summary>
    [Fact]
    public void Real_contra_Simples_compara_so_os_tributos_dos_dois_lados()
    {
        // Arrange
        var a = Casos.Mercadoria();
        var b = a with { Vendedor = RegimeVendedor.SimplesNacional, Simples = new(AnexoSimples.I, 600_000, 1_000) };

        // Act
        var hoje = CompararVendas.Calcular(a, b, H, H, T)[0];

        // Assert
        Assert.Equal([Tributo.Irpj, Tributo.Csll, Tributo.Cpp], hoje.SoDeUmLado);
        Assert.Equal((255.85m, 35.23m, -220.62m), (hoje.ImpostosDeA, hoje.ImpostosDeB, hoje.Impostos));
        Assert.Equal((0m, 36.67m), (hoje.ForaDaDiferenca(hoje.A), hoje.ForaDaDiferenca(hoje.B)));
        Assert.Equal(hoje.B.PrecoFinal - 35.23m, hoje.SobraDeB);
        Assert.Equal(35.23m, hoje.B.Memoria.Single(l => l.Id == "sobreAVenda").Valor);
        Assert.Equal(36.67m, hoje.B.Memoria.Single(l => l.Id == "soDeUmLado").Valor);
        Assert.Equal(hoje.SobraDeA, hoje.A.Memoria.Single(l => l.Id == "sobraComparavel").Valor);
    }

    [Fact]
    public void Entre_duas_vendas_no_Simples_o_DAS_inteiro_se_compara()
    {
        // Arrange
        var a = Casos.Mercadoria() with { Vendedor = RegimeVendedor.SimplesNacional, Simples = new(AnexoSimples.I, 600_000, 1_000) };
        var b = a with { Valor = 2_000 };

        // Act
        var hoje = CompararVendas.Calcular(a, b, H, H, T)[0];

        // Assert
        Assert.Empty(hoje.SoDeUmLado);
        Assert.Equal(hoje.B.TotalTributos - hoje.A.TotalTributos, hoje.Impostos);
        Assert.DoesNotContain(hoje.A.Memoria, l => l.Id == "sobreAVenda");
    }


    // 3303.00.10 é perfume (monofásico); 1006.30.21 é arroz (alíquota zero).
    [Theory]
    [InlineData("33030010", PapelDoVendedor.Revende, true)]
    [InlineData("10063021", PapelDoVendedor.Revende, true)]
    [InlineData("39241000", PapelDoVendedor.Revende, false)]
    [InlineData("33030010", PapelDoVendedor.Fabrica, false)]
    public void Comparar_nao_cria_saldo_de_PIS_e_Cofins_em_compra_que_nao_da_credito(string ncm, PapelDoVendedor papel, bool semCredito)
    {
        var venda = Casos.Mercadoria() with { Vendedor = RegimeVendedor.LucroReal, Produto = ncm, Papel = papel, Revenda = TipoDeRevenda.Varejo };

        var hoje = CompararVendas.Calcular(venda, venda, H, H, T, new ComprasDaVenda(600, 18))[0];

        Assert.Equal(semCredito, CreditoDeEntrada.ProdutoSemCreditoDePisCofins(venda, H, T));
        if (semCredito)
        {
            Assert.DoesNotContain(CreditoDeEntrada.PisCofins, hoje.CreditoDeA!.Saldo.Keys);
            Assert.Equal(108m, hoje.CreditoDeA.Usado);
        }
        else
        {
            Assert.True(hoje.CreditoDeA!.Usado > 108);
        }
    }

    private static Operacao Revenda(string ncm, TipoDeRevenda tipo = TipoDeRevenda.Varejo) => Casos.Mercadoria() with
    {
        Vendedor = RegimeVendedor.LucroReal,
        Produto = ncm,
        Papel = PapelDoVendedor.Revende,
        Revenda = tipo,
        AtividadeDoComprador = AtividadeDoComprador.Varejo,
    };

    // O zero escolhido à mão pode ser só da venda (Zona Franca, isenção): a compra foi tributada (Lei 11.033, art. 17).
    [Fact]
    public void Zero_escolhido_a_mao_mantem_o_credito_da_compra()
    {
        var venda = Revenda("10063021");
        var aMao = venda with { Hoje = venda.Hoje with { PisCofins = PisCofinsHoje.Zero } };

        Assert.False(CreditoDeEntrada.ProdutoSemCreditoDePisCofins(aMao, H, T));
    }

    [Fact]
    public void Bebida_no_atacado_avisa_do_credito_que_a_conta_nao_calcula()
    {
        var refrigerante = Revenda("22021000", TipoDeRevenda.Atacado);

        var aviso = CreditoDeEntrada.AvisoDoProduto(refrigerante, H, refrigerante, H, T);

        Assert.Contains("Lei 13.097, art. 30", aviso);
        Assert.DoesNotContain("não dá crédito", aviso);
    }

    [Fact]
    public void Aviso_diz_o_lado_em_que_a_compra_nao_da_credito() =>
        Assert.EndsWith(" Em B.", CreditoDeEntrada.AvisoDoProduto(Revenda("39241000"), H, Revenda("33030010"), H, T));
}
