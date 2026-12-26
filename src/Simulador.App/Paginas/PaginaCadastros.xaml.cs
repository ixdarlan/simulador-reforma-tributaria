using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>O cClassTrib de uma lista de produtos.</summary>
public partial class PaginaCadastros : UserControl
{
    public PaginaCadastros() => InitializeComponent();

    private CadastrosVM Cadastros => (CadastrosVM)DataContext;

    private void Colar(object quem, RoutedEventArgs e)
    {
        try
        {
            Cadastros.Colar(Clipboard.GetText());
        }
        catch (COMException)
        {
            ((JanelaVM)Window.GetWindow(this)!.DataContext).Arquivo.Recado = "Outro programa está usando a área de transferência. Tente de novo.";
        }
    }

    private void DaEmpresa(object quem, RoutedEventArgs e) => Cadastros.UsarDaEmpresa();
}
