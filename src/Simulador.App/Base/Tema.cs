using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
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

    public static ResourceDictionary Atual => Application.Current.Resources.MergedDictionaries[0];

    public static void Aplicar(ResourceDictionary cores)
    {
        Application.Current.Resources.MergedDictionaries[0] = cores;
        Mudou?.Invoke();
    }

    /// <summary>
    /// Nenhuma cor do programa: todas vêm da escolha da pessoa no Windows.
    /// As camadas do gráfico ficam parecidas, e por isso a tabela está sempre à vista.
    /// </summary>
    internal static ResourceDictionary AltoContraste()
    {
        var cores = new ResourceDictionary { ["Sombra"] = new DropShadowEffect { Opacity = 0 } };
        void Pintar(Color cor, params string[] chaves)
        {
            foreach (var chave in chaves)
            {
                cores[chave] = new SolidColorBrush(cor);
            }
        }
        Pintar(SystemColors.WindowColor, "Fundo", "Painel", "Relevo", "Realce", "AvisoFundo", "TextoNoPrincipal");
        Pintar(SystemColors.WindowTextColor, "Texto", "Apoio", "Fio", "Borda", "Erro", "ImpostosDeHoje", "AvisoBorda", "Principal", "Certo", "Atencao");
        Pintar(SystemColors.HighlightColor, "Cbs", "Marcada", "Acento", "AcentoMouse");
        Pintar(SystemColors.HighlightTextColor, "TextoNoAcento");
        Pintar(SystemColors.HotTrackColor, "Ibs");
        Pintar(SystemColors.GrayTextColor, "Seletivo", "PrecoLiquido");
        return cores;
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
}
