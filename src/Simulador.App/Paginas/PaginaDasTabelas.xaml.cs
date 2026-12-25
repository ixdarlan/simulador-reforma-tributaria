using System.Windows;
using System.Windows.Controls;
using Simulador.App.Telas;
using Simulador.App.Temas;

namespace Simulador.App.Paginas;

/// <summary>Todo número da lei que o programa usa, com a fonte.</summary>
public partial class PaginaDasTabelas : UserControl
{
    public PaginaDasTabelas() => InitializeComponent();

    private void ProcurarVersao(object quem, RoutedEventArgs e) => Modelos.AbrirNoNavegador(TabelasVM.Versoes);
}
