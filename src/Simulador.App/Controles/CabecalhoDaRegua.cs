using System.Windows;
using System.Windows.Controls;

namespace Simulador.App.Controles;

/// <summary>O título à esquerda, a legenda à direita e, entre os dois, quanto vale cada ponto: a frase, a forma curta ou nada, o que couber. Quando nem o título e a legenda cabem juntos, ela desce.</summary>
public sealed class CabecalhoDaRegua : Panel
{
    private const double Respiro = 16, EntreAsLinhas = 6;

    protected override Size MeasureOverride(Size disponivel)
    {
        foreach (UIElement filho in InternalChildren)
        {
            filho.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
        }
        var filhos = InternalChildren.Cast<UIElement>().ToList();
        var legenda = Desce(disponivel.Width) ? InternalChildren[^1].DesiredSize.Height + EntreAsLinhas : 0;
        return new(double.IsInfinity(disponivel.Width) ? filhos.Sum(f => f.DesiredSize.Width) : disponivel.Width, MinHeight + legenda);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (titulo, legenda) = (InternalChildren[0], InternalChildren[^1]);
        var desce = Desce(final.Width);
        var altura = desce ? MinHeight : final.Height;
        var (a, c) = (titulo.DesiredSize.Width, legenda.DesiredSize.Width);
        titulo.Arrange(new(0, 0, a, altura));
        var achou = false;
        for (var i = 1; i < InternalChildren.Count - 1; i++)
        {
            var ponto = InternalChildren[i];
            var b = ponto.DesiredSize.Width;
            var cabe = !achou && a + b + (desce ? 0 : Respiro + c) <= final.Width;
            ponto.Arrange(new(a, 0, b, altura));
            ponto.Opacity = cabe ? 1 : 0;
            achou |= cabe;
        }
        legenda.Arrange(desce ? new(0, altura, c, legenda.DesiredSize.Height) : new(Math.Max(0, final.Width - c), 0, c, altura));
        return final;
    }

    private bool Desce(double largura) => InternalChildren[^1].DesiredSize.Width is > 0 and var c && InternalChildren[0].DesiredSize.Width + Respiro + c > largura;
}
