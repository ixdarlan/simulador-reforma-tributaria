using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>Os produtos ou as compras da empresa, e o formulário do escolhido.</summary>
public partial class EntradaDosGrupos : UserControl
{
    public EntradaDosGrupos() => InitializeComponent();

    private GruposVM Grupos => (GruposVM)DataContext;

    private JanelaVM Janela => (JanelaVM)Window.GetWindow(this)!.DataContext;

    /// <summary>Quem acabou de adicionar um item dá o nome dele.</summary>
    internal void IrAoNome() => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
    {
        MostrarEscolhido();
        CampoNome.Focus();
    });

    private void Adicionar(object quem, RoutedEventArgs e)
    {
        Grupos.Adicionar();
        IrAoNome();
    }

    private void AbrirPlanilha(object quem, RoutedEventArgs e)
    {
        ((JanelaPrincipal)Window.GetWindow(this)!).AbrirPlanilha(Grupos.DaPlanilha());
        MostrarEscolhido();
    }

    private void Colar(object quem, RoutedEventArgs e)
    {
        ((JanelaPrincipal)Window.GetWindow(this)!).Colar(Grupos.DaPlanilha());
        MostrarEscolhido();
    }

    private void Tirar(object quem, RoutedEventArgs e)
    {
        Grupos.Tirar();
        // O botão que tinha o foco pode ter sumido.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => (Grupos.Vazia ? (UIElement)BotaoAdicionar : CampoNome).Focus());
    }

    private void TeclaNaLista(object quem, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && Grupos.TemEscolhido)
        {
            e.Handled = true;
            Grupos.Tirar();
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                MostrarEscolhido();
                ((UIElement?)Lista.ItemContainerGenerator.ContainerFromItem(Grupos.Escolhido) ?? BotaoAdicionar).Focus();
            });
        }
    }

    private void AbrirComoVenda(object quem, RoutedEventArgs e) => Janela.AbrirComoVenda(Grupos.Escolhido!);

    private void MostrarEscolhido()
    {
        if (Grupos.Escolhido is { } g)
        {
            Lista.ScrollIntoView(g);
            Lista.UpdateLayout();
        }
    }
}
