using System.Windows;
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

    private void CopiarConta(object quem, RoutedEventArgs e) => Saidas.CopiarConta(Janela);

    private void EscolherOutroProduto(object quem, RoutedEventArgs e) => Janela.IrAoCampoDoProduto();

    private void VerNaLei(object quem, RoutedEventArgs e) => Janela.IrAoPonto(Venda.PontoQueFalta!);
}
