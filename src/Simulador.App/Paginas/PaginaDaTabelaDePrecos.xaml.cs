using System.Windows;
using System.Windows.Controls;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>A lista de preços da loja com o preço novo de cada período.</summary>
public partial class PaginaDaTabelaDePrecos : UserControl
{
    public PaginaDaTabelaDePrecos() => InitializeComponent();

    private TabelaDePrecosVM Tabela => (TabelaDePrecosVM)DataContext;

    private ArquivoVM Arquivo => ((JanelaVM)Window.GetWindow(this)!.DataContext).Arquivo;

    private void Colar(object quem, RoutedEventArgs e)
    {
        if (Saidas.Copiado(Arquivo) is { } texto)
        {
            Tabela.Colar(texto);
        }
    }

    private void AbrirPlanilha(object quem, RoutedEventArgs e)
    {
        if (Saidas.EscolherPlanilha(Window.GetWindow(this)!, Arquivo) is { } caminho)
        {
            Tabela.Abrir(caminho);
        }
    }

    private void Pedir(object? quem, ContaPedida conta) => Tabela.AbrirConta(conta);

    private void SalvarCsv(object quem, RoutedEventArgs e) => Saidas.CsvDosPrecos(Window.GetWindow(this)!, Arquivo, Tabela);

    private void SalvarPdf(object quem, RoutedEventArgs e) => Saidas.PdfDosPrecos(Window.GetWindow(this)!, Arquivo, Tabela);
}
