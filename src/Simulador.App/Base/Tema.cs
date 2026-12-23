using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace Simulador.App.Base;

/// <summary>Claro, escuro ou as cores do alto contraste do Windows.</summary>
public static class Tema
{
    public static ResourceDictionary Ler(bool escuro) => new()
    {
        Source = new Uri($"pack://application:,,,/SimuladorReforma;component/Temas/{(escuro ? "Escuro" : "Claro")}.xaml"),
    };

    public static void SeguirWindows()
    {
        Aplicar(DoWindows());
        SystemEvents.UserPreferenceChanged += (_, _) => Application.Current?.Dispatcher.BeginInvoke(() => Aplicar(DoWindows()));
    }

    /// <summary>Quem desenha à mão precisa se redesenhar.</summary>
    public static event Action? Mudou;

    public static void Aplicar(ResourceDictionary cores)
    {
        Application.Current.Resources.MergedDictionaries[0] = cores;
        Mudou?.Invoke();
    }

    private static ResourceDictionary DoWindows()
    {
        if (SystemParameters.HighContrast)
        {
            return AltoContraste();
        }
        var valor = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
        return Ler(escuro: valor is 0);
    }

    // As cores dos tributos ficam: sem elas a régua não se lê. O texto e os contornos vêm do sistema.
    private static ResourceDictionary AltoContraste()
    {
        var fundo = SystemColors.WindowColor;
        var cores = Ler(escuro: fundo.R + fundo.G + fundo.B < 384);
        foreach (var nome in new[] { "Fundo", "Painel" })
        {
            cores[nome] = new SolidColorBrush(fundo);
        }
        foreach (var nome in new[] { "Texto", "Apoio", "Fio", "Borda", "Erro" })
        {
            cores[nome] = new SolidColorBrush(SystemColors.WindowTextColor);
        }
        return cores;
    }
}
