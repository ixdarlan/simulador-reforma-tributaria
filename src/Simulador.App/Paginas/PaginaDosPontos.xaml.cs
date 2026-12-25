using System.Windows;
using System.Windows.Controls;
using Simulador.App.Telas;
using Simulador.App.Temas;

namespace Simulador.App.Paginas;

/// <summary>O que a lei ainda não resolveu: em cima, o que mexe na venda aberta.</summary>
public partial class PaginaDosPontos : UserControl
{
    public PaginaDosPontos() => InitializeComponent();

    private void AbrirDocumento(object quem, RoutedEventArgs e) => Modelos.AbrirNoNavegador(PontosVM.Documento);
}
