using System.Windows;
using System.Windows.Media;
using Simulador.Motor;

namespace Simulador.App.Controles;

/// <summary>
/// De onde o número vem: cheio é lei, vazado é projeção, e o resto fica no meio.
/// São as formas dos pontos do gráfico. Sempre com a palavra ao lado.
/// </summary>
public sealed class Marca : FrameworkElement
{
    public static readonly DependencyProperty SituacaoProperty = DependencyProperty.Register(
        nameof(Situacao), typeof(Situacao), typeof(Marca), new FrameworkPropertyMetadata(Situacao.Oficial, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Geometry Lapis = Geometry.Parse("M2.5,13.5 L3.3,10.3 L10.7,2.9 L13.1,5.3 L5.7,12.7 Z");

    public Marca()
    {
        (Width, Height) = (12, 12);
        Loaded += (_, _) => Base.Tema.Mudou += InvalidateVisual;
        Unloaded += (_, _) => Base.Tema.Mudou -= InvalidateVisual;
    }

    public Situacao Situacao { get => (Situacao)GetValue(SituacaoProperty); set => SetValue(SituacaoProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        var tinta = Tinta.Pincel(this, "Texto");
        var pixel = 1 / VisualTreeHelper.GetDpi(this).DpiScaleX;
        double Encaixar(double valor) => Math.Round(valor / pixel) * pixel;
        var (borda, lado, fio) = (Encaixar(2), Encaixar(8), Math.Max(pixel, Encaixar(1)));
        var caneta = new Pen(tinta, fio);
        var contorno = new Rect(borda + fio / 2, borda + fio / 2, lado - fio, lado - fio);
        switch (Situacao)
        {
            case Situacao.Oficial:
                dc.DrawRectangle(tinta, null, new(borda, borda, lado, lado));
                break;
            case Situacao.Projecao:
                dc.DrawRectangle(null, caneta, contorno);
                break;
            case Situacao.Interpretacao:
                dc.DrawRectangle(null, caneta, contorno);
                dc.DrawGeometry(tinta, null, Figura(new(borda, borda), new(borda + lado, borda), new(borda, borda + lado)));
                break;
            case Situacao.EmDisputa:
                dc.DrawGeometry(null, new(tinta, 1), Figura(new(6, 1.5), new(10.5, 6), new(6, 10.5), new(1.5, 6)));
                dc.DrawGeometry(tinta, null, Figura(new(6, 1.5), new(10.5, 6), new(6, 10.5)));
                break;
            default:
                dc.PushTransform(new ScaleTransform(0.75, 0.75));
                dc.DrawGeometry(null, new(tinta, 1.7), Lapis);
                dc.Pop();
                break;
        }
    }

    private static StreamGeometry Figura(params Point[] pontos)
    {
        var figura = new StreamGeometry();
        using (var g = figura.Open())
        {
            g.BeginFigure(pontos[0], isFilled: true, isClosed: true);
            g.PolyLineTo(pontos[1..], isStroked: true, isSmoothJoin: false);
        }
        figura.Freeze();
        return figura;
    }
}
