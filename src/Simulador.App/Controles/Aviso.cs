using System.Windows;
using System.Windows.Controls;

namespace Simulador.App.Controles;

/// <summary>O aviso que pede uma decisão, com o botão dela dentro. Um por página: o de maior efeito.</summary>
public sealed class Aviso : ContentControl
{
    public static readonly DependencyProperty TituloProperty = DependencyProperty.Register(nameof(Titulo), typeof(string), typeof(Aviso), new(""));

    public static readonly DependencyProperty TextoProperty = DependencyProperty.Register(nameof(Texto), typeof(string), typeof(Aviso), new(""));

    public string Titulo { get => (string)GetValue(TituloProperty); set => SetValue(TituloProperty, value); }

    /// <summary>Uma linha, com o efeito em reais.</summary>
    public string Texto { get => (string)GetValue(TextoProperty); set => SetValue(TextoProperty, value); }
}

/// <summary>"Tabelas de 23/12/2026", com o ponto de estado. Clicar abre o que ela nomeia.</summary>
public sealed class Etiqueta : Button
{
    public static readonly DependencyProperty PedeAtencaoProperty = DependencyProperty.Register(nameof(PedeAtencao), typeof(bool), typeof(Etiqueta));

    public bool PedeAtencao { get => (bool)GetValue(PedeAtencaoProperty); set => SetValue(PedeAtencaoProperty, value); }
}
