using Simulador.Empresa.Notas;
using Simulador.Motor;
using static Simulador.Testes.Notas.XmlDeTeste;

namespace Simulador.Testes.Notas;

public class ContaDaNotaTestes
{
    private const string SemPisCofins = "<PISNT><CST>06</CST></PISNT>", SemCofins = "<COFINSNT><CST>06</CST></COFINSNT>";
    private const string Ipi = "<IPI><IPITrib><CST>50</CST><vBC>600.00</vBC><pIPI>5.00</pIPI><vIPI>30.00</vIPI></IPITrib></IPI>";

    /// <summary>Arroz da cesta, em São Paulo: ICMS de 7% e PIS e Cofins zero.</summary>
    private static string Arroz(int numero = 2) => Item(numero, "Arroz", "10063021", valor: 400, pis: SemPisCofins, cofins: SemCofins,
        icms: "<ICMS00><orig>0</orig><CST>00</CST><pICMS>7.00</pICMS></ICMS00>");

    private static NotaFiscal Ler(string xml) => LeitorDaNfe.Ler(Arquivo(xml));

    private static ContaCalculada Calcular(NotaFiscal n, RespostasDaNota? r = null) =>
        ContaDaNota.Calcular(n, r ?? RespostasDaNota.Sugeridas(n), new Hipoteses(), Casos.Tabelas);

    private static ContaCalculada Calcular(string xml) => Calcular(Ler(xml));

    private static decimal Preco(ContaCalculada c, string periodo) => c.Total(c.Periodos.ToList().IndexOf(periodo)).Preco;

    [Fact]
    public void Venda_sem_a_UF_do_cliente_fica_fora()
    {
        var c = Calcular(Ler(Nota(Item())) with { UfDoDestino = "" });

        Assert.Contains("sem a UF do cliente", Assert.Single(c.Fora).Motivo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Planilha_sem_NCM_fica_fora_e_nao_fala_de_protocolo()
    {
        // Arrange
        var n = Ler(Nota(Item(ncm: "") + Arroz(), total: 1000, situacao: null)) with { DePlanilha = true };

        // Act
        var c = Calcular(n);

        // Assert
        Assert.Contains("NCM", Assert.Single(c.Fora).Motivo);
        Assert.DoesNotContain(c.Avisos, a => a.Contains("protocolo", StringComparison.Ordinal) || a.Contains("cancelada", StringComparison.Ordinal));
    }

    /// <summary>O exemplo da proposta: a panela sobe, o arroz cai, e quem vê um produto só não vê a nota.</summary>
    [Fact]
    public void Nota_com_panela_e_arroz_hoje_e_ate_2033()
    {
        // Arrange
        var xml = Nota(Item() + Arroz(), total: 1000);

        // Act
        var c = Calcular(xml);

        // Assert
        Assert.Equal(("hoje", "2033"), (c.Periodos[0], c.Periodos[^1]));
        Assert.Equal((2, 0, 0), (c.Itens.Count, c.Fora.Count, c.Falta.Count));
        Assert.Equal(1000m, Preco(c, "hoje"));
        Assert.Equal(1038.80m, Preco(c, "2027-03"));
        Assert.Equal(978.35m, Preco(c, "2033"));
        Assert.Equal((1000m, 0m, 0m), (c.NaConta, c.ForaDaConta, c.Diferenca));
        Assert.Equal(c.Itens.Sum(i => i.Periodos[0].Imposto), c.Total(0).Imposto);
    }

    [Fact]
    public void Frete_desconto_e_IPI_ficam_no_item_certo()
    {
        // Arrange
        var xml = Nota(Item(1, frete: 20, seguro: 5, outras: 3, desconto: 8, ipi: Ipi) + Arroz(), total: 1050);

        // Act
        var c = Calcular(xml);

        // Assert
        Assert.Equal((650m, 400m), (c.Itens[0].Periodos[0].Preco, c.Itens[1].Periodos[0].Preco));
        Assert.Equal((1050m, 0m), (c.NaConta, c.Diferenca));
    }

    [Theory]
    [InlineData("<ICMS10><CST>10</CST><pICMS>18.00</pICMS><vICMSST>25.00</vICMSST></ICMS10>", "5401", "substituição tributária", 625)]
    [InlineData("<ICMS60><CST>60</CST></ICMS60>", "5405", "substituição tributária", 600)]
    [InlineData("<ICMSSN500><CSOSN>500</CSOSN></ICMSSN500>", "5102", "substituição tributária", 600)]
    [InlineData("<ICMS61><CST>61</CST></ICMS61>", "5656", "combustível", 600)]
    public void Item_com_ST_ou_combustivel_fica_fora_com_valor_e_motivo(string icms, string cfop, string motivo, decimal valor)
    {
        // Arrange
        var xml = Nota(Item(1, "Fora", cfop: cfop, icms: icms) + Arroz(), total: valor + 400);

        // Act
        var c = Calcular(xml);

        // Assert
        var fora = Assert.Single(c.Fora);
        Assert.Equal(("Fora", valor), (fora.Item.Nome, fora.Item.NaNota));
        Assert.Contains(motivo, fora.Motivo, StringComparison.OrdinalIgnoreCase);
        Assert.Equal((400m, valor, 0m), (c.NaConta, c.ForaDaConta, c.Diferenca));
        Assert.Equal(400m, Preco(c, "hoje"));
    }

    [Theory]
    [InlineData("5910", 1, 1, "não é de venda")]
    [InlineData("5152", 1, 1, "Transferência")]
    [InlineData("7102", 1, 1, "Exportação")]
    [InlineData("1202", 0, 1, "Devolução")]
    [InlineData("5202", 1, 4, "Devolução")]
    [InlineData("5102", 1, 4, "Devolução")]
    [InlineData("5102", 0, 1, "entrada")]
    [InlineData("5102", 1, 3, "ajuste")]
    public void O_que_nao_e_venda_fica_fora_e_diz_por_que(string cfop, int tipo, int finalidade, string motivo)
    {
        var c = Calcular(Nota(Item(cfop: cfop), tipo: tipo, finalidade: finalidade));

        Assert.Empty(c.Itens);
        Assert.Contains(motivo, Assert.Single(c.Fora).Motivo);
    }

    [Fact]
    public void Item_que_nao_compoe_o_total_fica_fora_e_nao_entra_na_soma()
    {
        var c = Calcular(Nota(Item(noTotal: 0) + Arroz(), total: 400));

        Assert.Contains("não entra no total", Assert.Single(c.Fora).Motivo);
        Assert.Equal((400m, 0m, 0m), (c.NaConta, c.ForaDaConta, c.Diferenca));
    }

    [Fact]
    public void Diferenca_para_o_total_da_nota_aparece()
    {
        var c = Calcular(Nota(Item(), total: 570));

        Assert.Equal(-30m, c.Diferenca);
    }

    [Theory]
    [InlineData("0.65", "3.00", RegimeVendedor.LucroPresumido)]
    [InlineData("1.65", "7.60", RegimeVendedor.LucroReal)]
    [InlineData("0.00", "0.00", null)]
    public void O_regime_de_quem_emitiu_vem_sugerido_pelo_PIS_e_Cofins(string pis, string cofins, RegimeVendedor? esperado)
    {
        var n = Ler(Nota(Item(pis: $"<PISAliq><CST>01</CST><pPIS>{pis}</pPIS></PISAliq>", cofins: $"<COFINSAliq><CST>01</CST><pCOFINS>{cofins}</pCOFINS></COFINSAliq>")));

        Assert.Equal(esperado, RespostasDaNota.Sugeridas(n).Regime);
    }

    [Fact]
    public void Sem_o_regime_de_quem_emitiu_nao_ha_conta()
    {
        var n = Ler(Nota(Item(pis: SemPisCofins, cofins: SemCofins)));

        var c = Calcular(n);

        Assert.Empty(c.Itens);
        Assert.Contains("regime", Assert.Single(c.Falta));
    }

    [Theory]
    [InlineData(1, 9, TipoComprador.ConsumidorFinal, false)]
    [InlineData(1, 1, TipoComprador.LucroReal, false)]
    [InlineData(0, 1, TipoComprador.LucroReal, true)]
    public void Quem_compra_vem_sugerido_pela_nota(int consumidorFinal, int indicador, TipoComprador comprador, bool revende)
    {
        var r = RespostasDaNota.Sugeridas(Ler(Nota(Item(), consumidorFinal: consumidorFinal, indicadorDoDestinatario: indicador)));

        Assert.Equal((comprador, revende), (r.Comprador, r.CompradorRevende));
    }

    [Fact]
    public void Empresa_que_compra_ve_o_credito_e_o_consumidor_nao()
    {
        var n = Ler(Nota(Item()));
        var sugeridas = RespostasDaNota.Sugeridas(n);

        var consumidor = Calcular(n, sugeridas);
        var empresa = Calcular(n, sugeridas with { Comprador = TipoComprador.LucroReal, CompradorRevende = true });

        Assert.Equal(0m, consumidor.Total(0).Credito);
        // ICMS 108 e 9,25% sobre 600 - 108.
        Assert.Equal(153.51m, empresa.Total(0).Credito);
    }

    [Fact]
    public void Quem_e_do_Simples_precisa_dizer_a_receita()
    {
        // Arrange
        var n = Ler(Nota(Item(icms: "<ICMSSN102><CSOSN>102</CSOSN></ICMSSN102>", pis: "<PISOutr><CST>49</CST></PISOutr>", cofins: "<COFINSOutr><CST>49</CST></COFINSOutr>"), crt: 1));
        var sugeridas = RespostasDaNota.Sugeridas(n);

        // Act
        var sem = Calcular(n, sugeridas);
        var com = Calcular(n, sugeridas with { Receita12Meses = 600_000 });

        // Assert
        Assert.Equal((AnexoSimples.I, (decimal?)null), (sugeridas.Anexo, sugeridas.Receita12Meses));
        Assert.Contains("12 meses", Assert.Single(sem.Falta));
        Assert.Empty(sem.Itens);
        Assert.Empty(com.Falta);
        Assert.Equal(600m, com.Total(0).Preco);
        Assert.True(com.Total(0).Imposto > 0);
    }

    [Fact]
    public void Receita_acima_do_limite_do_Simples_e_dita()
    {
        var n = Ler(Nota(Item(icms: "<ICMSSN102><CSOSN>102</CSOSN></ICMSSN102>"), crt: 1));

        var c = Calcular(n, RespostasDaNota.Sugeridas(n) with { Receita12Meses = 5_000_000 });

        Assert.Empty(c.Itens);
        Assert.Contains("4.800.000", Assert.Single(c.Falta));
    }

    [Fact]
    public void MEI_fica_fora()
    {
        var c = Calcular(Nota(Item(icms: "<ICMSSN102><CSOSN>102</CSOSN></ICMSSN102>"), crt: 4));

        Assert.Contains("MEI", Assert.Single(c.Fora).Motivo);
    }

    [Fact]
    public void Venda_interestadual_ao_consumidor_tem_o_DIFAL_da_nota()
    {
        // Arrange
        var item = Item(cfop: "6108", valor: 100, icms: "<ICMS00><CST>00</CST><pICMS>12.00</pICMS></ICMS00>",
            pis: SemPisCofins, cofins: SemCofins, ncm: "10063021",
            outros: "<ICMSUFDest><pFCPUFDest>2.00</pFCPUFDest><pICMSUFDest>20.00</pICMSUFDest></ICMSUFDest>");
        var n = Ler(Nota(item, total: 100, destino: "RJ"));

        // Act
        var c = Calcular(n, RespostasDaNota.Sugeridas(n) with { Regime = RegimeVendedor.LucroPresumido });

        // Assert: 12 da origem, 8 de DIFAL e 2 de fundo.
        Assert.Equal((100m, 22m), (c.Total(0).Preco, c.Total(0).Imposto));
    }

    [Fact]
    public void Teste_sem_protocolo_e_cancelamento_sao_avisados()
    {
        var teste = Calcular(Nota(Item(), ambiente: 2, situacao: null));
        var valendo = Calcular(Nota(Item()));

        Assert.Contains(teste.Avisos, a => a.Contains("teste", StringComparison.Ordinal));
        Assert.Contains(teste.Avisos, a => a.Contains("protocolo", StringComparison.Ordinal));
        Assert.Contains(valendo.Avisos, a => a.Contains("cancelad", StringComparison.Ordinal));
        Assert.DoesNotContain(valendo.Avisos, a => a.Contains("EFD", StringComparison.Ordinal));
    }

    [Fact]
    public void Nota_com_o_maximo_de_itens_tem_conta()
    {
        var xml = Nota(string.Concat(Enumerable.Range(1, 990).Select(i => Item(i, valor: 1))), total: 990);

        var c = Calcular(xml);

        Assert.Equal((990, 990m), (c.Itens.Count, c.Total(0).Preco));
    }
}
