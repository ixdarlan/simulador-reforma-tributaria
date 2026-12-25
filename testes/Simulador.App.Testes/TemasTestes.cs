using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Xml.Linq;
using Simulador.App.Base;

namespace Simulador.App.Testes;

/// <summary>As regras do DESIGN.md que dá para conferir sem abrir a janela.</summary>
public sealed partial class TemasTestes
{
    private static readonly string[] Fundos = ["Fundo", "Painel", "Relevo", "Realce"];

    private static string App([CallerFilePath] string aqui = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(aqui)!, "..", "..", "src", "Simulador.App"));

    private static Dictionary<string, string> Cores(string tema) =>
        Cor().Matches(File.ReadAllText(Path.Combine(App(), "Temas", tema + ".xaml"))).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);

    [Theory]
    [InlineData("Claro")]
    [InlineData("Escuro")]
    public void Contraste_dos_temas(string tema)
    {
        var cores = Cores(tema);
        void Exigir(double minimo, string frente, string fundo)
        {
            var valor = Contraste(cores[frente], cores[fundo]);
            Assert.True(valor >= minimo, $"{frente} sobre {fundo}: {valor:0.00}, e o mínimo é {minimo}");
        }
        foreach (var fundo in Fundos)
        {
            foreach (var texto in new[] { "Texto", "Apoio", "Erro" })
            {
                Exigir(4.5, texto, fundo);
            }
        }
        // Dado nunca fica sobre Realce: a coluna acesa usa Relevo.
        foreach (var fundo in Fundos.Except(["Realce"]))
        {
            foreach (var marca in new[] { "Borda", "ImpostosDeHoje", "Cbs", "Ibs", "Seletivo", "Certo", "Atencao" })
            {
                Exigir(3, marca, fundo);
            }
        }
        Exigir(4.5, "TextoNoAcento", "Acento");
        Exigir(4.5, "TextoNoAcento", "AcentoMouse");
        Exigir(4.5, "TextoNoPrincipal", "Principal");
        Exigir(4.5, "Texto", "AvisoFundo");
        Exigir(4.5, "Apoio", "AvisoFundo");
        Exigir(3, "Acento", "AvisoFundo");
    }

    [Fact]
    public void Os_dois_temas_tem_as_mesmas_chaves()
    {
        var (claro, escuro) = (Cores("Claro"), Cores("Escuro"));
        Assert.Equal(claro.Keys.Order(), escuro.Keys.Order());
        Assert.Equal(24, claro.Count);
    }

    [Fact]
    public void Alto_contraste_cobre_todas_as_chaves()
    {
        var cores = Tema.AltoContraste();
        Color De(string chave) => ((SolidColorBrush)cores[chave]).Color;
        Assert.Equal(Cores("Claro").Keys.Append("Sombra").Order(), cores.Keys.Cast<string>().Order());
        Assert.All(new[] { "Fundo", "Painel", "Relevo", "Realce", "AvisoFundo" }, c => Assert.Equal(SystemColors.WindowColor, De(c)));
        Assert.All(new[] { "Texto", "Apoio", "Fio", "Borda", "Erro", "ImpostosDeHoje" }, c => Assert.Equal(SystemColors.WindowTextColor, De(c)));
        Assert.Equal((SystemColors.HighlightColor, SystemColors.HotTrackColor), (De("Cbs"), De("Ibs")));
        Assert.Equal((SystemColors.GrayTextColor, SystemColors.GrayTextColor), (De("Seletivo"), De("PrecoLiquido")));
        Assert.Equal((SystemColors.HighlightColor, SystemColors.HighlightTextColor), (De("Acento"), De("TextoNoAcento")));
    }

    /// <summary>O Windows guarda a cor como azul, verde e vermelho. Trocada, a barra de título ficaria azulada.</summary>
    [Fact]
    public void Cor_da_barra_de_titulo_vai_na_ordem_do_Windows() => Assert.Equal(0x563412, BarraDeTitulo.ParaOWindows(Color.FromRgb(0x12, 0x34, 0x56)));

    /// <summary>Com o mesmo nome, o estilo venceria a cor, e quem se pinta com ela derrubaria a janela.</summary>
    [Fact]
    public void Nenhum_estilo_tem_o_nome_de_uma_cor()
    {
        var estilos = new[] { "Medidas", "Estilos", "Modelos" }.SelectMany(a => Chave().Matches(File.ReadAllText(Path.Combine(App(), "Temas", a + ".xaml")))).Select(m => m.Groups[1].Value);
        Assert.Empty(estilos.Intersect(Cores("Claro").Keys.Append("Sombra")));
    }

    /// <summary>Cor, letra, canto, espaço e tamanho só pelo nome. Assim, mudar uma regra é mudar uma linha.</summary>
    [Fact]
    public void Xaml_fora_de_Temas_nao_tem_cor_nem_medida_solta()
    {
        var soltas = new List<string>();
        foreach (var arquivo in Directory.EnumerateFiles(App(), "*.xaml", SearchOption.AllDirectories)
            .Where(a => !a.Split(Path.DirectorySeparatorChar).Any(p => p is "obj" or "bin" or "Temas")))
        {
            foreach (var elemento in XDocument.Load(arquivo).Descendants())
            {
                // O tamanho da janela é dela, e não de um tema.
                var janela = elemento.Name.LocalName is "Window" or "JanelaPequena";
                var valores = elemento.Attributes().Select(a => (Nome: a.Name.LocalName.Split('.')[^1], a.Value));
                if (elemento.Name.LocalName == "Setter")
                {
                    valores = [((string?)elemento.Attribute("Property") ?? "", (string?)elemento.Attribute("Value") ?? "")];
                }
                soltas.AddRange(valores.Where(v => !(janela && v.Nome.EndsWith("Width") | v.Nome.EndsWith("Height")) && Solta(v.Nome, v.Value))
                    .Select(v => $"{Path.GetFileName(arquivo)}: {elemento.Name.LocalName} {v.Nome}=\"{v.Value}\""));
            }
        }
        Assert.True(soltas.Count == 0, $"{soltas.Count} medidas soltas:\n{string.Join('\n', soltas)}");
    }

    private static bool Solta(string nome, string valor) =>
        !valor.StartsWith('{') && (Medida().IsMatch(nome) ? !SemMedida().IsMatch(valor) : Pintura().IsMatch(nome) && valor != "Transparent");

    [GeneratedRegex("^(Margin|Padding|Vao|FontSize|LineHeight|FontFamily|CornerRadius|RadiusX|RadiusY|BorderThickness|StrokeThickness|(Min|Max)?(Width|Height))$")]
    private static partial Regex Medida();

    /// <summary>"Auto", zero e a divisão do que sobra ("*" ou "2*") não são medida.</summary>
    [GeneratedRegex(@"^(Auto|0|[\d.]*\*)$")]
    private static partial Regex SemMedida();

    [GeneratedRegex("^(Foreground|Background|BorderBrush|Fill|Stroke|Color|CaretBrush)$")]
    private static partial Regex Pintura();

    [GeneratedRegex("x:Key=\"(\\w+)\" Color=\"#(\\w{6})\"")]
    private static partial Regex Cor();

    [GeneratedRegex("x:Key=\"(\\w+)\"")]
    private static partial Regex Chave();

    private static double Contraste(string a, string b)
    {
        static double Luz(string hex)
        {
            double Canal(int i)
            {
                var v = int.Parse(hex.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
                return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Canal(0) + 0.7152 * Canal(2) + 0.0722 * Canal(4);
        }
        var (x, y) = (Luz(a), Luz(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }
}
