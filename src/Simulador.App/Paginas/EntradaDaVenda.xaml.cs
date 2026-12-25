using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Simulador.App.Telas;
using Simulador.Parametros;

namespace Simulador.App.Paginas;

/// <summary>O formulário da venda.</summary>
public partial class EntradaDaVenda : UserControl
{
    public EntradaDaVenda() => InitializeComponent();

    private FormularioVM Venda => (FormularioVM)DataContext;

    private void VoltarIcms(object quem, RoutedEventArgs e) => Venda.VoltarAoPadraoDoEstado();

    private void TirarProduto(object quem, RoutedEventArgs e)
    {
        Venda.Produto = null;
        Busca.Focus();
    }

    private void TeclaNaBusca(object quem, KeyEventArgs e)
    {
        if (e.Key == Key.Down && Achados.Items.Count > 0)
        {
            Achados.SelectedIndex = 0;
            (Achados.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && Achados.Items.Count > 0)
        {
            Escolher(Achados.Items[0]);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && Busca.Text.Length > 0)
        {
            Venda.TextoDaBusca = "";
            e.Handled = true;
        }
    }

    private void TeclaNoAchado(object quem, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space)
        {
            Escolher(Achados.SelectedItem);
            Busca.Focus();
            e.Handled = true;
        }
    }

    private void CliqueNoAchado(object quem, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(Achados, (DependencyObject)e.OriginalSource) is ListBoxItem item)
        {
            Escolher(item.DataContext);
        }
    }

    private void Escolher(object? achado)
    {
        if (achado is ProdutoEncontrado p)
        {
            Venda.Produto = p;
        }
    }
}
