using System.Windows;
using System.Windows.Controls;

namespace Simulador.App.Base;

/// <summary>Sobre, Preferências e a pergunta de fechar. Crescem com o zoom até o tamanho da tela, e daí o que está dentro rola.</summary>
public class JanelaPequena : Window
{
    /// <summary>A janela tem altura própria, e quem rola é o miolo dela: os botões do fim ficam sempre à vista.</summary>
    public static readonly DependencyProperty RolaPorDentroProperty = DependencyProperty.Register(nameof(RolaPorDentro), typeof(bool), typeof(JanelaPequena), new(false));

    private double _largura, _altura;

    public JanelaPequena()
    {
        SetResourceReference(StyleProperty, typeof(JanelaPequena));
        (WindowStartupLocation, ShowInTaskbar) = (WindowStartupLocation.CenterOwner, false);
        (ResizeMode, SizeToContent) = (ResizeMode.NoResize, SizeToContent.Height);
    }

    public bool RolaPorDentro { get => (bool)GetValue(RolaPorDentroProperty); set => SetValue(RolaPorDentroProperty, value); }

    protected override void OnInitialized(EventArgs e)
    {
        base.OnInitialized(e);
        // O XAML diz o tamanho a 100%.
        (_largura, _altura) = (Width, Height);
        if (RolaPorDentro)
        {
            (ResizeMode, SizeToContent) = (ResizeMode.CanResize, SizeToContent.Manual);
        }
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
        if (RolaPorDentro)
        {
            Height = Math.Min(_altura * Ampliacao.Atual, tela.Height);
        }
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
