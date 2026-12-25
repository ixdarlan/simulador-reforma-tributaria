using System.Text.RegularExpressions;
using Simulador.Motor;
using Simulador.Parametros;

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

    /// <summary>A página do programa e o documento falam dos mesmos pontos, na mesma ordem, e dizem o mesmo sobre quem decide.</summary>
    [Fact]
    public void Pontos_do_programa_sao_os_do_documento()
    {
        var documento = File.ReadAllText(Path.Combine(Repositorio.Raiz, "docs", "pontos-em-aberto.md"));
        var linhas = documento.Split('\n').Where(l => l.StartsWith("| **A", StringComparison.Ordinal)).Select(l => l.Split('|', StringSplitOptions.TrimEntries)).ToList();
        Assert.Equal(linhas.Select(c => (c[1].Trim('*'), c[^2])), PontoDaLei.Todos.Select(p => (p.Codigo, p.Decide)));
        Assert.Contains($"São **{PontoDaLei.Todos.Count} pontos**", documento);
        Assert.All(PontoDaLei.Todos, p => Assert.All([p.Duvida, p.EnquantoIsso, p.Decide], t => Assert.False(string.IsNullOrWhiteSpace(t))));
    }

    /// <summary>Todo ponto que a conta mede está na lista: a página nunca mostra um código sem explicação.</summary>
    [Fact]
    public void Todo_ponto_da_conta_esta_na_lista()
    {
        var medidos = new[] { Casos.Mercadoria(), Casos.Servico(), Casos.Peixe(), Casos.Internet(), Casos.Frete() }
            .SelectMany(op => Comparador.Comparar(op, new(), Casos.Tabelas).Abertos.Select(e => e.Ponto)).Distinct().ToList();
        Assert.True(medidos.Count >= 6);
        Assert.Subset(PontoDaLei.Todos.Select(p => p.Codigo).ToHashSet(), medidos.ToHashSet());
    }

    [GeneratedRegex("""\]\(([^)\s]+)\)|(?:src|srcset|href)=\x22([^\x22]+)\x22""")]
    private static partial Regex Ligacao();
}
