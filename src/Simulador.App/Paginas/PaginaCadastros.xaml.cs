using System.Windows;
using System.Windows.Controls;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>O cClassTrib de uma lista de produtos.</summary>
public partial class PaginaCadastros : UserControl
{
    public PaginaCadastros() => InitializeComponent();

    private CadastrosVM Cadastros => (CadastrosVM)DataContext;

    private void AbrirPlanilha(object quem, RoutedEventArgs e) => ((JanelaPrincipal)Window.GetWindow(this)!).AbrirPlanilha(Cadastros.DaPlanilha());

    // O problema da colagem aparece na própria página, embaixo dos botões.
    private void Colar(object quem, RoutedEventArgs e) => ((JanelaPrincipal)Window.GetWindow(this)!).Colar(Cadastros.DaPlanilha());

    private void DaEmpresa(object quem, RoutedEventArgs e) => Cadastros.UsarDaEmpresa();
}
