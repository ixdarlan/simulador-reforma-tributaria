using System.Windows;
using Simulador.App.Base;

namespace Simulador.App;

/// <summary>A única pergunta do programa: salvar antes de fechar ou de trocar. O resto muda na hora e tem Desfazer.</summary>
public partial class JanelaPergunta : JanelaPequena
{
    public JanelaPergunta(string pergunta)
    {
        InitializeComponent();
        Pergunta.Text = pergunta;
        Loaded += (_, _) => Sim.Focus();
    }

    /// <summary>Verdadeiro para salvar, falso para seguir sem salvar e nulo para desistir.</summary>
    public bool? Resposta { get; private set; }

    private void Salvar(object quem, RoutedEventArgs e) => Responder(true);

    private void NaoSalvar(object quem, RoutedEventArgs e) => Responder(false);

    private void Responder(bool resposta)
    {
        Resposta = resposta;
        Close();
    }
}
