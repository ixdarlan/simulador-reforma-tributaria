using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Simulador.Relatorio;

namespace Simulador.App.Base;

/// <summary>Sublinha com pontos o texto que é um termo, e põe a explicação na dica. Texto que não é termo fica como está.</summary>
public static class Explicacao
{
    /// <summary>O que está escrito, em um TextBlock ou em um trecho dele.</summary>
    public static readonly DependencyProperty TermoProperty = DependencyProperty.RegisterAttached("Termo", typeof(string), typeof(Explicacao), new("", Mudou));

    /// <summary>O nome de uma norma: as siglas dele por extenso na dica.</summary>
    public static readonly DependencyProperty NormaProperty = DependencyProperty.RegisterAttached("Norma", typeof(string), typeof(Explicacao),
        new("", (d, e) => Explicar(d, Termos.DaNorma(e.NewValue as string ?? ""))));

    // Ligada ao tema: quando ele troca, o sublinhado é refeito com a cor nova.
    private static readonly DependencyProperty CorProperty = DependencyProperty.RegisterAttached("Cor", typeof(Brush), typeof(Explicacao), new(null, (d, _) => Sublinhar(d)));

    public static string GetTermo(DependencyObject quem) => (string)quem.GetValue(TermoProperty);

    public static void SetTermo(DependencyObject quem, string valor) => quem.SetValue(TermoProperty, valor);

    public static string GetNorma(DependencyObject quem) => (string)quem.GetValue(NormaProperty);

    public static void SetNorma(DependencyObject quem, string valor) => quem.SetValue(NormaProperty, valor);

    private static void Mudou(DependencyObject quem, DependencyPropertyChangedEventArgs e) => Explicar(quem, Termos.De(e.NewValue as string ?? ""));

    private static void Explicar(DependencyObject quem, string? explicacao)
    {
        var dica = quem is Inline ? FrameworkContentElement.ToolTipProperty : FrameworkElement.ToolTipProperty;
        if (explicacao is null)
        {
            quem.ClearValue(dica);
            quem.ClearValue(AutomationProperties.HelpTextProperty);
            quem.ClearValue(CorProperty);
            return;
        }
        quem.SetValue(dica, explicacao);
        AutomationProperties.SetHelpText(quem, explicacao);
        if (quem is FrameworkContentElement trecho)
        {
            trecho.SetResourceReference(CorProperty, "Apoio");
        }
        else
        {
            ((FrameworkElement)quem).SetResourceReference(CorProperty, "Apoio");
        }
    }

    private static void Sublinhar(DependencyObject quem)
    {
        var onde = quem is Inline ? Inline.TextDecorationsProperty : TextBlock.TextDecorationsProperty;
        if (quem.GetValue(CorProperty) is not Brush cor)
        {
            quem.ClearValue(onde);
            return;
        }
        var fio = new TextDecoration(TextDecorationLocation.Underline, new Pen(cor, 1) { DashStyle = new([1, 2], 0) }, 1, TextDecorationUnit.Pixel, TextDecorationUnit.Pixel);
        quem.SetValue(onde, new TextDecorationCollection { fio });
    }
}
