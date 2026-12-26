using System.IO;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace Simulador.Testes.Planilha;

/// <summary>Monta um .xlsx à mão, com só o que o teste pede: assim cada armadilha do formato vira um caso.</summary>
internal sealed class Xlsx
{
    private const string Principal = "http://schemas.openxmlformats.org/spreadsheetml/2006/main", Ligacao = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private readonly List<(string Nome, string Estado, string Linhas, string Depois)> _abas = [];
    private readonly Dictionary<string, string> _partes = [];

    public string Textos { get; init; } = "";

    /// <summary>0 comum, 1 porcentagem, 2 data, 3 data com formato próprio, 4 dinheiro com R$ entre aspas.</summary>
    public string Estilos { get; init; } =
        "<numFmts count=\"2\"><numFmt numFmtId=\"164\" formatCode=\"mmm/yyyy\"/><numFmt numFmtId=\"165\" formatCode=\"&quot;R$ de dia&quot;\\ #,##0.00;[Red]0\"/></numFmts><cellStyleXfs><xf numFmtId=\"14\"/></cellStyleXfs>"
        + "<cellXfs><xf numFmtId=\"0\"/><xf numFmtId=\"10\"/><xf numFmtId=\"14\"/><xf numFmtId=\"164\"/><xf numFmtId=\"165\"/></cellXfs>";

    public string PropriedadesDaPasta { get; init; } = "";

    public string Pasta { get; init; } = "xl/workbook.xml";

    public Xlsx Aba(string linhas, string nome = "Plan1", string estado = "visible", string depois = "")
    {
        _abas.Add((nome, estado, linhas, depois));
        return this;
    }

    public Xlsx Parte(string nome, string conteudo)
    {
        _partes[nome] = conteudo;
        return this;
    }

    /// <summary>Uma linha com textos e números, como o Excel grava. O vazio não vira célula.</summary>
    public static string Linha(int numero, params object?[] celulas) => $"<row r=\"{numero}\">{string.Concat(celulas.Select((c, i) => c switch
    {
        null => "",
        string s => $"<c r=\"{(char)('A' + i)}{numero}\" t=\"inlineStr\"><is><t>{SecurityElement.Escape(s)}</t></is></c>",
        _ => FormattableString.Invariant($"<c r=\"{(char)('A' + i)}{numero}\"><v>{c}</v></c>"),
    }))}</row>";

    public MemoryStream Gravar()
    {
        var memoria = new MemoryStream();
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Por(string nome, string texto)
            {
                using var parte = new StreamWriter(zip.CreateEntry(nome).Open(), new UTF8Encoding(false));
                parte.Write(texto);
            }
            Por("[Content_Types].xml", "<Types/>");
            Por("_rels/.rels", $"<Relationships><Relationship Id=\"rId1\" Type=\"{Ligacao}/officeDocument\" Target=\"{Pasta}\"/></Relationships>");
            Por(Pasta, $"<workbook xmlns=\"{Principal}\" xmlns:r=\"{Ligacao}\">{PropriedadesDaPasta}<sheets>{string.Concat(_abas.Select((a, i) => $"<sheet name=\"{a.Nome}\" sheetId=\"{i + 1}\" state=\"{a.Estado}\" r:id=\"rId{i + 1}\"/>"))}</sheets></workbook>");
            Por("xl/_rels/workbook.xml.rels", $"<Relationships>{string.Concat(_abas.Select((_, i) => $"<Relationship Id=\"rId{i + 1}\" Type=\"{Ligacao}/worksheet\" Target=\"{(i % 2 == 0 ? "" : "/xl/")}worksheets/sheet{i + 1}.xml\"/>"))}</Relationships>");
            Por("xl/sharedStrings.xml", $"<sst xmlns=\"{Principal}\">{Textos}</sst>");
            Por("xl/styles.xml", $"<styleSheet xmlns=\"{Principal}\">{Estilos}</styleSheet>");
            for (var i = 0; i < _abas.Count; i++)
            {
                Por($"xl/worksheets/sheet{i + 1}.xml", $"<worksheet xmlns=\"{Principal}\"><sheetData>{_abas[i].Linhas}</sheetData>{_abas[i].Depois}</worksheet>");
            }
            foreach (var (nome, texto) in _partes)
            {
                Por(nome, texto);
            }
        }
        memoria.Position = 0;
        return memoria;
    }
}
