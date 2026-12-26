using System.Text.RegularExpressions;

namespace Simulador.Testes;

/// <summary>As regras da arquitetura que dá para conferir lendo o código-fonte.</summary>
public partial class RegrasDaCasa
{
    [Fact]
    public void Src_nao_tem_double_rede_nem_pacote_de_terceiros()
    {
        var src = Path.Combine(Repositorio.Raiz, "src");
        foreach (var arquivo in Fontes(src, "*.cs"))
        {
            var texto = File.ReadAllText(arquivo);
            Assert.False(texto.Contains("System.Net"), $"{arquivo} usa a rede");
            if (arquivo.Contains("Simulador.Motor") || arquivo.Contains("Simulador.Parametros") || arquivo.Contains("Simulador.Empresa") || arquivo.Contains("Simulador.Sped"))
            {
                Assert.False(PontoFlutuante().IsMatch(texto), $"{arquivo} usa ponto flutuante");
            }
        }
        foreach (var projeto in Fontes(src, "*.csproj"))
        {
            Assert.DoesNotContain("PackageReference", File.ReadAllText(projeto));
        }
    }

    private static IEnumerable<string> Fontes(string pasta, string filtro) =>
        Directory.EnumerateFiles(pasta, filtro, SearchOption.AllDirectories)
            .Where(a => !a.Split(Path.DirectorySeparatorChar).Any(p => p is "obj" or "bin"));

    [GeneratedRegex(@"\b(double|float|Double)\b|(?<!\.)\bSingle\b")]
    private static partial Regex PontoFlutuante();
}

internal static class Repositorio
{
    public static string Raiz { get; } = Achar();

    private static string Achar()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !File.Exists(Path.Combine(pasta.FullName, "SimuladorReforma.slnx")))
        {
            pasta = pasta.Parent;
        }
        return pasta?.FullName ?? throw new InvalidOperationException("Não achei a raiz do repositório.");
    }
}
