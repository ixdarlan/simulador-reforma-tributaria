using System.Windows;

namespace Simulador.App.Base;

/// <summary>Os estados trocam em 120 ms. Com as animações do Windows desligadas, de uma vez.</summary>
public sealed class Movimento : VisualStateManager
{
    /// <summary>Quem fotografa a janela desliga, para não pegar nada no meio do caminho.</summary>
    public static bool Parado { get; set; }

    public static bool Ligado => !Parado && SystemParameters.ClientAreaAnimation;

    // O WPF pede também estados que o modelo não tem, como "Valid": nesse caso o estado vem nulo.
    protected override bool GoToStateCore(FrameworkElement control, FrameworkElement stateGroupsRoot, string stateName, VisualStateGroup group, VisualState? state, bool useTransitions) =>
        state is not null && base.GoToStateCore(control, stateGroupsRoot, stateName, group, state, useTransitions && Ligado);
}
