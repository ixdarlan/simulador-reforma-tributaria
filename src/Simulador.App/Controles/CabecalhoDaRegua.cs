using System.Windows;
using System.Windows.Controls;

namespace Simulador.App.Controles;

/// <summary>O título à esquerda, a legenda à direita e, entre os dois, quanto vale cada ponto: a frase, a forma curta ou nada, o que couber.</summary>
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
        var (titulo, legenda) = (InternalChildren[0], InternalChildren[^1]);
        var (a, c) = (titulo.DesiredSize.Width, legenda.DesiredSize.Width);
        titulo.Arrange(new(0, 0, a, final.Height));
        var achou = false;
        for (var i = 1; i < InternalChildren.Count - 1; i++)
        {
            var ponto = InternalChildren[i];
            var b = ponto.DesiredSize.Width;
            var cabe = !achou && a + b + Respiro + c <= final.Width;
            ponto.Arrange(new(a, 0, b, final.Height));
            ponto.Opacity = cabe ? 1 : 0;
            achou |= cabe;
        }
        legenda.Arrange(new(Math.Max(0, final.Width - c), 0, c, final.Height));
        return final;
    }
}
