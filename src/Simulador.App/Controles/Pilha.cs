using System.Windows;
using System.Windows.Controls;

namespace Simulador.App.Controles;

/// <summary>Um embaixo do outro, ou lado a lado, com o mesmo vão. O que está escondido ou vazio não deixa vão.</summary>
public sealed class Pilha : Panel
{
    public static readonly DependencyProperty VaoProperty = DependencyProperty.Register(
        nameof(Vao), typeof(double), typeof(Pilha), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty OrientationProperty = DependencyProperty.Register(
        nameof(Orientation), typeof(Orientation), typeof(Pilha), new FrameworkPropertyMetadata(Orientation.Vertical, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double Vao { get => (double)GetValue(VaoProperty); set => SetValue(VaoProperty, value); }

    public Orientation Orientation { get => (Orientation)GetValue(OrientationProperty); set => SetValue(OrientationProperty, value); }

    protected override bool HasLogicalOrientation => true;

    protected override Orientation LogicalOrientation => Orientation;

    private bool EmPe => Orientation == Orientation.Vertical;

    protected override Size MeasureOverride(Size availableSize)
    {
        var livre = EmPe ? new Size(availableSize.Width, double.PositiveInfinity) : new Size(double.PositiveInfinity, availableSize.Height);
        double comprimento = 0, largura = 0;
        foreach (UIElement filho in InternalChildren)
        {
            filho.Measure(livre);
            var (ao, lado) = EmPe ? (filho.DesiredSize.Height, filho.DesiredSize.Width) : (filho.DesiredSize.Width, filho.DesiredSize.Height);
            comprimento += ao > 0 && comprimento > 0 ? ao + Vao : ao;
            largura = Math.Max(largura, lado);
        }
        return EmPe ? new(largura, comprimento) : new(comprimento, largura);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double onde = 0;
        foreach (UIElement filho in InternalChildren)
        {
            var ao = EmPe ? filho.DesiredSize.Height : filho.DesiredSize.Width;
            filho.Arrange(EmPe ? new Rect(0, onde, finalSize.Width, ao) : new Rect(onde, 0, ao, finalSize.Height));
            onde += ao > 0 ? ao + Vao : 0;
        }
        return finalSize;
    }
}
