using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Simulador.App.Base;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>O que a lei ainda não decidiu, ao lado da conta que muda com cada escolha.</summary>
public partial class ColunaDasHipoteses : UserControl
{
    public ColunaDasHipoteses()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                Movimento.Entrar(this);
            }
        };
    }

    /// <summary>A opção marcada da pergunta com esse nome. Sem nome, o botão de voltar.</summary>
    internal ButtonBase Marcada(string pergunta) => pergunta.Length == 0 ? Voltar : Perguntas.Children.Cast<UIElement>()
        .SkipWhile(e => e is not TextBlock t || t.Text != pergunta).OfType<RadioButton>().First(r => r.IsChecked == true);

    private HipotesesVM Escolhas => (HipotesesVM)DataContext;

    private void Fechar(object quem, RoutedEventArgs e) => Escolhas.Aberta = false;

    private void VoltarAoPadrao(object quem, RoutedEventArgs e) => Escolhas.VoltarAoPadrao();
}
