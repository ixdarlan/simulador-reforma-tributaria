using System.Windows;
using System.Windows.Controls;

namespace Simulador.App.Base;

/// <summary>Sobre, Preferências e a pergunta de fechar. Crescem com o zoom até o tamanho da tela, e daí o que está dentro rola.</summary>
public class JanelaPequena : Window
{
    private double _largura;

    public JanelaPequena()
    {
        SetResourceReference(StyleProperty, typeof(JanelaPequena));
        (WindowStartupLocation, ShowInTaskbar) = (WindowStartupLocation.CenterOwner, false);
        (ResizeMode, SizeToContent) = (ResizeMode.NoResize, SizeToContent.Height);
    }

    protected override void OnInitialized(EventArgs e)
    {
        base.OnInitialized(e);
        // O XAML diz a largura a 100%.
        _largura = Width;
        Caber();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        PintarBarraDeTitulo();
        Tema.Mudou += PintarBarraDeTitulo;
        Ampliacao.Mudou += Crescer;
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Tema.Mudou -= PintarBarraDeTitulo;
        Ampliacao.Mudou -= Crescer;
    }

    // O foco começa no botão, que fica no fim. Quem abre lê do começo.
    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        this.Dentro<ScrollViewer>().First().ScrollToHome();
    }

    private void Caber()
    {
        var tela = SystemParameters.WorkArea;
        var inteira = _largura * Ampliacao.Atual;
        (Width, MaxHeight) = (Math.Min(inteira, tela.Width), tela.Height);
        Grade.SetEmpilhada(this, inteira > tela.Width);
    }

    /// <summary>Para todos os lados, sem a barra de título sair da tela.</summary>
    private void Crescer()
    {
        var (largura, altura) = (ActualWidth, ActualHeight);
        Caber();
        UpdateLayout();
        Left -= (ActualWidth - largura) / 2;
        Top = Math.Max(SystemParameters.VirtualScreenTop, Top - (ActualHeight - altura) / 2);
    }

    private void PintarBarraDeTitulo() => BarraDeTitulo.Pintar(this, Tema.Atual);
}
