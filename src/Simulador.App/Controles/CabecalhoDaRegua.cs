using System.Windows;
using System.Windows.Controls;

namespace Simulador.App.Controles;

/// <summary>O título à esquerda, a legenda à direita e, entre os dois, quanto vale cada ponto: ele some quando não cabe inteiro.</summary>
public sealed class CabecalhoDaRegua : Panel
{
    private const double Respiro = 16;

    protected override Size MeasureOverride(Size disponivel)
    {
        foreach (UIElement filho in InternalChildren)
        {
            filho.Measure(new(double.PositiveInfinity, disponivel.Height));
        }
        var filhos = InternalChildren.Cast<UIElement>().ToList();
        return new(double.IsInfinity(disponivel.Width) ? filhos.Sum(f => f.DesiredSize.Width) : disponivel.Width, filhos.Max(f => f.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (titulo, ponto, legenda) = (InternalChildren[0], InternalChildren[1], InternalChildren[2]);
        var (a, b, c) = (titulo.DesiredSize.Width, ponto.DesiredSize.Width, legenda.DesiredSize.Width);
        titulo.Arrange(new(0, 0, a, final.Height));
        ponto.Arrange(new(a, 0, b, final.Height));
        ponto.Opacity = a + b + Respiro + c <= final.Width ? 1 : 0;
        legenda.Arrange(new(Math.Max(0, final.Width - c), 0, c, final.Height));
        return final;
    }
}
