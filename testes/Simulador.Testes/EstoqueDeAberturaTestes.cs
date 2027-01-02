using System.Globalization;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Testes;

/// <summary>As 12 parcelas do crédito do estoque de abertura e o que entra nelas.</summary>
public class EstoqueDeAberturaTestes
{
    private static readonly TabelasEmbutidas T = Casos.Tabelas;
    private static readonly Hipoteses EmMarco = new();
    private static readonly Hipoteses EmJaneiro = new() { InicioDaCobranca = Hipoteses.Janeiro };

    private static DateOnly Mes(int mes, int ano = 2027) => new(ano, mes, 1);

    private static decimal D(string texto) => decimal.Parse(texto, CultureInfo.InvariantCulture);

    private static ContasDaEmpresa Contas(DadosDaEmpresa e, Hipoteses? h = null) => new(e, h ?? EmMarco, T);

    private static string Texto(PaginaDaEmpresa p, string linha) => p.Tabela.Linhas.Single(l => l.Titulo == linha).Texto;

    [Theory]
    [InlineData("120000.00", "10000.00", "165.00", "760.00", "925.00", "11100.00", "8325.00", "2775.00")]
    [InlineData("87654.32", "7304.53", "120.52", "555.14", "675.66", "8107.92", "6080.94", "2026.98")]
    [InlineData("10000.00", "833.33", "13.75", "63.33", "77.08", "924.96", "693.72", "231.24")]
    public void Conta_da_nota_tecnica_com_o_pedido_em_marco(string estoque, string parte, string pis, string cofins, string parcela, string total, string em2027, string em2028)
    {
        // Arrange
        var pedido = Mes(3);

        // Act
        var mensal = EstoqueDeAbertura.Mensal(D(estoque));
        var credito = EstoqueDeAbertura.Total(D(estoque));
        var anos = EstoqueDeAbertura.PorAno(pedido).Select(a => a.Parcelas * mensal.Parcela);

        // Assert
        Assert.Equal((D(parte), D(pis), D(cofins), D(parcela)), (mensal.Base, mensal.Pis, mensal.Cofins, mensal.Parcela));
        Assert.Equal(D(total), credito);
        Assert.Equal([D(em2027), D(em2028)], anos);
    }

    [Theory]
    [InlineData(1, 11, 1)]
    [InlineData(3, 9, 3)]
    [InlineData(6, 6, 6)]
    public void Doze_parcelas_a_partir_do_mes_seguinte_sem_pular(int mes, int em2027, int em2028)
    {
        // Arrange
        var pedido = Mes(mes);

        // Act
        var meses = EstoqueDeAbertura.Meses(pedido);

        // Assert
        Assert.Equal(Enumerable.Range(1, 12).Select(pedido.AddMonths), meses);
        Assert.Equal([(2027, em2027), (2028, em2028)], EstoqueDeAbertura.PorAno(pedido));
    }

    [Fact]
    public void Pedido_em_junho_divide_o_credito_ao_meio_entre_os_anos()
    {
        // Arrange
        var e = Loja.Presumido with { ApropriacaoDoEstoque = Mes(6) };

        // Act
        var p = PaginasDaEmpresa.Estoque(Contas(e), "2028");

        // Assert
        Assert.StartsWith("São 6 parcelas em 2027 (R$ 5.550,00) e 6 em 2028 (R$ 5.550,00).", p.Complemento);
        Assert.Equal("6 das 12 parcelas caem em 2028", Texto(PaginasDaEmpresa.VisaoGeral(Contas(e), "2028"), "Estoque"));
    }

    /// <summary>LC 214, art. 382: a parcela vem antes dos créditos das compras, e o limite é o débito.</summary>
    [Fact]
    public void Parcela_abate_o_debito_antes_dos_creditos_das_compras()
    {
        // Arrange
        var cbs = new ImpostoDoMes(2_000.00m, 1_800.00m, Situacao.Oficial);

        // Act
        var uso = EstoqueDeAbertura.Usar(925.00m, cbs);

        // Assert
        Assert.Equal((925.00m, 0m, 1_075.00m), (uso.Abatido, uso.NaoAbatido, uso.Cbs.Debito));
        Assert.Equal((0m, 725.00m), (uso.Cbs.ARecolher, uso.Cbs.SaldoCredor));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Sem_debito_de_CBS_nada_e_abatido_e_o_nao_abatido_nao_passa_da_parcela(int debito)
    {
        // Arrange
        var cbs = new ImpostoDoMes(debito, 500m, Situacao.Oficial);

        // Act
        var uso = EstoqueDeAbertura.Usar(925.00m, cbs);

        // Assert
        Assert.Equal((0m, 925m, (decimal)debito), (uso.Abatido, uso.NaoAbatido, uso.Cbs.Debito));
    }

    [Fact]
    public void Parcela_maior_que_o_debito_nao_e_abatida_por_inteiro()
    {
        // Arrange
        var e = Loja.Presumido with { Grupos = [Loja.Venda(1_000)] };
        var contas = Contas(e);

        // Act
        var m = contas.Mes("2027-03");
        var p = PaginasDaEmpresa.Estoque(contas, "2027-03");

        // Assert
        var debito = m.Impostos[Imposto.Cbs].Debito;
        Assert.InRange(debito, 1m, 924.99m);
        Assert.Equal((925m, debito, 925m - debito), (m.Valor("estoque.parcela"), m.Valor("estoque.abatido"), m.Valor("estoque.naoAbatido")));
        Assert.Contains(contas.Resultado.Avisos, a => a.Codigo == "estoque-nao-abatido");
        Assert.Contains(p.Tabela.Linhas, l => l.Titulo == "Não abatido neste mês");
        Assert.StartsWith($"{Relatorio.FormatoBr.Reais(925m - debito)} não abatido neste mês", p.Limite);
        Assert.Equal($"9 das 12 parcelas caem em 2027; {Relatorio.FormatoBr.Reais(925m - debito)} não abatido neste mês", Texto(PaginasDaEmpresa.VisaoGeral(contas, "2027-03"), "Estoque"));
        // Nada passa para o mês seguinte: a parcela de 2028 é a mesma.
        Assert.Equal(925m, contas.Mes("2028").Valor("estoque.parcela"));
    }

    [Fact]
    public void Pedido_em_janeiro_com_a_cobranca_em_marco_conta_como_marco()
    {
        // Arrange
        var contas = Contas(Loja.Presumido with { ApropriacaoDoEstoque = Mes(1) });

        // Act
        var (semCbs, comCbs) = (contas.Mes("2027-01"), contas.Mes("2027-03"));

        // Assert
        Assert.Equal((0m, 0m, 0m), (semCbs.Valor("estoque.parcela"), semCbs.Valor("estoque.abatido"), semCbs.Valor("estoque.naoAbatido")));
        Assert.Equal((925m, 925m, 0m), (comCbs.Valor("estoque.parcela"), comCbs.Valor("estoque.abatido"), comCbs.Valor("estoque.naoAbatido")));
        Assert.Equal("9 das 12 parcelas caem em 2027", Texto(PaginasDaEmpresa.VisaoGeral(contas, "2027-03"), "Estoque"));
        Assert.Equal("3 das 12 parcelas caem em 2028", Texto(PaginasDaEmpresa.VisaoGeral(contas, "2028"), "Estoque"));
    }

    [Fact]
    public void A_parcela_nao_muda_a_sobra_nem_o_a_recolher()
    {
        // Arrange
        var sem = Contas(Loja.Presumido with { Estoque = 0 }).Resultado;

        // Act
        var com = Contas(Loja.Presumido).Resultado;

        // Assert
        Assert.Equal(sem.Periodos.Select(m => (m.Sobra, m.ARecolher, m.SaldoCredor, m.Situacao)), com.Periodos.Select(m => (m.Sobra, m.ARecolher, m.SaldoCredor, m.Situacao)));
        Assert.DoesNotContain(com.Avisos, a => a.Codigo == "estoque-nao-abatido");
    }

    [Theory]
    [InlineData(false, 3, "2027-03", "9 das 12 parcelas caem em 2027")]
    [InlineData(true, 1, "2027", "11 das 12 parcelas caem em 2027")]
    public void Sem_escolha_o_pedido_segue_o_inicio_da_cobranca(bool janeiro, int mes, string periodo, string texto)
    {
        // Arrange
        var h = janeiro ? EmJaneiro : EmMarco;

        // Act
        var pedido = EstoqueDeAbertura.Pedido(Loja.Presumido, h);
        var visao = PaginasDaEmpresa.VisaoGeral(Contas(Loja.Presumido, h), periodo);

        // Assert
        Assert.Equal(Mes(mes), pedido);
        Assert.Equal(texto, Texto(visao, "Estoque"));
        Assert.Equal(Mes(5), EstoqueDeAbertura.Pedido(Loja.Presumido with { ApropriacaoDoEstoque = Mes(5) }, h));
    }

    [Theory]
    [InlineData(null, Situacao.Interpretacao)]
    [InlineData(3, Situacao.Informado)]
    public void Situacao_da_parcela_diz_se_o_mes_foi_escolhido(int? mes, Situacao esperada)
    {
        // Arrange
        var e = Loja.Presumido with { ApropriacaoDoEstoque = mes is { } x ? Mes(x) : null };

        // Act
        var linhas = Contas(e).Mes("2027-03").Memoria.ToDictionary(l => l.Id);

        // Assert
        Assert.Equal((Situacao.Oficial, Situacao.Oficial, Situacao.Oficial), (linhas["estoque.base"].Situacao, linhas["estoque.pis"].Situacao, linhas["estoque.cofins"].Situacao));
        Assert.Equal(esperada, linhas["estoque.parcela"].Situacao);
        Assert.True(linhas["estoque.abatido"].Situacao >= esperada);
    }

    [Theory]
    [InlineData(2026, 12, 1)]
    [InlineData(2027, 9, 1)]
    [InlineData(2027, 3, 15)]
    [InlineData(2028, 1, 1)]
    public void Pedido_fora_do_prazo_e_recusado(int ano, int mes, int dia)
    {
        // Arrange
        var fora = new DateOnly(ano, mes, dia);
        var arquivo = ArquivoDaEmpresa.Escrever(new(Loja.Presumido with { ApropriacaoDoEstoque = fora }, EmMarco));

        // Act
        var erro = Assert.Throws<ArgumentException>(() => EstoqueDeAbertura.Meses(fora));
        var lida = ArquivoDaEmpresa.Ler(arquivo, T);

        // Assert
        Assert.StartsWith("O crédito precisa ser pedido entre janeiro e agosto de 2027", erro.Message);
        Assert.Null(lida);
    }

    // Perguntas e Respostas da Receita de 30/12/2026: com a CBS em março, o pedido vai até 31/08/2027.
    [Theory]
    [InlineData(1, false, 3)]
    [InlineData(2, false, 3)]
    [InlineData(8, false, 8)]
    [InlineData(6, true, 6)]
    [InlineData(8, true, 6)]
    public void O_pedido_fica_dentro_do_prazo_do_inicio_da_cobranca(int escolhido, bool janeiro, int vale)
    {
        // Arrange
        var e = Loja.Presumido with { ApropriacaoDoEstoque = Mes(escolhido) };
        var h = janeiro ? EmJaneiro : EmMarco;

        // Act
        var pedido = EstoqueDeAbertura.Pedido(e, h);
        var lida = ArquivoDaEmpresa.Ler(ArquivoDaEmpresa.Escrever(new(e, h)), T);

        // Assert
        Assert.Equal(Mes(vale), pedido);
        Assert.NotNull(lida);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(4, false)]
    public void Mes_fora_do_prazo_e_avisado(int mes, bool avisa)
    {
        // Act
        var avisos = Contas(Loja.Presumido with { ApropriacaoDoEstoque = Mes(mes) }).Resultado.Avisos;

        // Assert
        Assert.Equal(avisa, avisos.Any(a => a.Codigo == "estoque-mes"));
    }

    [Fact]
    public void Arquivo_sem_o_mes_abre_com_o_padrao()
    {
        // Arrange
        var antigo = ArquivoDaEmpresa.Escrever(new(Loja.Presumido, EmMarco));

        // Act
        var lida = ArquivoDaEmpresa.Ler(antigo, T)!.Empresa;

        // Assert
        Assert.DoesNotContain("apropriacaoDoEstoque", antigo);
        Assert.Null(lida.ApropriacaoDoEstoque);
        Assert.Equal(Mes(3), EstoqueDeAbertura.Pedido(lida, EmMarco));
    }

    [Fact]
    public void Mes_escolhido_vai_ao_arquivo_e_volta()
    {
        // Arrange
        var e = Loja.Presumido with { ApropriacaoDoEstoque = Mes(4) };

        // Act
        var arquivo = ArquivoDaEmpresa.Escrever(new(e, EmMarco), semNomes: false);
        var lida = ArquivoDaEmpresa.Ler(arquivo, T)!.Empresa;

        // Assert
        Assert.Contains("\"apropriacaoDoEstoque\": \"2027-04-01\"", arquivo);
        Assert.Equal(e, lida);
        Assert.NotEqual(Loja.Presumido, lida);
    }

    private static DadosDaEmpresa ComItem(RegimeVendedor regime, string? ncm, bool fora = false) =>
        Loja.Presumido with { Regime = regime, Inventario = [new("Item", ncm, 10_000, fora)] };

    // LC 214, art. 381: o que decide é como o item foi comprado.
    [Theory]
    [InlineData("48181000", "0", "0")]            // papel higiênico: zero com o corte da LC 224, § 7º
    [InlineData("10063021", "0", "0")]            // arroz: zero
    [InlineData("33030010", "924.96", "924.96")]  // perfume para revenda
    [InlineData("87032100", "924.96", "924.96")]  // carro
    [InlineData("87112010", "924.96", "924.96")]  // moto
    [InlineData("24022000", "924.96", "924.96")]  // cigarro
    [InlineData("24021000", "924.96", "0")]       // charuto divide o código com a cigarrilha e não está na lista
    [InlineData("22030000", "0", "0")]            // cerveja
    [InlineData("84248229", "924.96", "924.96")]  // irrigador, Lei 10.485
    [InlineData("22011000", "924.96", "0")]       // água: pode ser bebida fria, e vale a marca da pessoa
    [InlineData("94036000", "924.96", "0")]       // móvel: mercadoria comum
    [InlineData("8703.21.00", "924.96", "924.96")]
    [InlineData("1001", "924.96", "0")]           // código interno da loja, que não é NCM
    [InlineData(null, "924.96", "0")]
    public void Credito_de_10_mil_de_estoque_pelo_NCM(string? ncm, string presumido, string real)
    {
        // Arrange
        DadosDaEmpresa[] empresas = [ComItem(RegimeVendedor.LucroPresumido, ncm), ComItem(RegimeVendedor.LucroReal, ncm), ComItem(RegimeVendedor.SimplesNacional, ncm)];

        // Act
        var totais = empresas.Select(e => EstoqueDeAbertura.Total(EstoqueDeAbertura.ComDireito(e, T))).ToList();

        // Assert
        Assert.Equal([D(presumido), D(real), 0], totais);
    }

    [Fact]
    public void Lucro_Real_tem_a_parcela_dos_monofasicos_e_so_deles()
    {
        // Arrange
        var e = Loja.Presumido with { Regime = RegimeVendedor.LucroReal, Inventario = [new("Perfume", "33030010", 10_000), new("Móvel", "94036000", 50_000), new("Carro", "87032100", 10_000, ForaDoCredito: true)] };

        // Act
        var pagina = PaginasDaEmpresa.Estoque(Contas(e), "2027-03");
        var parcela = Contas(e).Mes("2027-03").Valor("estoque.parcela");

        // Assert
        Assert.Equal(77.08m, parcela);
        Assert.StartsWith("O estoque de 28/02/2027 dá R$ 924,96 de crédito", pagina.Resposta.Replace('\u00a0', ' '));
        Assert.Contains("No Lucro Real, contam só os itens", pagina.Complemento);
    }

    [Fact]
    public void Lucro_Real_sem_a_lista_de_itens_pede_o_NCM()
    {
        // Arrange
        var e = Loja.Presumido with { Regime = RegimeVendedor.LucroReal };

        // Act
        var pagina = PaginasDaEmpresa.Estoque(Contas(e), "2027-03");

        // Assert
        Assert.Equal("No Lucro Real, só a lista de itens mostra se o estoque dá crédito.", pagina.Resposta);
        Assert.Contains("Traga a lista com o NCM de cada item.", pagina.Complemento);
    }

    [Theory]
    [InlineData(RegimeVendedor.LucroPresumido)]
    [InlineData(RegimeVendedor.LucroReal)]
    public void Bebida_fria_fica_fora_mesmo_marcada_e_a_pagina_diz_por_que(RegimeVendedor regime)
    {
        // Arrange
        var e = ComItem(regime, "22030000", fora: false);

        // Act
        var pagina = PaginasDaEmpresa.Estoque(Contas(e), "2027-03");

        // Assert
        Assert.Equal(0, EstoqueDeAbertura.ComDireito(e, T));
        Assert.Contains("Lei 15.588/2026, art. 39", pagina.Limite);
    }

    [Theory]
    [InlineData(PapelDoVendedor.Fabrica, "0")]
    [InlineData(PapelDoVendedor.Importa, "0")]
    [InlineData(PapelDoVendedor.Revende, "924.96")]
    public void No_Lucro_Real_quem_fabrica_ou_importa_nao_tem_o_credito_do_monofasico(PapelDoVendedor papel, string total)
    {
        // Arrange
        var e = ComItem(RegimeVendedor.LucroReal, "33030010") with { PapeisNosMonofasicos = [new("perfumaria", papel)] };

        // Act
        var credito = EstoqueDeAbertura.Total(EstoqueDeAbertura.ComDireito(e, T));

        // Assert
        Assert.Equal(D(total), credito);
    }

    [Fact]
    public void O_que_pode_ser_bebida_fria_e_esta_desmarcado_e_dito_na_pagina()
    {
        // Arrange
        var e = ComItem(RegimeVendedor.LucroPresumido, "22011000", fora: true);

        // Act
        var pagina = PaginasDaEmpresa.Estoque(Contas(e), "2027-03");

        // Assert
        Assert.Contains("Lei 15.588/2026, art. 39", pagina.Limite);
        Assert.Contains("marque se não for", pagina.Limite);
    }
}
