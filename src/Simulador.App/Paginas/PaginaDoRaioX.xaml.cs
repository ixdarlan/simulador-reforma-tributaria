using System.Windows;
using System.Windows.Controls;
using Simulador.App.Telas;
using Simulador.Empresa.Notas;

namespace Simulador.App.Paginas;

/// <summary>A lista das divergências das notas da pasta. Cada nota se abre na página Nota fiscal.</summary>
public partial class PaginaDoRaioX : UserControl
{
    public PaginaDoRaioX() => InitializeComponent();

    private JanelaVM Janela => (JanelaVM)Window.GetWindow(this)!.DataContext;

    private void Importar(object quem, RoutedEventArgs e) => Janela.IrAPagina(Pagina.Importar);

    private void Abrir(object quem, RoutedEventArgs e)
    {
        if (((FrameworkElement)quem).DataContext is NotaConferida nota)
        {
            var janela = Janela;
            _ = janela.Nota.Mostrar(nota.Nota);
            janela.IrAPagina(Pagina.Nota);
        }
    }
}
