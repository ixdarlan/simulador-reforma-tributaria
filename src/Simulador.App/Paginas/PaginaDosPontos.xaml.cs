using System.Windows;
using System.Windows.Controls;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.App.Temas;
using Simulador.Parametros;

namespace Simulador.App.Paginas;

/// <summary>O que a lei ainda não resolveu: em cima, o que mexe na venda aberta.</summary>
public partial class PaginaDosPontos : UserControl
{
    public PaginaDosPontos() => InitializeComponent();

    /// <summary>Onde aquele ponto está: em cima, com o botão de trocar, ou na lista de baixo.</summary>
    internal FrameworkElement? Linha(string codigo) =>
        Modelos.BotaoDo(codigo, this) ?? (FrameworkElement?)this.Dentro<TextBlock>().FirstOrDefault(t => t.Focusable && t.DataContext is PontoDaLei p && p.Codigo == codigo);

    private void AbrirDocumento(object quem, RoutedEventArgs e) => Modelos.AbrirNoNavegador(PontosVM.Documento);
}
