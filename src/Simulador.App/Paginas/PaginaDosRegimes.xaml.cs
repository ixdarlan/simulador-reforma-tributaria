using System.Windows;
using System.Windows.Controls;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>Os quatro regimes, período a período.</summary>
public partial class PaginaDosRegimes : UserControl
{
    public PaginaDosRegimes() => InitializeComponent();

    private void UsarSugestao(object quem, RoutedEventArgs e) => ((RegimesVM)DataContext).UsarSugestao();
}
