using System.Windows;
using Simulador.App.Base;
using Simulador.App.Telas;

namespace Simulador.App;

/// <summary>Tema e o que o programa lembra. Tudo vale na hora.</summary>
public partial class JanelaPreferencias : Window
{
    private readonly ArquivoVM _arquivo;

    public JanelaPreferencias(ArquivoVM arquivo)
    {
        _arquivo = arquivo;
        InitializeComponent();
        DataContext = arquivo.Preferencias;
        SourceInitialized += (_, _) => PintarBarraDeTitulo();
        Tema.Mudou += PintarBarraDeTitulo;
        Closed += (_, _) => Tema.Mudou -= PintarBarraDeTitulo;
        Loaded += (_, _) => Fechar.Focus();
    }

    private void Apagar(object quem, RoutedEventArgs e)
    {
        _arquivo.ApagarTudo();
        Apagado.Text = "Apagado.";
    }

    private void PintarBarraDeTitulo() => BarraDeTitulo.Pintar(this, Tema.Atual);
}
