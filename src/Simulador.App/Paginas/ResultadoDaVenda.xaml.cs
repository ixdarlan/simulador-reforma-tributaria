using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Controles;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>A resposta: a frase, o gráfico e as tabelas.</summary>
public partial class ResultadoDaVenda : UserControl
{
    // De onde a pessoa saiu para a conta, para o Esc levar de volta.
    private (Aba Aba, TabelaNaTela Tabela)? _origem;

    public ResultadoDaVenda()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is SimuladorVM antes)
            {
                antes.PropertyChanged -= AoTrocarDeConta;
            }
            if (e.NewValue is SimuladorVM agora)
            {
                agora.PropertyChanged += AoTrocarDeConta;
            }
        };
    }

    // Entre hoje e o período, a linha aberta muda de lugar e cresce com os nomes e as normas: continua à vista.
    private void AoTrocarDeConta(object? quem, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SimuladorVM.ContaDeHoje))
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
            {
                foreach (var lista in new[] { ListaDaMemoria, ListaAoLado })
                {
                    if (lista.IsVisible && lista.SelectedItem is not null)
                    {
                        Rolar(lista);
                    }
                }
            });
        }
    }

    private SimuladorVM Venda => (SimuladorVM)DataContext;

    private void AlternarPeriodos(object quem, RoutedEventArgs e) => Venda.TodosOsPeriodos = !Venda.TodosOsPeriodos;

    private JanelaVM Janela => (JanelaVM)Window.GetWindow(this)!.DataContext;

    /// <summary>A linha aberta na aba da conta, à vista.</summary>
    internal ListBoxItem LinhaAberta => Rolar(ListaDaMemoria);

    private void AbrirConta(object? quem, ContaPedida conta)
    {
        var aba = Venda.Aba;
        Janela.IrAConta(conta);
        if (Janela.Larga)
        {
            // O foco não saiu do número: quem não vê a coluna do lado precisa ouvir o que mudou nela.
            Rolar(ListaAoLado);
            Leitor.Dizer(ListaAoLado, ((LinhaNaTela)ListaAoLado.SelectedItem).LeituraEscolhida);
        }
        else
        {
            _origem = (aba, (TabelaNaTela)quem!);
        }
    }

    private void TeclaNaConta(object quem, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _origem is { } origem)
        {
            (_origem, e.Handled) = (null, true);
            Venda.Aba = origem.Aba;
            UpdateLayout();
            origem.Tabela.Parada?.Focus();
        }
    }

    // A linha só existe depois que a lista chega até ela, e só então cresce com as normas: por isso, duas vezes.
    internal static ListBoxItem Rolar(ListBox lista)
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
