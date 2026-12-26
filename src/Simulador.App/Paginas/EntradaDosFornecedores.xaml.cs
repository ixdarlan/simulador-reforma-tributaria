using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>Quem compra e as propostas, de duas a quatro.</summary>
public partial class EntradaDosFornecedores : UserControl
{
    public EntradaDosFornecedores() => InitializeComponent();

    private FornecedoresVM Compra => (FornecedoresVM)DataContext;

    private void Adicionar(object quem, RoutedEventArgs e)
    {
        Compra.Adicionar();
        IrA(Compra.Propostas.Count - 1);
    }

    private void Tirar(object quem, RoutedEventArgs e)
    {
        var proposta = (PropostaVM)((FrameworkElement)quem).DataContext;
        var lugar = Compra.Propostas.IndexOf(proposta);
        Compra.Tirar(proposta);
        // O botão que tinha o foco sumiu junto.
        IrA(Math.Min(lugar, Compra.Propostas.Count - 1));
    }

    private void IrA(int proposta) => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        Lista.ItemContainerGenerator.ContainerFromIndex(proposta)?.Dentro<TextBox>().First().Focus());
}
