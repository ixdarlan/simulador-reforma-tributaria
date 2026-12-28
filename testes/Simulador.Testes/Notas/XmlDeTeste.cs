using System.Globalization;
using System.IO;
using System.Text;
using System.Xml.Linq;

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
        string? situacao = "100", string ide = "", string chave = Chave, string emitente = Matriz, string? destinatario = null, string data = "2026-12-26",
        string? reforma = null) =>
        $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><nfeProc xmlns=\"{Espaco}\" versao=\"4.00\"><NFe><infNFe Id=\"NFe{chave}\" versao=\"4.00\">"
        + $"<ide><mod>{modelo}</mod><serie>1</serie><nNF>123</nNF><dhEmi>{data}T10:15:00-03:00</dhEmi><tpNF>{tipo}</tpNF>{ide}<tpAmb>{ambiente}</tpAmb><finNFe>{finalidade}</finNFe><indFinal>{consumidorFinal}</indFinal></ide>"
        + $"<emit><CNPJ>{emitente}</CNPJ><xNome>Loja Segredo Ltda</xNome><enderEmit><xLgr>Rua Escondida</xLgr><UF>{origem}</UF></enderEmit><IE>111111111111</IE><CRT>{crt}</CRT></emit>"
        + $"<dest>{(destinatario is null ? "<CPF>11122233344</CPF>" : $"<CNPJ>{destinatario}</CNPJ>")}<xNome>Fulana de Tal</xNome><enderDest><xLgr>Avenida Particular</xLgr><UF>{destino}</UF></enderDest><indIEDest>{indicadorDoDestinatario}</indIEDest><email>fulana@example.com</email></dest>"
        + $"{itens}<total><ICMSTot><vNF>{N(total)}</vNF></ICMSTot>{reforma ?? Totais(itens)}</total><infAdic><infCpl>Entregar na casa azul</infCpl></infAdic></infNFe></NFe>"
        + (situacao is null ? "" : $"<protNFe versao=\"4.00\"><infProt><cStat>{situacao}</cStat></infProt></protNFe>")
        + "</nfeProc>";

    public const string Chave = "35261212345678000199550010000001231000001234";
    public const string Matriz = "12345678000199", Filial = "12345678000270", Fornecedor = "98765432000110", Cliente = "55555555000155";

    /// <summary>O evento de cancelamento, como o emissor grava ao lado da nota.</summary>
    public static string Cancelamento(string chave = Chave, string tipo = "110111", string situacao = "135") =>
        $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><procEventoNFe xmlns=\"{Espaco}\" versao=\"1.00\"><evento><infEvento><chNFe>{chave}</chNFe><tpEvento>{tipo}</tpEvento></infEvento></evento>"
        + $"<retEvento><infEvento><cStat>{situacao}</cStat></infEvento></retEvento></procEventoNFe>";

    /// <summary>Os campos da reforma do item. Com redução, vai a alíquota efetiva, como manda o leiaute.</summary>
    public static string IbsCbs(
        string classe = "000001", decimal baseDaConta = 600, decimal reducao = 0, decimal cbs = 0.9m, decimal ibsUf = 0.1m, decimal ibsMun = 0,
        decimal? valorCbs = null, string cst = "000")
    {
        decimal Efetiva(decimal aliquota) => aliquota * (100 - reducao) / 100;
        decimal Valor(decimal aliquota) => decimal.Round(baseDaConta * Efetiva(aliquota) / 100, 2);
        string Red(decimal aliquota) => reducao == 0 ? "" : $"<gRed><pRedAliq>{N(reducao)}</pRedAliq><pAliqEfet>{N(Efetiva(aliquota))}</pAliqEfet></gRed>";
        return $"<IBSCBS><CST>{cst}</CST><cClassTrib>{classe}</cClassTrib><gIBSCBS><vBC>{N(baseDaConta)}</vBC>"
            + $"<gIBSUF><pIBSUF>{N(ibsUf)}</pIBSUF>{Red(ibsUf)}<vIBSUF>{N(Valor(ibsUf))}</vIBSUF></gIBSUF>"
            + $"<gIBSMun><pIBSMun>{N(ibsMun)}</pIBSMun>{Red(ibsMun)}<vIBSMun>{N(Valor(ibsMun))}</vIBSMun></gIBSMun>"
            + $"<vIBS>{N(Valor(ibsUf) + Valor(ibsMun))}</vIBS>"
            + $"<gCBS><pCBS>{N(cbs)}</pCBS>{Red(cbs)}<vCBS>{N(valorCbs ?? Valor(cbs))}</vCBS></gCBS></gIBSCBS></IBSCBS>";
    }

    /// <summary>O grupo dos totais como um emissor certo o faria: a soma dos itens. Vazio quando nenhum traz a reforma.</summary>
    public static string Totais(string itens)
    {
        if (!itens.Contains("<IBSCBS>", StringComparison.Ordinal))
        {
            return "";
        }
        var lidos = XElement.Parse($"<x>{itens}</x>");
        decimal Soma(string grupo, string nome) => lidos.Descendants("gIBSCBS").Elements(grupo).Elements(nome).Sum(v => decimal.Parse(v.Value, CultureInfo.InvariantCulture));
        var vBase = lidos.Descendants("gIBSCBS").Elements("vBC").Sum(v => decimal.Parse(v.Value, CultureInfo.InvariantCulture));
        var ibs = lidos.Descendants("gIBSCBS").Elements("vIBS").Sum(v => decimal.Parse(v.Value, CultureInfo.InvariantCulture));
        return $"<IBSCBSTot><vBCIBSCBS>{N(vBase)}</vBCIBSCBS><gIBS><gIBSUF><vIBSUF>{N(Soma("gIBSUF", "vIBSUF"))}</vIBSUF></gIBSUF>"
            + $"<gIBSMun><vIBSMun>{N(Soma("gIBSMun", "vIBSMun"))}</vIBSMun></gIBSMun><vIBS>{N(ibs)}</vIBS></gIBS>"
            + $"<gCBS><vCBS>{N(Soma("gCBS", "vCBS"))}</vCBS></gCBS></IBSCBSTot>";
    }

    public static Stream Arquivo(string xml) => new MemoryStream(Encoding.UTF8.GetBytes(xml));
}
