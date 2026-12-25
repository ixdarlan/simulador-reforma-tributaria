using System.Windows;
using System.Windows.Media;

namespace Simulador.App.Controles;

/// <summary>Pincéis e letras de quem desenha à mão, sempre do tema atual.</summary>
internal static class Tinta
{
    public static Brush Pincel(FrameworkElement quem, string nome) => (Brush)quem.FindResource(nome);

    public static FormattedText Texto(FrameworkElement quem, string texto, double corpo, string cor, bool forte = false) => new(
        texto,
        System.Globalization.CultureInfo.GetCultureInfo("pt-BR"),
        FlowDirection.LeftToRight,
        new Typeface((FontFamily)quem.FindResource("Letra"), FontStyles.Normal, forte ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
        corpo,
        Pincel(quem, cor),
        VisualTreeHelper.GetDpi(quem).PixelsPerDip);
}

/// <summary>O quadradinho da legenda: cheio, ou vazado como os pontos de projeção.</summary>
public sealed class Amostra : FrameworkElement
{
    public static readonly DependencyProperty CorProperty = DependencyProperty.Register(
        nameof(Cor), typeof(string), typeof(Amostra), new FrameworkPropertyMetadata("Apoio", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty VazadoProperty = DependencyProperty.Register(
        nameof(Vazado), typeof(bool), typeof(Amostra), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public Amostra()
    {
        (Width, Height) = (8, 8);
        Loaded += (_, _) => Base.Tema.Mudou += InvalidateVisual;
        Unloaded += (_, _) => Base.Tema.Mudou -= InvalidateVisual;
    }

    /// <summary>O nome da cor no tema.</summary>
    public string Cor { get => (string)GetValue(CorProperty); set => SetValue(CorProperty, value); }

    public bool Vazado { get => (bool)GetValue(VazadoProperty); set => SetValue(VazadoProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        var area = new Rect(0, 0, Width, Height);
        if (Vazado)
        {
            area.Inflate(-0.5, -0.5);
        }
        var cor = Tinta.Pincel(this, Cor);
        dc.DrawRectangle(Vazado ? null : cor, Vazado ? new Pen(cor, 1) : null, area);
    }
}
