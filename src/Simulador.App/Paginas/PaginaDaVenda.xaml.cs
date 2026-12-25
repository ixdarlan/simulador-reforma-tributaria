using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Simulador.App.Base;

namespace Simulador.App.Paginas;

/// <summary>Uma venda: o que ela é à esquerda, o que muda à direita. Com muito zoom, um embaixo do outro.</summary>
public partial class PaginaDaVenda : UserControl
{
    public PaginaDaVenda() => InitializeComponent();

    // Toda rolagem engole a roda do mouse, mesmo a que não tem para onde ir: a da página atende antes.
    private void Rodou(object quem, MouseWheelEventArgs e)
    {
        if (DaPagina(e.OriginalSource))
        {
            e.Handled = true;
            Rolagem.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
        }
    }

    private void Teclou(object quem, KeyEventArgs e)
    {
        if (e.Key is not (Key.PageUp or Key.PageDown) || Keyboard.Modifiers != ModifierKeys.None || !DaPagina(e.OriginalSource) || e.OriginalSource is ComboBox { IsDropDownOpen: true })
        {
            return;
        }
        e.Handled = true;
        if (e.Key == Key.PageUp)
        {
            Rolagem.PageUp();
        }
        else
        {
            Rolagem.PageDown();
        }
    }

    // A lista da busca e as que abrem em janela própria rolam sozinhas.
    private bool DaPagina(object onde)
    {
        while (onde is FrameworkContentElement trecho)
        {
            onde = trecho.Parent;
        }
        return Grade.GetEmpilhada(this) && onde is Visual visual && Rolagem.IsAncestorOf(visual) && !Entrada.NaLista(visual);
    }
}
