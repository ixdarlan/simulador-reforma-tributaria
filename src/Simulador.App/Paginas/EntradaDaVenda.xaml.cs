using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Simulador.App.Telas;
using Simulador.Parametros;

namespace Simulador.App.Paginas;

/// <summary>O formulário da venda.</summary>
public partial class EntradaDaVenda : UserControl
{
    private const double MenorLista = 120;

    private Window? _janela;

    public EntradaDaVenda()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            _janela = Window.GetWindow(this);
            _janela?.AddHandler(PreviewMouseDownEvent, (MouseButtonEventHandler)ClicouFora, handledEventsToo: true);
        };
        Unloaded += (_, _) => _janela?.RemoveHandler(PreviewMouseDownEvent, (MouseButtonEventHandler)ClicouFora);
    }

    private FormularioVM Venda => (FormularioVM)DataContext;

    private void VoltarIcms(object quem, RoutedEventArgs e) => Venda.VoltarAoPadraoDoEstado();

    private void TirarProduto(object quem, RoutedEventArgs e)
    {
        Venda.Produto = null;
        Busca.Focus();
    }

    private void AbrirDetalhes(object quem, RoutedEventArgs e)
    {
        if (Venda.Detalhes)
        {
            Venda.TirarDetalhes();
            return;
        }
        Venda.Detalhes = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => CampoFrete.Focus());
    }

    private void Identificar(object quem, RoutedEventArgs e)
    {
        var relatorio = Venda.Relatorio!;
        relatorio.Aberta = !relatorio.Aberta;
        if (relatorio.Aberta)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () => CampoCliente.Focus());
        }
    }

    // A lista dos achados fica logo abaixo do campo, por cima da página.
    private void Abriu(object quem, DependencyPropertyChangedEventArgs e) => PorNoLugar();

    private void Rolou(object quem, ScrollChangedEventArgs e) => PorNoLugar();

    private void PorNoLugar()
    {
        if (Flutua.IsVisible)
        {
            var canto = Busca.TranslatePoint(new(0, Busca.ActualHeight), this);
            var pagina = AoRedor();
            Flutua.Width = Math.Min((double)FindResource("LarguraDosAchados"), pagina.ActualWidth);
            Canvas.SetLeft(Flutua, Math.Min(canto.X, pagina.ActualWidth - Flutua.Width));
            Canvas.SetTop(Flutua, canto.Y + 4);
            Achados.MaxHeight = Math.Clamp(AteOFim(), MenorLista, (double)FindResource("AlturaDaLista"));
        }
    }

    // A lista pode passar da coluna, mas não da página.
    private FrameworkElement AoRedor()
    {
        DependencyObject acima = this;
        while (VisualTreeHelper.GetParent(acima) is { } outro)
        {
            acima = outro;
            if (acima is Grid { Name: "Partes" } partes)
            {
                return partes;
            }
        }
        return this;
    }

    // Com zoom, embaixo do campo sobra menos que a altura da lista. O respiro é o da borda dela.
    private double AteOFim()
    {
        const double respiro = 14;
        for (DependencyObject? acima = this; acima is not null; acima = VisualTreeHelper.GetParent(acima))
        {
            if (acima is ScrollViewer rolagem)
            {
                return rolagem.Padding.Top + rolagem.ViewportHeight - Busca.TranslatePoint(new(0, Busca.ActualHeight), rolagem).Y - respiro;
            }
        }
        return double.MaxValue;
    }

    internal bool NaLista(Visual visual) => visual == Flutua || Flutua.IsAncestorOf(visual);

    private void VoltouABusca(object quem, KeyboardFocusChangedEventArgs e) => Venda.BuscaAberta = true;

    private void SaiuDaBusca(object quem, KeyboardFocusChangedEventArgs e)
    {
        // Quando a página troca, o formulário já saiu da janela, e não há mais venda aqui.
        if (DataContext is FormularioVM venda && !NaBusca(e.NewFocus as DependencyObject))
        {
            venda.BuscaAberta = false;
        }
    }

    private void ClicouFora(object quem, MouseButtonEventArgs e)
    {
        if (Venda.BuscaAberta && !NaBusca(e.OriginalSource as DependencyObject))
        {
            Venda.BuscaAberta = false;
        }
    }

    private bool NaBusca(DependencyObject? onde) => onde is Visual visual && (visual == Busca || Busca.IsAncestorOf(visual) || NaLista(visual));

    private void TeclaNaBusca(object quem, KeyEventArgs e)
    {
        if (e.Key == Key.Down && Achados.Items.Count > 0)
        {
            Venda.BuscaAberta = true;
            UpdateLayout();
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
            // O primeiro Esc fecha a lista; o segundo apaga o que foi digitado.
            if (Venda.ListaAberta)
            {
                Venda.BuscaAberta = false;
            }
            else
            {
                Venda.TextoDaBusca = "";
            }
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
        else if (e.Key == Key.Escape)
        {
            Busca.Focus();
            Venda.BuscaAberta = false;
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
