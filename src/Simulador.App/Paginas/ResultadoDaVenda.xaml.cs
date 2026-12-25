using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>A resposta: a frase, o gráfico e as tabelas.</summary>
public partial class ResultadoDaVenda : UserControl
{
    public ResultadoDaVenda() => InitializeComponent();

    private SimuladorVM Venda => (SimuladorVM)DataContext;

    private void AlternarPeriodos(object quem, RoutedEventArgs e) => Venda.TodosOsPeriodos = !Venda.TodosOsPeriodos;

    private JanelaVM Janela => (JanelaVM)Window.GetWindow(this)!.DataContext;

    /// <summary>A linha aberta na aba da conta, à vista.</summary>
    internal ListBoxItem LinhaAberta => Rolar(ListaDaMemoria);

    private void AbrirConta(object? quem, ContaPedida conta)
    {
        Janela.IrAConta(conta);
        if (Janela.Larga)
        {
            // O foco não saiu do número: quem não vê a coluna do lado precisa ouvir o que mudou nela.
            Rolar(ListaAoLado);
            UIElementAutomationPeer.CreatePeerForElement(ListaAoLado).RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, ((LinhaNaTela)ListaAoLado.SelectedItem).Leitura, nameof(ListaAoLado));
        }
    }

    // A linha só existe depois que a lista chega até ela, e só então cresce com as normas: por isso, duas vezes.
    private static ListBoxItem Rolar(ListBox lista)
    {
        lista.UpdateLayout();
        lista.ScrollIntoView(lista.SelectedItem);
        lista.UpdateLayout();
        var linha = (ListBoxItem)lista.ItemContainerGenerator.ContainerFromItem(lista.SelectedItem);
        linha.BringIntoView();
        return linha;
    }

    private void CopiarConta(object quem, RoutedEventArgs e) => Saidas.CopiarConta(Janela);

    private void EscolherOutroProduto(object quem, RoutedEventArgs e) => Janela.IrAoCampoDoProduto();

    private void VerNaLei(object quem, RoutedEventArgs e) => Janela.IrAoPonto(Venda.PontoQueFalta!);
}
