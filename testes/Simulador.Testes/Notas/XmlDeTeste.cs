using System.Globalization;
using System.IO;
using System.Text;

namespace Simulador.Testes.Notas;

/// <summary>XML de NF-e inventado, só com o que o programa lê e com o que ele deve ignorar.</summary>
internal static class XmlDeTeste
{
    public const string Espaco = "http://www.portalfiscal.inf.br/nfe";

    public static string N(decimal valor) => valor.ToString("0.00##", CultureInfo.InvariantCulture);

    public static string Tag(string nome, decimal valor) => valor == 0 ? "" : $"<{nome}>{N(valor)}</{nome}>";

    public static string Item(
        int numero = 1, string nome = "Panela", string ncm = "73239300", string cfop = "5102", decimal valor = 600,
        decimal frete = 0, decimal seguro = 0, decimal outras = 0, decimal desconto = 0, int noTotal = 1,
        string icms = "<ICMS00><orig>0</orig><CST>00</CST><pICMS>18.00</pICMS></ICMS00>",
        string ipi = "", string pis = "<PISAliq><CST>01</CST><pPIS>0.65</pPIS></PISAliq>",
        string cofins = "<COFINSAliq><CST>01</CST><pCOFINS>3.00</pCOFINS></COFINSAliq>", string outros = "", string noProduto = "") =>
        $"<det nItem=\"{numero}\"><prod><cProd>{numero}</cProd><xProd>{nome}</xProd><NCM>{ncm}</NCM><CFOP>{cfop}</CFOP>"
        + $"<vProd>{N(valor)}</vProd>{Tag("vFrete", frete)}{Tag("vSeg", seguro)}{Tag("vDesc", desconto)}{Tag("vOutro", outras)}<indTot>{noTotal}</indTot>{noProduto}</prod>"
        + $"<imposto><ICMS>{icms}</ICMS>{ipi}<PIS>{pis}</PIS><COFINS>{cofins}</COFINS>{outros}</imposto></det>";

    public static string Nota(
        string itens, decimal total = 600, int crt = 3, string origem = "SP", string destino = "SP", int modelo = 55,
        int tipo = 1, int finalidade = 1, int consumidorFinal = 1, int indicadorDoDestinatario = 9, int ambiente = 1,
        string? situacao = "100", string ide = "") =>
        $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><nfeProc xmlns=\"{Espaco}\" versao=\"4.00\"><NFe><infNFe Id=\"NFe35261212345678000199550010000001231000001234\" versao=\"4.00\">"
        + $"<ide><mod>{modelo}</mod><serie>1</serie><nNF>123</nNF><dhEmi>2026-12-26T10:15:00-03:00</dhEmi><tpNF>{tipo}</tpNF>{ide}<tpAmb>{ambiente}</tpAmb><finNFe>{finalidade}</finNFe><indFinal>{consumidorFinal}</indFinal></ide>"
        + $"<emit><CNPJ>12345678000199</CNPJ><xNome>Loja Segredo Ltda</xNome><enderEmit><xLgr>Rua Escondida</xLgr><UF>{origem}</UF></enderEmit><IE>111111111111</IE><CRT>{crt}</CRT></emit>"
        + $"<dest><CPF>11122233344</CPF><xNome>Fulana de Tal</xNome><enderDest><xLgr>Avenida Particular</xLgr><UF>{destino}</UF></enderDest><indIEDest>{indicadorDoDestinatario}</indIEDest><email>fulana@example.com</email></dest>"
        + $"{itens}<total><ICMSTot><vNF>{N(total)}</vNF></ICMSTot></total><infAdic><infCpl>Entregar na casa azul</infCpl></infAdic></infNFe></NFe>"
        + (situacao is null ? "" : $"<protNFe versao=\"4.00\"><infProt><cStat>{situacao}</cStat></infProt></protNFe>")
        + "</nfeProc>";

    public static Stream Arquivo(string xml) => new MemoryStream(Encoding.UTF8.GetBytes(xml));
}
