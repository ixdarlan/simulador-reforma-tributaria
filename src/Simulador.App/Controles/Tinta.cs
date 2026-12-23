using System.Windows;
using System.Windows.Media;
using Simulador.Relatorio;

namespace Simulador.App.Controles;

/// <summary>Pincéis e letras de quem desenha à mão, sempre do tema atual.</summary>
internal static class Tinta
{
    public static Brush Pincel(FrameworkElement quem, string nome) => (Brush)quem.FindResource(nome);

    /// <summary>Cheia para o que está na lei; hachurada a 45°, com 2 de traço e 4 de vão, para projeção.</summary>
    public static Brush DaCamada(FrameworkElement quem, Camada camada, bool hachurado)
    {
        var cor = Pincel(quem, camada.ToString());
        if (!hachurado)
        {
            return cor;
        }
        var desenho = new DrawingGroup();
        desenho.Children.Add(new GeometryDrawing(Pincel(quem, "Painel"), null, new RectangleGeometry(new(0, 0, 6, 6))));
        desenho.Children.Add(new GeometryDrawing(cor, null, new RectangleGeometry(new(0, 0, 2, 6))));
        return new DrawingBrush(desenho)
        {
            TileMode = TileMode.Tile,
            Viewport = new(0, 0, 6, 6),
            ViewportUnits = BrushMappingMode.Absolute,
            Transform = new RotateTransform(45),
        };
    }

    /// <summary>Um pedaço de barra. O preço líquido leva contorno, porque o cinza sozinho some no fundo.</summary>
    public static void Pedaco(DrawingContext dc, FrameworkElement quem, Camada camada, bool hachurado, Rect area)
    {
        var contorno = camada == Camada.PrecoLiquido ? new Pen(Pincel(quem, "Apoio"), 1) : hachurado ? new Pen(Pincel(quem, camada.ToString()), 1) : null;
        if (contorno is not null && area is { Width: > 1, Height: > 1 })
        {
            area.Inflate(-0.5, -0.5);
        }
        dc.DrawRectangle(DaCamada(quem, camada, hachurado), contorno, area);
    }

    public static FormattedText Texto(FrameworkElement quem, string texto, double corpo, string cor, bool forte = false) => new(
        texto,
        System.Globalization.CultureInfo.GetCultureInfo("pt-BR"),
        FlowDirection.LeftToRight,
        new Typeface((FontFamily)quem.FindResource("Letra"), FontStyles.Normal, forte ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
        corpo,
        Pincel(quem, cor),
        VisualTreeHelper.GetDpi(quem).PixelsPerDip);
}

/// <summary>O quadradinho da legenda.</summary>
public sealed class Amostra : FrameworkElement
{
    public Amostra()
    {
        (Width, Height) = (12, 12);
        Loaded += (_, _) => Base.Tema.Mudou += InvalidateVisual;
        Unloaded += (_, _) => Base.Tema.Mudou -= InvalidateVisual;
    }

    public Camada Camada { get; set; }

    public bool Hachurado { get; set; }

    protected override void OnRender(DrawingContext dc) => Tinta.Pedaco(dc, this, Camada, Hachurado, new(0, 0, Width, Height));
}
