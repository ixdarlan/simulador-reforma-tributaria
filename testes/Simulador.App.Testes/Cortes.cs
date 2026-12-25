using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Simulador.App.Controles;

namespace Simulador.App.Testes;

/// <summary>Procura texto cortado, encoberto ou fora do alcance da rolagem, como a pessoa veria.</summary>
internal static class Cortes
{
    private const double Folga = 1;

    /// <summary>O que não dá para ler: cada texto e o motivo. Vazio quando está tudo certo.</summary>
    public static List<string> Em(FrameworkElement raiz)
    {
        var textos = Palco.Dentro<TextBlock>(raiz).Where(t => t.IsVisible && ResultadoTestes.Escrito(t).Trim().Length > 0 && !Apagado(t, raiz)).ToList();
        var problemas = textos.Select(t => (Texto: t, Motivo: Motivo(t, raiz))).Where(p => p.Motivo is not null).Select(p => $"{ResultadoTestes.Escrito(p.Texto)}: {p.Motivo}").ToList();
        var lugares = textos.Where(t => !EmTabela(t)).Select(t => (Texto: t, Onde: Visivel(t, raiz), Camada: Camada(t, raiz))).Where(t => !t.Onde.IsEmpty).ToList();
        for (var i = 0; i < lugares.Count; i++)
        {
            foreach (var outro in lugares.Skip(i + 1).Where(o => o.Camada == lugares[i].Camada && !o.Texto.IsAncestorOf(lugares[i].Texto) && !lugares[i].Texto.IsAncestorOf(o.Texto)))
            {
                var junto = Rect.Intersect(lugares[i].Onde, outro.Onde);
                if (!junto.IsEmpty && junto.Width > 2 && junto.Height > 2)
                {
                    problemas.Add($"{ResultadoTestes.Escrito(lugares[i].Texto)}: em cima de \"{ResultadoTestes.Escrito(outro.Texto)}\"");
                }
            }
        }
        return problemas;
    }

    private static bool Apagado(DependencyObject quem, DependencyObject raiz) => Acima(quem, raiz).Prepend(quem).OfType<UIElement>().Any(e => e.Opacity == 0);

    private static bool EmTabela(DependencyObject quem) => Acima(quem, null).Any(e => e is TabelaNaTela);

    // O que flutua por cima da página cobre de propósito.
    private static DependencyObject? Camada(DependencyObject quem, DependencyObject raiz) => Acima(quem, raiz).FirstOrDefault(e => e is IrPara or ContentControl { Name: "Flutua" });

    private static IEnumerable<DependencyObject> Acima(DependencyObject quem, DependencyObject? raiz)
    {
        for (var e = VisualTreeHelper.GetParent(quem); e is not null; e = VisualTreeHelper.GetParent(e))
        {
            yield return e;
            if (ReferenceEquals(e, raiz))
            {
                yield break;
            }
        }
    }

    private static string? Motivo(TextBlock t, FrameworkElement raiz)
    {
        if (LayoutInformation.GetLayoutClip(t) is { } corte && !Contem(corte.Bounds, new(t.RenderSize)))
        {
            return "não coube, e foi cortado";
        }
        if (t.TextTrimming != TextTrimming.None && t.TextWrapping == TextWrapping.NoWrap && Natural(t) > t.ActualWidth + Folga && !Acima(t, raiz).Prepend(t).OfType<FrameworkElement>().Any(e => e.ToolTip is not null))
        {
            return "terminou em reticências, sem dica com o texto inteiro";
        }
        var onde = new Rect(t.RenderSize);
        Visual aqui = t;
        foreach (var acima in Acima(t, raiz).OfType<Visual>())
        {
            onde = aqui.TransformToAncestor(acima).TransformBounds(onde);
            aqui = acima;
            if (acima is ScrollContentPresenter { TemplatedParent: ScrollViewer rolagem } visor)
            {
                // Rolando se chega lá: daqui para cima, o que conta é o lugar da rolagem.
                var (deitada, emPe) = (rolagem.ScrollableWidth > 0, rolagem.ScrollableHeight > 0);
                if ((!deitada && (onde.Left < -Folga || onde.Right > visor.ActualWidth + Folga)) || (!emPe && (onde.Top < -Folga || onde.Bottom > visor.ActualHeight + Folga)))
                {
                    return "passa de uma rolagem que não rola";
                }
                onde = new(new Size(deitada ? visor.ActualWidth : 0, emPe ? visor.ActualHeight : 0));
            }
            else if (acima is FrameworkElement elemento && Corte(elemento) is { } area && !Contem(area, onde))
            {
                return $"passa de {elemento.GetType().Name} {elemento.Name}".TrimEnd();
            }
        }
        return Contem(new(raiz.RenderSize), onde) ? null : "passa da janela";
    }

    private static Rect? Corte(FrameworkElement e) =>
        e.ClipToBounds ? new Rect(e.RenderSize) : LayoutInformation.GetLayoutClip(e)?.Bounds ?? e.Clip?.Bounds;

    private static bool Contem(Rect fora, Rect dentro) =>
        dentro.Left >= fora.Left - Folga && dentro.Top >= fora.Top - Folga && dentro.Right <= fora.Right + Folga && dentro.Bottom <= fora.Bottom + Folga;

    private static double Natural(TextBlock t)
    {
        var medida = new TextBlock { Text = ResultadoTestes.Escrito(t), FontFamily = t.FontFamily, FontSize = t.FontSize, FontWeight = t.FontWeight };
        TextOptions.SetTextFormattingMode(medida, TextOptions.GetTextFormattingMode(t));
        medida.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
        return medida.DesiredSize.Width;
    }

    /// <summary>A parte do texto que aparece agora, na janela. O que a rolagem escondeu não conta.</summary>
    private static Rect Visivel(TextBlock t, FrameworkElement raiz)
    {
        var onde = new Rect(t.RenderSize);
        Visual aqui = t;
        foreach (var acima in Acima(t, raiz).OfType<Visual>())
        {
            onde = aqui.TransformToAncestor(acima).TransformBounds(onde);
            aqui = acima;
            if (acima is ScrollContentPresenter visor)
            {
                onde.Intersect(new Rect(visor.RenderSize));
            }
            if (onde.IsEmpty)
            {
                return onde;
            }
        }
        return onde;
    }
}
