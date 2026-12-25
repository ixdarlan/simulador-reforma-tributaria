using System.Windows;
using Simulador.App.Base;

namespace Simulador.App;

/// <summary>A única pergunta do programa: salvar antes de fechar. O resto muda na hora e tem Desfazer.</summary>
public partial class JanelaPergunta : Window
{
    public JanelaPergunta(string pergunta)
    {
        InitializeComponent();
        Pergunta.Text = pergunta;
        SourceInitialized += (_, _) => BarraDeTitulo.Pintar(this, Tema.Atual);
        Loaded += (_, _) => Sim.Focus();
    }

    /// <summary>Verdadeiro para salvar, falso para fechar sem salvar e nulo para não fechar.</summary>
    public bool? Resposta { get; private set; }

    private void Salvar(object quem, RoutedEventArgs e) => Responder(true);

    private void NaoSalvar(object quem, RoutedEventArgs e) => Responder(false);

    private void Responder(bool resposta)
    {
        Resposta = resposta;
        Close();
    }
}
