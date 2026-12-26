using System.Windows;
using System.Windows.Controls;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>Os dados da empresa que não são de um produto só.</summary>
public partial class EntradaDaEmpresa : UserControl
{
    public EntradaDaEmpresa() => InitializeComponent();

    private void Responder(object quem, RoutedEventArgs e) => ((JanelaVM)Window.GetWindow(this)!.DataContext).IrAPagina(Pagina.Importar);
}
