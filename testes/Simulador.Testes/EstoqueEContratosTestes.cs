using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Testes;

public class EstoqueEContratosTestes
{
    private static readonly TabelasEmbutidas T = Casos.Tabelas;
    private static readonly Hipoteses H = new();

    private static Grupo Maquina(decimal valor = 10_000) => new("maquina", "Máquina", Area.Bens, Casos.Mercadoria() with { Valor = valor });

    private static Grupo Servico(DateOnly inicio, DateOnly fim, bool travado = true) =>
        new("contrato", "Manutenção", Area.ContratosDeVenda, Casos.Servico() with { Valor = 10_000, Comprador = TipoComprador.LucroReal }) { Vigencia = new(inicio, fim, travado) };

    private static readonly DateOnly Jan2027 = new(2027, 1, 1), Dez2033 = new(2033, 12, 31);

    private static ContaDoContrato Conta(Grupo g, DadosDaEmpresa? e = null) => ContaDoContrato.Calcular(g, e ?? Loja.Presumido, H, T);

    private static ContasDaEmpresa Contas(DadosDaEmpresa e) => new(e, H, T);

    [Fact]
    public void E12_doze_itens_dao_doze_parcelas()
    {
        ItemDoInventario[] itens = [.. Enumerable.Range(1, 12).Select(i => new ItemDoInventario($"Item {i}", null, 10_000))];
        var credito = EstoqueDeAbertura.Total(EstoqueDeAbertura.ComDireito(itens, RegimeVendedor.LucroPresumido, T));
        Assert.Equal(11_100m, credito);
        Assert.Equal(925m, EstoqueDeAbertura.Parcela(credito));
        // Sem NCM não há como saber se é monofásico.
        Assert.Equal(0, EstoqueDeAbertura.ComDireito(itens, RegimeVendedor.LucroReal, T));
        Assert.Equal(0, EstoqueDeAbertura.ComDireito(itens, RegimeVendedor.SimplesNacional, T));
    }

    [Fact]
    public void Item_com_aliquota_zero_fica_fora_do_credito()
    {
        ItemDoInventario[] itens = [new("Panela", null, 10_000), new("Arroz", null, 5_000, ForaDoCredito: true)];
        // Pela Nota Técnica 13, o total é doze vezes a parcela arredondada: 12 × 77,08.
        Assert.Equal(924.96m, EstoqueDeAbertura.Total(EstoqueDeAbertura.ComDireito(itens)));
        // Com a lista, o total digitado antes não vale mais.
        var e = Loja.Presumido with { Inventario = itens };
        Assert.Equal(10_000m, e.EstoqueComCredito);
        Assert.Equal(77.08m, Contas(e).Mes("2027-03").Valor("estoque.parcela"));
    }

    [Theory]
    [InlineData("hoje", 10_000.00, 0, 10_000.00, 37.50)]
    [InlineData("2027-03", 10_027.88, 781.36, 9_246.52, 37.60)]
    [InlineData("2029", 9_863.99, 824.52, 9_039.47, null)]
    [InlineData("2030", 9_819.14, 963.68, 8_855.46, null)]
    [InlineData("2031", 9_776.11, 1_102.82, 8_673.29, null)]
    [InlineData("2032", 9_734.84, 1_241.98, 8_492.86, null)]
    [InlineData("2033", 9_518.42, 2_076.92, 7_441.50, 0.0)]
    public void E13_maquina(string periodo, decimal preco, decimal credito, decimal custo, double? icms)
    {
        var bem = BensDoAtivo.Calcular(Maquina(), Loja.Presumido, H, T).Single(b => b.Periodo == periodo);
        Assert.Equal((preco, credito, custo), (bem.Preco, bem.CreditoNaHora, bem.Custo));
        if (icms is { } esperado)
        {
            Assert.Equal((decimal)esperado, bem.IcmsPorMes);
        }
        Assert.Equal(bem.IcmsPorMes, bem.Memoria.Single(l => l.Id == "bem.icms").Valor);
    }

    [Fact]
    public void No_Lucro_Real_a_maquina_ja_da_PIS_e_Cofins_hoje_e_no_Simples_nada()
    {
        var real = BensDoAtivo.Calcular(Maquina(), Loja.Presumido with { Regime = RegimeVendedor.LucroReal }, H, T)[0];
        Assert.Equal((758.50m, 37.50m), (real.CreditoNaHora, real.IcmsPorMes));
        var simples = BensDoAtivo.Calcular(Maquina(), Loja.NoSimples, H, T);
        Assert.All(simples, b => Assert.Equal((0m, 0m), (b.CreditoNaHora, b.IcmsPorMes)));
    }

    [Fact]
    public void Quem_nao_toma_o_ICMS_da_maquina_so_perde_ele()
    {
        var g = Maquina() with { Operacao = Maquina().Operacao with { Creditos = new(false, null, null) } };
        var bem = BensDoAtivo.Calcular(g, Loja.Presumido, H, T).Single(b => b.Periodo == "2027-03");
        Assert.Equal((781.36m, 0m), (bem.CreditoNaHora, bem.IcmsPorMes));
    }

    [Fact]
    public void Bem_e_contrato_nao_mudam_o_mes_da_empresa()
    {
        var e = Loja.Presumido with { Grupos = [.. Loja.Presumido.Grupos, Maquina(), Servico(Jan2027, Dez2033)] };
        foreach (var (com, sem) in Contas(e).Resultado.Periodos.Zip(Contas(Loja.Presumido).Resultado.Periodos))
        {
            Assert.Equal((sem.Vendas, sem.Compras, sem.Sobra, sem.ARecolher), (com.Vendas, com.Compras, com.Sobra, com.ARecolher));
        }
    }

    [Fact]
    public void Muitas_maquinas_viram_uma_linha_no_fim()
    {
        var e = Loja.Presumido with { Grupos = [.. Loja.Presumido.Grupos, .. Enumerable.Range(1, 5).Select(i => Maquina() with { Id = $"m{i}", Nome = $"Máquina {i}" })] };
        var linhas = PaginasDaEmpresa.Estoque(Contas(e), "2027-03", maximo: 3).Tabela.Linhas;
        Assert.Equal(["Máquina 1", "Máquina 2", "Máquina 3"], linhas.Where(l => l.Titulo.StartsWith("Máquina", StringComparison.Ordinal)).Select(l => l.Titulo));
        Assert.Equal(("Outros 2", "20.000,00"), (linhas[^1].Titulo, linhas[^1].Celulas[0].Texto));
    }

    [Fact]
    public void E11_contrato_de_servico()
    {
        var k = Conta(Servico(Jan2027, Dez2033));
        ContratoNoPeriodo[] p = [.. k.Periodos.Where(x => x.Meses > 0)];
        Assert.Equal([2, 10, 12, 12, 12, 12, 12, 12], p.Select(x => x.Meses));
        Assert.Equal([10_000.00m, 10_625.45m, 10_625.45m, 10_625.29m, 10_747.90m, 10_869.22m, 10_989.31m, 11_684.58m], p.Select(x => x.PrecoIgual));
        Assert.Equal([9_135.00m, 8_597.28m, 8_597.28m, 8_597.41m, 8_499.33m, 8_404.46m, 8_312.63m, 7_818.00m], p.Select(x => x.SobraTravada));
        Assert.Equal((72_755.50m, 60_347.88m), (k.ACobrar, k.AMenos));
        var total = k.MemoriaDoTotal();
        Assert.Equal((72_755.50m, 60_347.88m), (total.Single(l => l.Id == "aCobrar").Valor, total.Single(l => l.Id == "aMenos").Valor));
    }

    [Fact]
    public void Contrato_que_comeca_e_acaba_no_meio_de_um_periodo()
    {
        int[] Meses(DateOnly de, DateOnly ate) => [.. Conta(Servico(de, ate)).Periodos.Select(p => p.Meses)];
        Assert.Equal([0, 0, 1, 12, 6, 0, 0, 0, 0], Meses(new(2027, 12, 15), new(2029, 6, 10)));
        Assert.Equal([0, 0, 1, 0, 0, 0, 0, 0, 0], Meses(new(2027, 3, 1), new(2027, 3, 31)));
        // Depois de 2033 vale a regra de 2033. Antes de 2026, nada mudou.
        Assert.Equal([12, 2, 10, 12, 12, 12, 12, 12, 24], Meses(new(2024, 5, 1), new(2034, 12, 31)));
    }

    [Fact]
    public void Contrato_de_compra_e_a_conta_do_fornecedor()
    {
        var g = Servico(Jan2027, Dez2033) with { Area = Area.ContratosDeCompra };
        g = g with { Operacao = g.Operacao with { Vendedor = RegimeVendedor.LucroPresumido } };
        var noReal = Conta(g, Loja.Presumido with { Regime = RegimeVendedor.LucroReal });
        Assert.Equal((72_755.50m, 60_347.88m), (noReal.ACobrar, noReal.AMenos));
        Assert.Equal(72_755.50m, Conta(g, Loja.NoSimples with { PorForaDoDas = true }).ACobrar);
    }

    [Fact]
    public void O_que_a_pagina_de_contratos_diz()
    {
        PaginaDaEmpresa Pagina(Grupo g) => PaginasDaEmpresa.Contrato(Contas(Loja.Presumido with { Grupos = [g] }), g.Id, "2027-03");
        var p = Pagina(Servico(Jan2027, Dez2033));
        Assert.Equal("Com o preço travado, sobram R$ 60.347,88 a menos até 12/2033.", p.Resposta);
        Assert.Equal("Para sobrar o mesmo, seria preciso cobrar R$ 72.755,50 a mais no período. O seu cliente ganha crédito de CBS e IBS. É o argumento para reajustar.", p.Complemento);
        Assert.Equal([10_625.45m, 8_597.28m], p.Numeros.Select(n => n.Valor));
        Assert.Equal(10, p.Tabela.Linhas.Count);
        Assert.Equal("Com os impostos somados ao preço, o cliente paga R$ 72.755,50 a mais até 12/2033.", Pagina(Servico(Jan2027, Dez2033, travado: false)).Resposta);
        Assert.Equal("O preço combinado aguenta até 02/2027: nada muda.", Pagina(Servico(Jan2027, new(2027, 2, 28))).Resposta);
        var governo = Servico(Jan2027, Dez2033);
        Assert.Contains("arts. 373 a 377", Pagina(governo with { Operacao = governo.Operacao with { Comprador = TipoComprador.Governo } }).Limite);
        var compra = Pagina(governo with { Area = Area.ContratosDeCompra });
        Assert.StartsWith("Com o preço travado, sobram para o fornecedor R$ 60.347,88 a menos", compra.Resposta);
    }

    [Fact]
    public void O_que_a_pagina_do_estoque_diz()
    {
        PaginaDaEmpresa Pagina(DadosDaEmpresa e) => PaginasDaEmpresa.Estoque(Contas(e), "2027-03");
        var p = Pagina(Loja.Presumido);
        Assert.Equal("O estoque de 28/02/2027 dá R$ 11.100,00 de crédito, em 12 parcelas de R$ 925,00.", p.Resposta);
        Assert.StartsWith("Conta sobre o estoque inteiro. Item comprado com alíquota zero ou isento não entra.", p.Limite);
        var comMaquina = Pagina(Loja.Presumido with { Grupos = [Maquina()] });
        Assert.Equal("São 9 parcelas em 2027 (R$ 8.325,00) e 3 em 2028 (R$ 2.775,00). É preciso pedir até o fim de agosto de 2027. Ele só abate a CBS, e o que passar da CBS do mês não volta em dinheiro. Máquina custa R$ 9.246,52 em março de 2027, depois do crédito: R$ 753,48 a menos que hoje.", comMaquina.Complemento);
        Assert.Equal([925m, 781.36m, 9_246.52m], comMaquina.Numeros.Where(n => n.Titulo != "CBS a recolher, sem ele").Select(n => n.Valor));
        Assert.Equal("No Lucro Real, só a lista de itens mostra se o estoque dá crédito.", Pagina(Loja.Presumido with { Regime = RegimeVendedor.LucroReal }).Resposta);
        Assert.Equal("No Simples, o estoque não dá esse crédito.", Pagina(Loja.NoSimples with { Estoque = 1_000 }).Resposta);
    }

    /// <summary>Nenhum número das páginas aponta para uma linha que não existe.</summary>
    [Fact]
    public void Todo_numero_destas_paginas_abre_a_conta_dele()
    {
        var e = Loja.Presumido with { Grupos = [Maquina(), Servico(Jan2027, Dez2033)] };
        foreach (var empresa in new[] { e, e with { Regime = RegimeVendedor.LucroReal }, Loja.NoSimples with { Grupos = e.Grupos, Estoque = 5 } })
        {
            var c = Contas(empresa);
            foreach (var periodo in c.Resultado.Periodos.Select(p => p.Periodo))
            {
                var estoque = PaginasDaEmpresa.Estoque(c, periodo).Tabela.Linhas.SelectMany(l => l.Celulas).Where(x => x.Linha.Length > 0);
                Assert.All(estoque, x => Assert.Equal(x.Texto, Relatorio.FormatoBr.Numero(c.Memoria(x.Periodo, x.Grupo).First(l => l.Id == x.Linha).Valor)));
                var contrato = PaginasDaEmpresa.Contrato(c, "contrato", periodo).Tabela.Linhas.SelectMany(l => l.Celulas).Where(x => x.Linha.Length > 0);
                Assert.All(contrato, x => Assert.Equal(x.Texto, Relatorio.FormatoBr.Numero(c.MemoriaDoContrato(x.Periodo, x.Grupo).First(l => l.Id == x.Linha).Valor)));
            }
        }
    }

    [Fact]
    public void Ida_e_volta_com_bens_contratos_e_inventario()
    {
        var e = Loja.Presumido with { Estoque = 100, Grupos = [Maquina(), Servico(Jan2027, Dez2033, travado: false)], Inventario = [new("Panela", "73239300", 100), new("Arroz", null, 5, true)] };
        var json = ArquivoDaEmpresa.Escrever(new(e, H));
        Assert.Equal(e, ArquivoDaEmpresa.Ler(json, T)!.Empresa);
        Assert.DoesNotContain("Manutenção", ArquivoDaEmpresa.Escrever(new(e, H), semNomes: true));
        // Fim antes do começo, contrato sem datas e data em quem não é contrato.
        Assert.Null(ArquivoDaEmpresa.Ler(json.Replace("2033-12-31", "2026-12-31"), T));
        Assert.Null(ArquivoDaEmpresa.Ler(json.Replace("contratosDeVenda", "vendas"), T));
        Assert.Null(ArquivoDaEmpresa.Ler(json.Replace("\"bens\"", "\"contratosDeVenda\""), T));
    }

    [Fact]
    public void PDF_do_contrato_nao_leva_o_que_e_so_da_empresa()
    {
        // Arrange
        var contrato = Servico(new(2027, 1, 1), new(2028, 12, 31));
        var gas = Loja.Mercadoria(3_000, "gas") with { Nome = "Gás de cozinha" };
        gas = gas with { Operacao = gas.Operacao with { Classificacao = T.ClassificacoesDoProduto("27111910").First(k => !k.TemConta).Codigo, Produto = "27111910" } };
        var pergunta = Loja.Energia(1_000) with { FaltaResponder = true };
        var contas = Contas(Loja.Presumido with { Grupos = [contrato, gas, pergunta, Loja.Mercadoria(60_000)], VendasComStFora = 3_000, ComprasComStFora = 700 });
        var pagina = PaginasDaEmpresa.Contrato(contas, contrato.Id, "2027-03");

        // Act
        var avisos = PaginasDaEmpresa.AvisosDoContrato(contas, contrato);
        var folha = RelatorioDoContrato.Folha(contas.Contrato(contrato.Id)!, pagina, "2027-03", contas.Hipoteses, avisos, _ => null);

        // Assert
        var textos = folha.Notas.SelectMany(n => n.Textos).ToList();
        Assert.DoesNotContain(textos, t => t.Contains("Gás de cozinha", StringComparison.Ordinal) || t.Contains("ICMS-ST", StringComparison.Ordinal));
        Assert.DoesNotContain(textos, t => t.Contains("pergunta em aberto", StringComparison.Ordinal) || t.Contains("saldo credor", StringComparison.Ordinal));
        // Na tela e no CSV continua tudo.
        Assert.Contains(PaginasDaEmpresa.Avisos(contas), t => t.Contains("Gás de cozinha", StringComparison.Ordinal));
        Assert.Contains(PaginasDaEmpresa.Avisos(contas), t => t.Contains("pergunta em aberto", StringComparison.Ordinal));
        Assert.Contains(PaginasDaEmpresa.Avisos(contas), t => t.Contains("saldo credor", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(Area.ContratosDeVenda, true)]
    [InlineData(Area.ContratosDeCompra, false)]
    public void Sublimite_vai_no_PDF_so_do_contrato_de_venda(Area area, bool vai)
    {
        // Arrange
        var contrato = Servico(new(2027, 1, 1), new(2028, 12, 31)) with { Area = area };
        var simples = Loja.NoSimples with { Simples = Loja.NoSimples.Simples! with { Receita12Meses = 4_000_000 }, Grupos = [contrato] };

        // Act
        var avisos = PaginasDaEmpresa.AvisosDoContrato(Contas(simples), contrato);

        // Assert
        Assert.Equal(vai, avisos.Any(a => a.Contains("está incompleta", StringComparison.Ordinal)));
        Assert.DoesNotContain(avisos, a => a.Contains("Receita", StringComparison.Ordinal) || a.Contains("sublimite", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PDF_do_contrato_de_quem_e_do_Simples_nao_mostra_o_que_sobra(bool travado)
    {
        // Arrange
        var contrato = Servico(new(2027, 1, 1), new(2028, 12, 31), travado);
        var empresa = Loja.NoSimples with { Grupos = [contrato] };
        var hipoteses = H with { Cenario = "teto" };
        var contas = new ContasDaEmpresa(empresa, hipoteses, T);
        var pagina = PaginasDaEmpresa.Contrato(contas, contrato.Id, "2027-03");

        // Act
        var folha = RelatorioDoContrato.Folha(contas.Contrato(contrato.Id)!, pagina, "2027-03", hipoteses, [], h => new ContasDaEmpresa(empresa, h, T).Contrato(contrato.Id));

        // Assert
        Assert.Equal(["Para sobrar igual", "A cobrar a mais"], folha.Colunas);
        Assert.All(folha.Linhas, l => Assert.Equal(2, l.Celulas.Count));
        var tudo = string.Join('\n', folha.Notas.SelectMany(n => n.Textos).Append(folha.Resposta).Append(folha.Complemento));
        Assert.DoesNotContain("Travado, sobra", tudo);
        Assert.DoesNotContain("perda com o preço travado", tudo);
        Assert.DoesNotContain("sobram R$", tudo);
        // A tela continua com as quatro colunas.
        Assert.Equal(4, pagina.Tabela.Colunas.Count);
    }

    [Fact]
    public void PDF_do_contrato_do_Simples_sem_preco_a_mais_nao_deixa_a_sobra_mudar_a_resposta()
    {
        // Arrange
        var contrato = Servico(new(2027, 1, 1), new(2027, 12, 31), travado: false);
        var empresa = Loja.NoSimples with { Grupos = [contrato] };
        var contas = new ContasDaEmpresa(empresa, H, T);
        var k = contas.Contrato(contrato.Id)!;
        var pagina = PaginasDaEmpresa.Contrato(contas, contrato.Id, "2027-03") with
        {
            Resposta = "Com os impostos somados ao preço, o cliente paga R$ 0,00 a menos até 12/2027.",
        };
        Assert.Equal(0m, k.ACobrar);

        // Act
        var folha = RelatorioDoContrato.Folha(k, pagina, "2027-03", H, [], _ => null);

        // Assert
        Assert.Equal("O preço combinado aguenta até 12/2027: nada muda.", folha.Resposta);
    }

    [Theory]
    [InlineData(RegimeVendedor.LucroReal)]
    [InlineData(RegimeVendedor.LucroPresumido)]
    public void PDF_do_contrato_nos_outros_regimes_continua_igual_a_tela(RegimeVendedor regime)
    {
        // Arrange
        var contrato = Servico(new(2027, 1, 1), new(2028, 12, 31));
        var contas = new ContasDaEmpresa(Loja.Presumido with { Regime = regime, Grupos = [contrato] }, H, T);
        var pagina = PaginasDaEmpresa.Contrato(contas, contrato.Id, "2027-03");

        // Act
        var folha = RelatorioDoContrato.Folha(contas.Contrato(contrato.Id)!, pagina, "2027-03", H, [], _ => null);

        // Assert
        Assert.Equal(pagina.Tabela.Colunas, folha.Colunas);
        Assert.Equal(pagina.Resposta, folha.Resposta);
        Assert.All(folha.Linhas, l => Assert.Equal(4, l.Celulas.Count));
        Assert.Contains(folha.Notas.SelectMany(n => n.Textos), t => t.StartsWith("Travado, sobra", StringComparison.Ordinal));
    }

    [Fact]
    public void PDF_do_contrato_diz_o_efeito_de_tirar_CBS_e_IBS_da_base_do_ISS()
    {
        // Arrange
        var contrato = Servico(new(2027, 1, 1), new(2028, 12, 31));
        var empresa = Loja.Presumido with { Grupos = [contrato] };
        var hipoteses = H with { NovosNaBaseDoIcmsEIss = false };
        var contas = new ContasDaEmpresa(empresa, hipoteses, T);
        var pagina = PaginasDaEmpresa.Contrato(contas, contrato.Id, "2027-03");

        // Act
        var folha = RelatorioDoContrato.Folha(contas.Contrato(contrato.Id)!, pagina, "2027-03", hipoteses, [], h => new ContasDaEmpresa(empresa, h, T).Contrato(contrato.Id));

        // Assert
        var usadas = Assert.Single(folha.Notas, n => n.Titulo == "Hipóteses usadas").Textos;
        var fora = Assert.Single(usadas, t => t.StartsWith("Fora do padrão", StringComparison.Ordinal));
        Assert.Contains("CBS e IBS fora da base do ICMS e do ISS. Efeito no contrato inteiro", fora);
        Assert.Contains("R$ ", fora);
        Assert.DoesNotContain(usadas, t => t.StartsWith("CBS e IBS na base", StringComparison.Ordinal));
    }
}
