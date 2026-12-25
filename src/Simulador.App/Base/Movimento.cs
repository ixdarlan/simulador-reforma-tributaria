using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Simulador.App.Base;

/// <summary>Os estados trocam em 120 ms. Com as animações do Windows desligadas, de uma vez.</summary>
public sealed class Movimento : VisualStateManager
{
    /// <summary>Quem fotografa a janela desliga, para não pegar nada no meio do caminho.</summary>
    public static bool Parado { get; set; }

    public static bool Ligado => !Parado && SystemParameters.ClientAreaAnimation;

    /// <summary>O que abre no lugar de outra coisa entra de leve, vindo da esquerda.</summary>
    public static void Entrar(UIElement quem)
    {
        if (!Ligado)
        {
            return;
        }
        var tempo = TimeSpan.FromMilliseconds(160);
        var anda = new TranslateTransform();
        quem.RenderTransform = anda;
        anda.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-8, 0, tempo, FillBehavior.Stop) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        quem.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, tempo, FillBehavior.Stop));
    }

    // O WPF pede também estados que o modelo não tem, como "Valid": nesse caso o estado vem nulo.
    protected override bool GoToStateCore(FrameworkElement control, FrameworkElement stateGroupsRoot, string stateName, VisualStateGroup group, VisualState? state, bool useTransitions) =>
        state is not null && base.GoToStateCore(control, stateGroupsRoot, stateName, group, state, useTransitions && Ligado);
}
