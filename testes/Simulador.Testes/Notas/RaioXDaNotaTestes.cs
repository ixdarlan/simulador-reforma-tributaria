using Simulador.Empresa.Notas;
using Simulador.Parametros;
using static Simulador.Testes.Notas.XmlDeTeste;

namespace Simulador.Testes.Notas;

public class RaioXDaNotaTestes
{
    private const string Panela = "73239300", Arroz = "10063021", Sabonete = "34011190", Gasolina = "27101259";

    private static readonly TabelasEmbutidas Tabelas = TabelasEmbutidas.Carregar();

    private static RaioXDaNota Conferir(string itens, int crt = 3, string data = "2026-12-26", string ide = "") =>
        RaioXDaNota.Conferir(LeitorDaNfe.Ler(Arquivo(Nota(itens, crt: crt, data: data, ide: ide))), Tabelas);

    private static string Com(string ncm, string reforma, int numero = 1) => Item(numero, ncm: ncm, outros: reforma);

    [Fact]
    public void Nota_que_confere_nao_tem_achado()
    {
        // Arrange
        var itens = Com(Panela, IbsCbs()) + Com(Arroz, IbsCbs("200003", reducao: 100), 2);

        // Act
        var raioX = Conferir(itens);

        // Assert
        Assert.Empty(raioX.Achados);
        Assert.Equal((2, 2), (raioX.Itens, raioX.ComCampos));
    }

    // De 01/01 a 28/02/2027 a nota destaca 10,4% de CBS e 0,1% de IBS, sem recolher (comunicado RFB/CGIBS).
    [Theory]
    [InlineData("2027-01-01", 10.4)]
    [InlineData("2027-02-28", 10.4)]
    [InlineData("2026-12-31", 0.9)]
    public void A_CBS_de_teste_e_a_do_dia_da_emissao(string data, double cbs)
    {
        // Arrange
        var certa = Com(Panela, IbsCbs(cbs: (decimal)cbs));
        var errada = Com(Panela, IbsCbs(cbs: cbs == 0.9 ? 10.4m : 0.9m));

        // Act
        var (semAchado, comAchado) = (Conferir(certa, data: data), Conferir(errada, data: data));

        // Assert
        Assert.Empty(semAchado.Achados);
        Assert.Equal("Alíquota da CBS", Assert.Single(comAchado.Achados).Assunto);
    }

    [Fact]
    public void Codigo_de_outro_produto_difere_do_sugerido()
    {
        // Arrange
        var itens = Com(Panela, IbsCbs("200003", reducao: 100));

        // Act
        var achado = Assert.Single(Conferir(itens).Achados);

        // Assert
        Assert.Equal((Gravidade.Difere, "Código de classificação", "200003", "000001"), (achado.Gravidade, achado.Assunto, achado.Escrito, achado.Esperado));
        Assert.Contains("LC 214", achado.Norma);
    }

    [Fact]
    public void Produto_com_uma_regra_so_e_codigo_geral_difere_e_diz_o_valor()
    {
        // Arrange
        var itens = Com(Sabonete, IbsCbs());

        // Act
        var achado = Assert.Single(Conferir(itens).Achados);

        // Assert
        Assert.Equal((Gravidade.Difere, "000001", "200035"), (achado.Gravidade, achado.Escrito, achado.Esperado));
        Assert.Equal("Com o 200035, a CBS e o IBS do item seriam R$ 2,40; a nota traz R$ 6,00.", achado.Detalhe);
    }

    [Fact]
    public void Produto_com_mais_de_uma_regra_vira_confira()
    {
        // Arrange
        var itens = Com(Arroz, IbsCbs());

        // Act
        var achado = Assert.Single(Conferir(itens).Achados);

        // Assert
        Assert.Equal((Gravidade.Confira, "000001"), (achado.Gravidade, achado.Escrito));
        Assert.StartsWith("200003", achado.Esperado);
        Assert.Contains("200038", achado.Esperado);
    }

    [Theory]
    [InlineData("87131000", "200007", 100)] // cadeira de rodas
    [InlineData("90181100", "200004", 100)] // eletrocardiógrafo
    [InlineData("49119100", "200039", 60)] // estampas
    public void Codigo_que_a_tabela_da_ao_NCM_nunca_difere_do_geral(string ncm, string classe, int reducao)
    {
        // Arrange
        var itens = Com(ncm, IbsCbs(classe, reducao: reducao));

        // Act
        var achado = Assert.Single(Conferir(itens).Achados);

        // Assert
        Assert.Equal((Gravidade.Confira, classe), (achado.Gravidade, achado.Escrito));
        Assert.Contains(classe, achado.Esperado);
        // Sem dizer quanto seria pelo geral: quem confiasse pagaria a mais.
        Assert.DoesNotContain("R$", achado.Detalhe);
    }

    [Fact]
    public void Codigo_de_outro_produto_onde_ha_regra_listada_nao_diz_o_valor_pelo_geral()
    {
        // Arrange: cadeira de rodas com o código de outro dispositivo.
        var itens = Com("87131000", IbsCbs("200004", reducao: 100));

        // Act
        var achado = Assert.Single(Conferir(itens).Achados);

        // Assert
        Assert.Equal(Gravidade.Confira, achado.Gravidade);
        Assert.Contains("200007", achado.Esperado);
        Assert.DoesNotContain("R$", achado.Detalhe);
    }

    [Theory]
    [InlineData("999999", "não está na tabela")]
    [InlineData("000002", "depende da operação")]
    public void Codigo_que_o_NCM_nao_julga_vira_confira(string classe, string motivo)
    {
        // Arrange
        var itens = Com(Panela, IbsCbs(classe));

        // Act
        var achado = Assert.Single(Conferir(itens).Achados);

        // Assert
        Assert.Equal(Gravidade.Confira, achado.Gravidade);
        Assert.Contains(motivo, achado.Detalhe);
    }

    [Fact]
    public void Codigo_vazio_e_dito_como_vazio()
    {
        // Arrange
        var itens = Com(Panela, IbsCbs(""));

        // Act
        var achado = Assert.Single(Conferir(itens).Achados);

        // Assert
        Assert.Equal((Gravidade.Difere, "vazio"), (achado.Gravidade, achado.Escrito));
        Assert.Contains("Na nota: vazio. Esperado: 000001.", achado.Frase);
    }

    [Fact]
    public void Combustivel_com_o_codigo_geral_vira_confira()
    {
        // Arrange
        var itens = Com(Gasolina, IbsCbs());

        // Act
        var achado = Assert.Single(Conferir(itens).Achados);

        // Assert
        Assert.Equal(Gravidade.Confira, achado.Gravidade);
    }

    [Fact]
    public void NCM_fora_da_tabela_nao_tem_o_codigo_conferido_mas_tem_a_conta()
    {
        // Arrange
        var itens = Com("00000000", IbsCbs(valorCbs: 9));

        // Act
        var achados = Conferir(itens).Achados;

        // Assert
        Assert.Equal(["Código de classificação", "Valor da CBS"], achados.Select(a => a.Assunto));
    }

    [Fact]
    public void Reducao_diferente_da_do_codigo_escrito_aparece()
    {
        // Arrange
        var itens = Com(Arroz, IbsCbs("200003", reducao: 60));

        // Act
        var achados = Conferir(itens).Achados;

        // Assert
        Assert.Equal(
            [("Redução do IBS do estado", "60%", "100%"), ("Redução da CBS", "60%", "100%")],
            achados.Select(a => (a.Assunto, a.Escrito, a.Esperado)));
        Assert.All(achados, a => Assert.Equal(Gravidade.Difere, a.Gravidade));
        Assert.Equal("É a redução do código 200003, escrito na nota. Com ela, o valor seria R$ 0,00.", achados[1].Detalhe);
    }

    [Theory]
    [InlineData(5.41, false)]
    [InlineData(5.39, false)]
    [InlineData(5.42, true)]
    [InlineData(9, true)]
    public void A_conta_fecha_com_um_centavo_de_folga(double escrito, bool difere)
    {
        // Arrange
        var itens = Com(Panela, IbsCbs(valorCbs: (decimal)escrito));

        // Act
        var achados = Conferir(itens).Achados;

        // Assert
        Assert.Equal(difere, achados.Any(a => (a.Assunto, a.Esperado) == ("Valor da CBS", "R$ 5,40")));
        Assert.Equal(difere ? 1 : 0, achados.Count);
    }

    [Fact]
    public void Aliquota_de_teste_e_conferida_e_a_de_marco_de_2027_em_diante_nao()
    {
        // Arrange
        var itens = Com(Panela, IbsCbs(cbs: 8.8m));

        // Act
        var em2026 = Conferir(itens).Achados;
        var emMarco = Conferir(itens, data: "2027-03-05").Achados;

        // Assert
        var achado = Assert.Single(em2026);
        Assert.Equal((Gravidade.Difere, "Alíquota da CBS", "8,80%", "0,90%"), (achado.Gravidade, achado.Assunto, achado.Escrito, achado.Esperado));
        Assert.Empty(emMarco);
    }

    [Fact]
    public void Aliquota_efetiva_que_nao_bate_com_a_reducao_aparece()
    {
        // Arrange
        var itens = Com(Arroz, IbsCbs("200003", reducao: 100).Replace("<pAliqEfet>0.00</pAliqEfet></gRed><vCBS>", "<pAliqEfet>0.45</pAliqEfet></gRed><vCBS>", StringComparison.Ordinal));

        // Act
        var achados = Conferir(itens).Achados;

        // Assert
        Assert.Contains(achados, a => (a.Assunto, a.Escrito, a.Esperado) == ("Alíquota efetiva da CBS", "0,45%", "0,00%"));
    }

    [Theory]
    [InlineData(3, "2026-08-02", Gravidade.Informacao)]
    [InlineData(3, "2026-08-03", Gravidade.Difere)]
    [InlineData(1, "2027-02-28", Gravidade.Informacao)]
    [InlineData(1, "2027-03-01", Gravidade.Confira)]
    [InlineData(4, "2027-03-01", Gravidade.Confira)]
    public void Nota_sem_os_campos_e_dita_como_tal_conforme_a_data(int crt, string data, Gravidade gravidade)
    {
        // Arrange
        var itens = Item(1) + Item(2);

        // Act
        var raioX = Conferir(itens, crt, data);

        // Assert
        var achado = Assert.Single(raioX.Achados);
        Assert.Equal((gravidade, "Campos da reforma"), (achado.Gravidade, achado.Assunto));
        Assert.Equal([1, 2], achado.Itens);
        Assert.Equal(0, raioX.ComCampos);
        Assert.DoesNotContain("multa", achado.Detalhe);
        Assert.DoesNotContain("inválida", achado.Detalhe);
    }

    [Theory]
    [InlineData("2026-12-31", Gravidade.Informacao)]
    [InlineData("2027-01-01", Gravidade.Difere)]
    public void Combustivel_e_importacao_sem_os_campos_so_devem_em_2027(string data, Gravidade gravidade)
    {
        // Arrange
        var itens = Item(1, cfop: "3102");

        // Act
        var achado = Assert.Single(Conferir(itens, data: data).Achados);

        // Assert
        Assert.Equal(gravidade, achado.Gravidade);
    }

    [Fact]
    public void Cada_achado_vira_uma_frase_com_o_escrito_o_esperado_e_a_norma()
    {
        // Arrange
        var itens = Item(1) + Item(2) + Item(3) + Com(Panela, IbsCbs(valorCbs: 9), 4);

        // Act
        var raioX = Conferir(itens);

        // Assert
        Assert.Equal("2 pontos para olhar. Itens com os campos da reforma: 1 de 4.", raioX.Resumo);
        var sem = raioX.Achados[0];
        Assert.Equal("Difere, itens 1, 2 e 3. Campos da reforma. Na nota: sem os campos. Esperado: cClassTrib, IBS e CBS.", sem.Frase);
        var valor = raioX.Achados[1];
        Assert.Equal("Difere, item 4. Valor da CBS. Na nota: R$ 9,00. Esperado: R$ 5,40.", valor.Frase.Replace('\u00A0', ' '));
        Assert.EndsWith("Leiaute da NF-e, NT 2025.002.", valor.Porque);
    }

    [Theory]
    [InlineData(false, "2026-12-26", "Esta nota não traz os campos da reforma (cClassTrib, IBS e CBS).")]
    [InlineData(true, "2026-12-26", "Nenhuma diferença. Itens com os campos da reforma: 1 de 1.")]
    public void O_resumo_diz_quando_nao_ha_o_que_olhar(bool comCampos, string data, string resumo)
    {
        // Arrange
        var itens = comCampos ? Com(Panela, IbsCbs()) : Item(1);

        // Act
        var raioX = Conferir(itens, data: data);

        // Assert
        Assert.Equal(resumo, raioX.Resumo);
    }

    [Fact]
    public void Muitos_itens_no_mesmo_achado_sao_resumidos()
    {
        // Arrange
        var itens = string.Concat(Enumerable.Range(1, 12).Select(n => Item(n)));

        // Act
        var achado = Assert.Single(Conferir(itens).Achados);

        // Assert
        Assert.StartsWith("Difere, itens 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 e mais 2.", achado.Frase);
    }

    [Fact]
    public void Compra_de_governo_nao_tem_a_aliquota_efetiva_conferida()
    {
        // Arrange
        var reforma = IbsCbs("200003", reducao: 100).Replace("<pAliqEfet>0.00</pAliqEfet></gRed><vCBS>", "<pAliqEfet>0.45</pAliqEfet></gRed><vCBS>", StringComparison.Ordinal)
            .Replace("<vCBS>0.00</vCBS>", "<vCBS>2.70</vCBS>", StringComparison.Ordinal);

        // Act
        var achados = Conferir(Com(Arroz, reforma), ide: "<gCompraGov><tpEnteGov>1</tpEnteGov><pRedutor>10.00</pRedutor></gCompraGov>").Achados;

        // Assert
        Assert.Empty(achados);
    }
}
