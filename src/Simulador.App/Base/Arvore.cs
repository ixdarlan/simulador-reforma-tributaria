using System.Windows;
using System.Windows.Media;

namespace Simulador.App.Base;

internal static class Arvore
{
    /// <summary>Tudo daquele tipo que está desenhado dentro, na ordem da tela.</summary>
    public static IEnumerable<T> Dentro<T>(this DependencyObject raiz)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(raiz); i++)
        {
            var filho = VisualTreeHelper.GetChild(raiz, i);
            if (filho is T achado)
            {
                yield return achado;
            }
            foreach (var neto in filho.Dentro<T>())
            {
                yield return neto;
            }
        }
    }
}
