using System.Windows;
using Simulador.App.Base;
using Simulador.App.Telas;

namespace Simulador.App;

/// <summary>Tema, zoom e o que o programa lembra. Tudo vale na hora.</summary>
public partial class JanelaPreferencias : JanelaPequena
{
    private readonly ArquivoVM _arquivo;

    public JanelaPreferencias(ArquivoVM arquivo)
    {
        _arquivo = arquivo;
        InitializeComponent();
        DataContext = arquivo.Preferencias;
        Loaded += (_, _) => Fechar.Focus();
    }

    private void Apagar(object quem, RoutedEventArgs e)
    {
        _arquivo.ApagarTudo();
        Apagado.Text = "Apagado.";
    }
}
