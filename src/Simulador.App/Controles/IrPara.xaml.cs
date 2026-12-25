using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Telas;

namespace Simulador.App.Controles;

/// <summary>A caixa do Ctrl+K, por cima da janela. O foco anda de verdade pela lista, para o leitor de tela dizer cada linha.</summary>
public partial class IrPara : UserControl
{
    public IrPara()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                Movimento.Entrar(Painel);
            }
        };
    }

    private IrParaVM Busca => (IrParaVM)DataContext;

    private void Teclou(object quem, KeyEventArgs e)
    {
        var naLista = Lista.IsAncestorOf((DependencyObject)e.OriginalSource);
        switch (e.Key)
        {
            case Key.Enter:
            case Key.Space when naLista:
                Escolher(Lista.SelectedItem);
                break;
            case Key.Down:
                Andar(1);
                break;
            case Key.Up when naLista && Lista.SelectedIndex > 0:
                Andar(-1);
                break;
            case Key.Up or Key.Back when naLista:
                VoltarACaixa();
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    // Quem digita com o foco na lista continua a escrever na caixa.
    private void Digitou(object quem, TextCompositionEventArgs e)
    {
        if (Lista.IsAncestorOf((DependencyObject)e.OriginalSource) && e.Text.Length > 0 && !char.IsControl(e.Text[0]))
        {
            Busca.Texto += e.Text;
            VoltarACaixa();
            e.Handled = true;
        }
    }

    private void VoltarACaixa()
    {
        Caixa.Focus();
        Caixa.CaretIndex = Caixa.Text.Length;
    }

    private void Andar(int passo)
    {
        if (Lista.Items.Count > 0)
        {
            // Depois da última linha não há outra: a lista ignora o pedido, e o foco fica.
            Lista.SelectedIndex += passo;
            (Lista.ItemContainerGenerator.ContainerFromIndex(Lista.SelectedIndex) as ListBoxItem)?.Focus();
        }
    }

    private void Clicou(object quem, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(Lista, (DependencyObject)e.OriginalSource) is ListBoxItem item)
        {
            Escolher(item.DataContext);
        }
    }

    private void ClicouFora(object quem, MouseButtonEventArgs e)
    {
        if (ReferenceEquals(quem, e.OriginalSource))
        {
            Busca.Aberto = false;
        }
    }

    // Primeiro o foco volta para quem abriu; depois o destino leva para onde quiser.
    private void Escolher(object? linha)
    {
        if (linha is Destino destino)
        {
            Busca.Aberto = false;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, destino.Ir);
        }
    }
}
