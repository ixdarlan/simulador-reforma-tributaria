using System.Text.RegularExpressions;

namespace Simulador.Testes;

public sealed partial class DocumentosTestes
{
    [Fact]
    public void Ligacoes_internas_dos_documentos_existem()
    {
        var raiz = Repositorio.Raiz;
        string[] documentos = [.. Directory.GetFiles(raiz, "*.md"), .. Directory.GetFiles(Path.Combine(raiz, "docs"), "*.md", SearchOption.AllDirectories)];
        Assert.True(documentos.Length > 10);
        var quebradas = new List<string>();
        foreach (var documento in documentos)
        {
            foreach (Match m in Ligacao().Matches(File.ReadAllText(documento)))
            {
                var alvo = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                if (alvo.Contains("://") || alvo.StartsWith('#') || alvo.StartsWith("mailto:"))
                {
                    continue;
                }
                var caminho = Path.Combine(Path.GetDirectoryName(documento)!, Uri.UnescapeDataString(alvo.Split('#')[0]));
                if (!File.Exists(caminho) && !Directory.Exists(caminho))
                {
                    quebradas.Add($"{Path.GetRelativePath(raiz, documento)} → {alvo}");
                }
            }
        }
        Assert.Empty(quebradas);
    }

    [GeneratedRegex("""\]\(([^)\s]+)\)|(?:src|srcset|href)=\x22([^\x22]+)\x22""")]
    private static partial Regex Ligacao();
}
