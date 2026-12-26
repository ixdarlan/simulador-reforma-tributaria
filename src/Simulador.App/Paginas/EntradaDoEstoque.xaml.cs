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

    private void AbrirPlanilha(object quem, RoutedEventArgs e) => ((JanelaPrincipal)Window.GetWindow(this)!).AbrirPlanilha(Janela.Empresa.EstoqueDaPlanilha());

    private void Colar(object quem, RoutedEventArgs e) => ((JanelaPrincipal)Window.GetWindow(this)!).Colar(Janela.Empresa.EstoqueDaPlanilha());

    private void SoOTotal(object quem, RoutedEventArgs e)
    {
        Janela.Empresa.ApagarInventario();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => CampoEstoque.Focus());
    }
}
