using System.Windows;
using System.Windows.Controls;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>Uma NF-e, item por item, hoje e em cada período.</summary>
public partial class PaginaNota : UserControl
{
    public PaginaNota() => InitializeComponent();

    private void Voltar(object quem, RoutedEventArgs e) => ((JanelaVM)Window.GetWindow(this)!.DataContext).IrAPagina(Pagina.RaioX);

    private void AbrirNota(object quem, RoutedEventArgs e)
    {
        var janela = Window.GetWindow(this)!;
        Saidas.AbrirNota(janela, ((JanelaVM)janela.DataContext).Arquivo, (NotaVM)DataContext);
    }
}
