using System.Globalization;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Testes;

/// <summary>As 12 parcelas do crédito do estoque de abertura, no Lucro Presumido.</summary>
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
        var credito = EstoqueDeAbertura.Calcular(D(estoque), RegimeVendedor.LucroPresumido);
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
    public void Pedido_em_janeiro_com_a_cobranca_em_marco_nao_abate_fevereiro()
    {
        // Arrange
        var contas = Contas(Loja.Presumido with { ApropriacaoDoEstoque = Mes(1) });

        // Act
        var (semCbs, comCbs) = (contas.Mes("2027-01"), contas.Mes("2027-03"));

        // Assert
        Assert.Equal((925m, 0m, 925m), (semCbs.Valor("estoque.parcela"), semCbs.Valor("estoque.abatido"), semCbs.Valor("estoque.naoAbatido")));
        Assert.Equal((925m, 925m, 0m), (comCbs.Valor("estoque.parcela"), comCbs.Valor("estoque.abatido"), comCbs.Valor("estoque.naoAbatido")));
        Assert.Contains("ainda não há CBS", PaginasDaEmpresa.Estoque(contas, "2027-01").Limite);
        Assert.Equal("11 das 12 parcelas caem em 2027", Texto(PaginasDaEmpresa.VisaoGeral(contas, "2027-03"), "Estoque"));
        Assert.Equal("1 das 12 parcelas cai em 2028", Texto(PaginasDaEmpresa.VisaoGeral(contas, "2028"), "Estoque"));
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
    [InlineData(2027, 7, 1)]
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
        Assert.StartsWith("O crédito precisa ser pedido entre janeiro e junho de 2027", erro.Message);
        Assert.Null(lida);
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
}
