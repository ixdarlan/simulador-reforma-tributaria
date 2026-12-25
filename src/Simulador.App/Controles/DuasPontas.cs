using System.Windows;
using System.Windows.Controls;

namespace Simulador.App.Controles;

/// <summary>O primeiro à esquerda e o segundo à direita, na mesma linha. Quando não cabem os dois, o segundo desce.</summary>
public sealed class DuasPontas : Panel
{
    private const double Respiro = 12;

    public static readonly DependencyProperty AlturaDaLinhaProperty = DependencyProperty.Register(
        nameof(AlturaDaLinha), typeof(double), typeof(DuasPontas), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double AlturaDaLinha { get => (double)GetValue(AlturaDaLinhaProperty); set => SetValue(AlturaDaLinhaProperty, value); }

    protected override Size MeasureOverride(Size disponivel)
    {
        foreach (UIElement filho in InternalChildren)
        {
            filho.Measure(new(disponivel.Width, double.PositiveInfinity));
        }
        var linhas = Cabem(disponivel.Width) ? 1 : 2;
        return new(double.IsInfinity(disponivel.Width) ? Soma : disponivel.Width, linhas * AlturaDaLinha);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (primeiro, segundo) = (InternalChildren[0], InternalChildren[1]);
        primeiro.Arrange(new(0, 0, primeiro.DesiredSize.Width, AlturaDaLinha));
        var largura = segundo.DesiredSize.Width;
        segundo.Arrange(Cabem(final.Width) ? new(final.Width - largura, 0, largura, AlturaDaLinha) : new(0, AlturaDaLinha, largura, AlturaDaLinha));
        return final;
    }

    private double Soma => InternalChildren[0].DesiredSize.Width + InternalChildren[1].DesiredSize.Width;

    private bool Cabem(double largura) => InternalChildren[1].DesiredSize.Width == 0 || Soma + Respiro <= largura;
}
