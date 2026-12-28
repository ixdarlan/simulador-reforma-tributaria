using System.Text;
using Simulador.Empresa.Notas;
using static Simulador.Testes.Notas.XmlDeTeste;

namespace Simulador.Testes.Notas;

public class LeitorDaNfeTestes
{
    private static NotaFiscal Ler(string xml) => LeitorDaNfe.Ler(Arquivo(xml));

    private static string Erro(string xml) => Assert.Throws<ErroDaNota>(() => Ler(xml)).Message;

    [Fact]
    public void Le_o_cabecalho_e_o_total()
    {
        // Arrange
        var xml = Nota(Item(), total: 612.5m, origem: "SP", destino: "RJ", consumidorFinal: 0, indicadorDoDestinatario: 1);

        // Act
        var n = Ler(xml);

        // Assert
        Assert.Equal(("123", "1", new DateOnly(2026, 12, 26), 3), (n.Numero, n.Serie, n.Emissao, n.Crt));
        Assert.Equal(("SP", "RJ", false, true, 612.5m), (n.UfDoEmitente, n.UfDoDestino, n.ConsumidorFinal, n.Contribuinte, n.Total));
        Assert.Equal((false, false, false, true), (n.Entrada, n.Devolucao, n.DeTeste, n.Autorizada));
    }

    [Fact]
    public void Le_frete_desconto_e_impostos_de_cada_item()
    {
        // Arrange
        var panela = Item(1, frete: 10, seguro: 2, outras: 3, desconto: 5,
            icms: "<ICMS20><orig>0</orig><CST>20</CST><pRedBC>10.00</pRedBC><pICMS>18.00</pICMS><pFCP>2.00</pFCP></ICMS20>",
            ipi: "<IPI><IPITrib><CST>50</CST><vBC>600.00</vBC><pIPI>5.00</pIPI><vIPI>30.00</vIPI></IPITrib></IPI>");
        var arroz = Item(2, "Arroz", "10063021", valor: 400, pis: "<PISNT><CST>06</CST></PISNT>", cofins: "<COFINSNT><CST>06</CST></COFINSNT>");

        // Act
        var n = Ler(Nota(panela + arroz, total: 1040));

        // Assert
        Assert.Equal(2, n.Itens.Count);
        var p = n.Itens[0];
        Assert.Equal((1, "Panela", "73239300", "5102", 600m, 10m, 2m, 3m, 5m), (p.Numero, p.Nome, p.Ncm, p.Cfop, p.Valor, p.Frete, p.Seguro, p.Outras, p.Desconto));
        Assert.Equal(("20", 18m, 10m, 2m, 30m, "01", 0.65m, 3m, true), (p.CstDoIcms, p.Icms, p.ReducaoDaBase, p.Fcp, p.Ipi, p.CstDoPis, p.Pis, p.Cofins, p.NoTotal));
        Assert.Equal(("Arroz", "06", 0m, 0m), (n.Itens[1].Nome, n.Itens[1].CstDoPis, n.Itens[1].Pis, n.Itens[1].Cofins));
    }

    [Fact]
    public void Le_o_DIFAL_a_substituicao_o_combustivel_e_o_diferimento()
    {
        // Arrange
        var comDifal = Item(1, icms: "<ICMS00><CST>00</CST><pICMS>12.00</pICMS></ICMS00>",
            outros: "<ICMSUFDest><pFCPUFDest>2.00</pFCPUFDest><pICMSUFDest>20.00</pICMSUFDest><pICMSInter>12.00</pICMSInter></ICMSUFDest>");
        var comSt = Item(2, icms: "<ICMS10><CST>10</CST><pICMS>18.00</pICMS><vICMSST>25.00</vICMSST><vFCPST>1.00</vFCPST></ICMS10>");
        var gasolina = Item(3, "Gasolina", "27101259", noProduto: "<comb><cProdANP>320102001</cProdANP></comb>");
        var diferido = Item(4, icms: "<ICMS51><CST>51</CST><pICMS>18.00</pICMS><pDif>50.00</pDif></ICMS51>", noTotal: 0);

        // Act
        var n = Ler(Nota(comDifal + comSt + gasolina + diferido));

        // Assert
        Assert.Equal((12m, 20m, 2m), (n.Itens[0].Icms, n.Itens[0].IcmsNoDestino, n.Itens[0].Fcp));
        Assert.Equal(26m, n.Itens[1].St);
        Assert.Equal((false, true), (n.Itens[1].Combustivel, n.Itens[2].Combustivel));
        Assert.Equal((9m, false), (n.Itens[3].Icms, n.Itens[3].NoTotal));
    }

    [Fact]
    public void Os_campos_da_reforma_sao_lidos_como_a_nota_escreveu()
    {
        // Arrange
        var xml = Nota(Item(outros: IbsCbs("200003", reducao: 100)) + Item(2));

        // Act
        var itens = LeitorDaNfe.Ler(Arquivo(xml)).Itens;

        // Assert
        var r = itens[0].IbsCbs!;
        Assert.Equal(("000", "200003", 600m), (r.Cst, r.Classificacao, r.Base));
        Assert.Equal(new TributoDaNota(0.9m, 100, 0, 0, 0, 0), r.Cbs);
        Assert.Equal(new TributoDaNota(0.1m, 100, 0, 0, 0, 0), r.IbsUf);
        Assert.Null(itens[1].IbsCbs);
    }

    [Theory]
    [InlineData("302", "A Sefaz denegou o uso desta nota (protocolo 302): ela não vale, e a conta não é feita.")]
    [InlineData("110", "A Sefaz denegou o uso desta nota (protocolo 110): ela não vale, e a conta não é feita.")]
    [InlineData("101", "O protocolo diz que esta nota foi cancelada (protocolo 101): ela não vale, e a conta não é feita.")]
    [InlineData("204", "A Sefaz não autorizou esta nota (protocolo 204): ela não vale, e a conta não é feita.")]
    [InlineData("x<y", "A Sefaz não autorizou esta nota: ela não vale, e a conta não é feita.")]
    [InlineData("100", null)]
    [InlineData("150", null)]
    [InlineData(null, null)]
    public void Nota_que_a_Sefaz_recusou_diz_por_que_nao_vale(string? situacao, string? motivo)
    {
        // Arrange
        var xml = Nota(Item(), situacao: situacao?.Replace("<", "&lt;", StringComparison.Ordinal));

        // Act
        var nota = LeitorDaNfe.Ler(Arquivo(xml));

        // Assert
        Assert.Equal(motivo, nota.PorQueNaoVale);
    }

    [Fact]
    public void Le_o_CSOSN_de_quem_e_do_Simples()
    {
        var n = Ler(Nota(Item(icms: "<ICMSSN102><orig>0</orig><CSOSN>102</CSOSN></ICMSSN102>"), crt: 1));

        Assert.Equal((1, "102", 0m), (n.Crt, n.Itens[0].CstDoIcms, n.Itens[0].Icms));
    }

    [Fact]
    public void Nome_documento_endereco_e_chave_nao_ficam()
    {
        // Arrange
        var xml = Nota(Item());

        // Act
        var n = Ler(xml);
        var tudo = $"{n} {string.Join(' ', n.Itens)}";

        // Assert
        foreach (var segredo in new[] { "Fulana", "Escondida", "Particular", "example.com", "casa azul", "12345678000199", "11122233344", "3526121234" })
        {
            Assert.DoesNotContain(segredo, tudo);
        }
    }

    [Fact]
    public void Le_o_nome_de_quem_tem_CNPJ_e_nunca_o_de_quem_tem_CPF()
    {
        // Arrange e Act
        var aPessoa = Ler(Nota(Item()));
        var aEmpresa = Ler(Nota(Item(), destinatario: Cliente));

        // Assert: o nome da empresa só serve à tela do mapa (decisão 14).
        Assert.Equal(("Loja Segredo Ltda", null), (aPessoa.NomeDoEmitente, aPessoa.NomeDoDestinatario));
        Assert.Equal("Fulana de Tal", aEmpresa.NomeDoDestinatario);
    }

    // O MEI aberto antes de 12/12/2022 pode ter o CPF no nome, e o CPF não é lido (decisão 14).
    [Theory]
    [InlineData("MARIA DA SILVA 123.456.789-09", "MARIA DA SILVA")]
    [InlineData("MARIA DA SILVA 12345678909", "MARIA DA SILVA")]
    [InlineData("123.456.789-09 - MARIA DA SILVA", "MARIA DA SILVA")]
    [InlineData("12345678909", "")]
    [InlineData("12.345.678 MARIA DA SILVA", "12.345.678 MARIA DA SILVA")]
    public void O_CPF_no_nome_da_empresa_sai(string escrito, string lido)
    {
        var xml = Nota(Item()).Replace("Loja Segredo Ltda", escrito, StringComparison.Ordinal);

        Assert.Equal(lido, Ler(xml).NomeDoEmitente);
    }

    [Fact]
    public void Nota_de_teste_sem_protocolo_devolucao_e_entrada_sao_ditas()
    {
        var n = Ler(Nota(Item(), ambiente: 2, situacao: null, finalidade: 4, tipo: 0));

        Assert.Equal((true, false, true, true), (n.DeTeste, n.Autorizada, n.Devolucao, n.Entrada));
    }

    [Fact]
    public void Le_a_NFe_sem_o_envelope_do_protocolo()
    {
        var xml = Nota(Item());
        var so = xml[xml.IndexOf("<NFe>", StringComparison.Ordinal)..(xml.IndexOf("</NFe>", StringComparison.Ordinal) + 6)]
            .Replace("<NFe>", $"<NFe xmlns=\"{Espaco}\">", StringComparison.Ordinal);

        Assert.Equal(("123", false), (Ler(so).Numero, Ler(so).Autorizada));
    }

    [Fact]
    public void Nome_de_produto_perde_controles_e_tem_tamanho_limitado()
    {
        var n = Ler(Nota(Item(nome: "Panela\tde&#10;ferro&#x2028;&#x2029;" + new string('a', 300))));

        Assert.StartsWith("Panela de ferro aaa", n.Itens[0].Nome);
        Assert.Equal(120, n.Itens[0].Nome.Length);
    }

    [Theory]
    [InlineData("<?xml version=\"1.0\"?><!DOCTYPE nfeProc [<!ENTITY a \"aaaa\">]><nfeProc xmlns=\"http://www.portalfiscal.inf.br/nfe\">&a;</nfeProc>")]
    [InlineData("<?xml version=\"1.0\"?><!DOCTYPE nfeProc SYSTEM \"file:///etc/passwd\"><nfeProc xmlns=\"http://www.portalfiscal.inf.br/nfe\"/>")]
    public void DTD_e_recusada(string xml) => Assert.Equal(ErroDaNota.Estragada, Erro(xml));

    [Fact]
    public void Arquivo_grande_demais_e_recusado()
    {
        var xml = Nota(Item()).Replace("Entregar", new string('x', 3_000_000), StringComparison.Ordinal);

        Assert.Equal(ErroDaNota.Grande, Erro(xml));
    }

    [Fact]
    public void Aninhamento_sem_fim_e_recusado()
    {
        var fundo = string.Concat(Enumerable.Repeat("<a>", 100_000)) + string.Concat(Enumerable.Repeat("</a>", 100_000));

        Assert.Equal(ErroDaNota.Estragada, Erro(Nota(Item() + fundo)));
    }

    [Theory]
    [InlineData("isto não é XML")]
    [InlineData("<html><body>oi</body></html>")]
    [InlineData("<?xml version=\"1.0\"?><nfeProc xmlns=\"http://exemplo\"/>")]
    public void O_que_nao_e_nota_e_dito(string conteudo) => Assert.Equal(ErroDaNota.NaoEhNota, Erro(conteudo));

    [Fact]
    public void Cada_documento_que_nao_se_le_tem_o_seu_recado()
    {
        Assert.Equal(ErroDaNota.DeConsumidor, Erro(Nota(Item(), modelo: 65)));
        Assert.Equal(ErroDaNota.Evento, Erro($"<procEventoNFe xmlns=\"{Espaco}\" versao=\"1.00\"/>"));
        Assert.Equal(ErroDaNota.OutroDocumento, Erro("<cteProc xmlns=\"http://www.portalfiscal.inf.br/cte\" versao=\"4.00\"/>"));
        Assert.Equal(ErroDaNota.VariasNotas, Erro($"<enviNFe xmlns=\"{Espaco}\"><NFe/><NFe/></enviNFe>"));
        Assert.Equal(ErroDaNota.SemItens, Erro(Nota("")));
    }

    [Theory]
    [InlineData("<vProd>600.00</vProd>", "<vProd>-600.00</vProd>")]
    [InlineData("<vProd>600.00</vProd>", "<vProd>6e30</vProd>")]
    [InlineData("<vProd>600.00</vProd>", "<vProd>99999999999999999999</vProd>")]
    [InlineData("<vProd>600.00</vProd>", "")]
    [InlineData("<pICMS>18.00</pICMS>", "<pICMS>1800</pICMS>")]
    [InlineData("<CRT>3</CRT>", "<CRT>9</CRT>")]
    [InlineData("<UF>SP</UF></enderEmit>", "<UF>ZZ</UF></enderEmit>")]
    [InlineData("</det>", "")]
    public void Nota_estragada_e_recusada(string de, string para)
    {
        var xml = Nota(Item()).Replace(de, para, StringComparison.Ordinal);

        Assert.Equal(ErroDaNota.Estragada, Erro(xml));
    }

    [Fact]
    public void Destino_fora_do_pais_vem_como_EX() => Assert.Equal("EX", Ler(Nota(Item(cfop: "7102"), destino: "EX")).UfDoDestino);

    [Fact]
    public void Aceita_o_arquivo_com_BOM()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(Nota(Item()))).ToArray();

        Assert.Equal("123", LeitorDaNfe.Ler(new MemoryStream(bytes)).Numero);
    }
}
