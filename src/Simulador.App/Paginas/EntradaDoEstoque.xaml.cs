using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>O estoque de abertura, pelo total ou item por item, e as máquinas.</summary>
public partial class EntradaDoEstoque : UserControl
{
    public EntradaDoEstoque() => InitializeComponent();

    private JanelaVM Janela => (JanelaVM)Window.GetWindow(this)!.DataContext;

    private void Colar(object quem, RoutedEventArgs e)
    {
        string texto;
        try
        {
            texto = Clipboard.GetText();
        }
        catch (COMException)
        {
            Janela.Arquivo.Recado = "Outro programa está usando a área de transferência. Tente de novo.";
            return;
        }
        var recado = Janela.Empresa.ColarEstoque(texto);
        // A conta refeita apaga o recado: primeiro ela.
        Janela.Empresa.EmDia();
        Janela.Arquivo.Recado = recado;
    }

    private void SoOTotal(object quem, RoutedEventArgs e)
    {
        Janela.Empresa.ApagarInventario();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => CampoEstoque.Focus());
    }
}
