using System.Windows;
using System.Windows.Controls;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>Clientes e fornecedores das notas somadas. Sem exportar: os nomes ficam na tela.</summary>
public partial class PaginaDaCarteira : UserControl
{
    public PaginaDaCarteira() => InitializeComponent();

    private void Importar(object quem, RoutedEventArgs e) => ((JanelaVM)Window.GetWindow(this)!.DataContext).IrAPagina(Pagina.Importar);

    // A escolha que a própria tela põe ao desenhar a linha não é uma resposta.
    private void Responder(object quem, SelectionChangedEventArgs e)
    {
        var caixa = (ComboBox)quem;
        if (DataContext is CarteiraVM carteira && caixa.DataContext is LinhaDaCarteira linha && caixa.SelectedIndex >= 0 && caixa.SelectedIndex != linha.Resposta)
        {
            carteira.Responder(linha.Chave, caixa.SelectedIndex);
        }
    }
}
