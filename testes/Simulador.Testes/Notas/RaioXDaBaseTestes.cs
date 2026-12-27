using Simulador.Empresa.Notas;
using Simulador.Parametros;
using static Simulador.Testes.Notas.XmlDeTeste;

namespace Simulador.Testes.Notas;

public class RaioXDaBaseTestes
{
    private const string Icms = "<ICMS00><orig>0</orig><CST>00</CST><pICMS>18.00</pICMS><vICMS>108.00</vICMS></ICMS00>";
    private const string Pis = "<PISAliq><CST>01</CST><pPIS>0.65</pPIS><vPIS>3.90</vPIS></PISAliq>";
    private const string Cofins = "<COFINSAliq><CST>01</CST><pCOFINS>3.00</pCOFINS><vCOFINS>18.00</vCOFINS></COFINSAliq>";

    private static readonly TabelasEmbutidas Tabelas = TabelasEmbutidas.Carregar();

    private static RaioXDaNota Conferir(string itens, int crt = 3, int finalidade = 1, string? reforma = null) =>
        RaioXDaNota.Conferir(LeitorDaNfe.Ler(Arquivo(Nota(itens, crt: crt, finalidade: finalidade, reforma: reforma))), Tabelas);

    private static string Panela(decimal baseDaConta, string icms = Icms, string cfop = "5102", string cst = "000", string outros = "", int numero = 1) =>
        Item(numero, cfop: cfop, icms: icms, pis: Pis, cofins: Cofins, outros: outros + IbsCbs(baseDaConta: baseDaConta, cst: cst));

    private static string Limpo(string texto) => texto.Replace('\u00A0', ' ');

    [Theory]
    [InlineData(470.10)]
    [InlineData(470.11)]
    [InlineData(470.09)]
    public void Base_sem_ICMS_PIS_e_Cofins_confere(double escrita)
    {
        // Arrange
        var itens = Panela((decimal)escrita);

        // Act
        var achados = Conferir(itens).Achados;

        // Assert
        Assert.Empty(achados);
    }

    [Fact]
    public void Base_que_nao_tirou_os_impostos_difere_e_mostra_a_composicao()
    {
        // Arrange
        var itens = Panela(600);

        // Act
        var achado = Assert.Single(Conferir(itens).Achados);

        // Assert
        Assert.Equal((Gravidade.Difere, "Base de cálculo"), (achado.Gravidade, achado.Assunto));
        Assert.Equal(("R$ 600,00", "R$ 470,10"), (Limpo(achado.Escrito), Limpo(achado.Esperado)));
        Assert.Equal("Valor R$ 600,00, menos ICMS R$ 108,00, PIS R$ 3,90 e Cofins R$ 18,00. LC 214/2025, art. 12.", Limpo(achado.Porque));
    }

    [Fact]
    public void Frete_desconto_II_e_Seletivo_entram_e_o_ICMS_do_destino_sai()
    {
        // Arrange
        var itens = Item(1, frete: 10, seguro: 2, outras: 3, desconto: 5, icms: Icms, pis: Pis, cofins: Cofins,
            ipi: "<IPI><IPITrib><vIPI>30.00</vIPI></IPITrib></IPI>",
            outros: "<II><vII>20.00</vII></II><ICMSUFDest><pFCPUFDest>2.00</pFCPUFDest><vFCPUFDest>1.00</vFCPUFDest><vICMSUFDest>4.00</vICMSUFDest><vICMSUFRemet>0.00</vICMSUFRemet></ICMSUFDest>"
                + "<IS><vIS>7.00</vIS></IS>" + IbsCbs(baseDaConta: 100));

        // Act
        var achado = Assert.Single(Conferir(itens).Achados);

        // Assert: 600 + 10 + 2 + 3 + 20 + 7 - 5 - 108 - 5 - 3,90 - 18
        Assert.Equal("R$ 502,10", Limpo(achado.Esperado));
    }

    [Theory]
    [InlineData("<ICMS00><orig>0</orig><CST>00</CST><vICMS>108.00</vICMS><vICMSDeson>5.00</vICMSDeson></ICMS00>", "5102", "000", 1)]
    [InlineData("<ICMS51><orig>0</orig><CST>51</CST><vICMSDif>8.00</vICMSDif><vICMS>100.00</vICMS></ICMS51>", "5102", "000", 1)]
    [InlineData("<ICMS60><orig>0</orig><CST>60</CST></ICMS60>", "5405", "000", 1)]
    [InlineData(Icms, "5102", "510", 1)]
    [InlineData(Icms, "1202", "000", 4)]
    [InlineData("<ICMS61><orig>0</orig><CST>61</CST><vICMSMonoRet>9.00</vICMSMonoRet></ICMS61>", "5656", "000", 1)]
    public void Base_com_o_que_o_XML_nao_decide_vira_confira(string icms, string cfop, string cst, int finalidade)
    {
        // Arrange
        var itens = Panela(600, icms, cfop, cst);

        // Act
        var achado = Assert.Single(Conferir(itens, finalidade: finalidade).Achados, a => a.Assunto == "Base de cálculo");

        // Assert
        Assert.Equal(Gravidade.Confira, achado.Gravidade);
    }

    [Fact]
    public void Item_que_nao_soma_no_total_da_nota_vira_confira()
    {
        // Arrange
        var itens = Item(1, noTotal: 0, icms: Icms, pis: Pis, cofins: Cofins, outros: IbsCbs());

        // Act
        var achado = Assert.Single(Conferir(itens).Achados);

        // Assert
        Assert.Equal((Gravidade.Confira, "Base de cálculo"), (achado.Gravidade, achado.Assunto));
    }

    [Theory]
    [InlineData(1, "5102", 1)]
    [InlineData(3, "3102", 1)]
    [InlineData(3, "5102", 2)]
    [InlineData(3, "5102", 3)]
    public void Base_do_Simples_da_importacao_e_de_complemento_nao_e_conferida(int crt, string cfop, int finalidade)
    {
        // Arrange
        var itens = Panela(600, cfop: cfop);

        // Act
        var achados = Conferir(itens, crt, finalidade).Achados;

        // Assert
        Assert.DoesNotContain(achados, a => a.Assunto == "Base de cálculo");
    }

    [Fact]
    public void Total_que_nao_e_a_soma_dos_itens_difere_na_nota_inteira()
    {
        // Arrange
        var itens = Panela(470.10m) + Panela(470.10m, numero: 2);
        var totais = Totais(itens).Replace("<vCBS>8.46</vCBS>", "<vCBS>9.00</vCBS>", StringComparison.Ordinal);

        // Act
        var achado = Assert.Single(Conferir(itens, reforma: totais).Achados);

        // Assert
        Assert.Equal((Gravidade.Difere, "Total da CBS"), (achado.Gravidade, achado.Assunto));
        Assert.Empty(achado.Itens);
        Assert.Equal("Difere, nota inteira. Total da CBS. Na nota: R$ 9,00. Esperado: R$ 8,46.", Limpo(achado.Frase));
        Assert.Contains("W56-10", achado.Norma);
    }

    [Theory]
    [InlineData("<vBCIBSCBS>940.20</vBCIBSCBS>", "<vBCIBSCBS>900.00</vBCIBSCBS>", "Total da base de cálculo")]
    [InlineData("<vIBSUF>0.94</vIBSUF></gIBSUF>", "<vDif>1.00</vDif><vIBSUF>0.94</vIBSUF></gIBSUF>", "Total do diferimento do IBS do estado")]
    [InlineData("<vIBS>0.94</vIBS>", "<vIBS>2.00</vIBS>", "Total do IBS")]
    public void Cada_total_escrito_e_comparado_com_a_soma(string certo, string errado, string assunto)
    {
        // Arrange
        var itens = Panela(470.10m) + Panela(470.10m, numero: 2);
        var totais = Totais(itens);
        Assert.Contains(certo, totais);

        // Act
        var achados = Conferir(itens, reforma: totais.Replace(certo, errado, StringComparison.Ordinal)).Achados;

        // Assert
        Assert.Equal(assunto, Assert.Single(achados).Assunto);
    }

    [Fact]
    public void Nota_sem_o_grupo_dos_totais_e_dita_e_sem_o_total_da_base_nao()
    {
        // Arrange
        var itens = Panela(470.10m);

        // Act
        var semGrupo = Conferir(itens, reforma: "").Achados;
        var semABase = Conferir(itens, reforma: Totais(itens).Replace("<vBCIBSCBS>470.10</vBCIBSCBS>", "", StringComparison.Ordinal)).Achados;

        // Assert
        Assert.Equal((Gravidade.Difere, "Totais do IBS e da CBS"), (Assert.Single(semGrupo).Gravidade, semGrupo[0].Assunto));
        Assert.Empty(semABase);
    }
}
