using System.Windows;

namespace Simulador.App.Base;

/// <summary>A largura que conta é a da janela dividida pelo zoom. Quem muda de cara na janela estreita olha daqui.</summary>
public static class Grade
{
    /// <summary>Menos de 1100: menu só com ícones, letras e respiros menores.</summary>
    public static readonly DependencyProperty EstreitaProperty = DependencyProperty.RegisterAttached(
        "Estreita", typeof(bool), typeof(Grade), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>De 1600 em diante: a conta ganha uma coluna só dela.</summary>
    public static readonly DependencyProperty LargaProperty = DependencyProperty.RegisterAttached(
        "Larga", typeof(bool), typeof(Grade), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static bool GetLarga(DependencyObject quem) => (bool)quem.GetValue(LargaProperty);

    public static void SetLarga(DependencyObject quem, bool valor) => quem.SetValue(LargaProperty, valor);

    public static bool GetEstreita(DependencyObject quem) => (bool)quem.GetValue(EstreitaProperty);

    public static void SetEstreita(DependencyObject quem, bool valor) => quem.SetValue(EstreitaProperty, valor);
}
