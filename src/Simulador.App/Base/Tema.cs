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

    /// <summary>O tema que a pessoa escolheu, ou o do Windows. Muda junto com os dois.</summary>
    public static void Seguir(Preferencias preferencias)
    {
        void Atualizar() => Aplicar(Escolher(preferencias.Tema));
        Atualizar();
        SystemEvents.UserPreferenceChanged += (_, _) => Application.Current?.Dispatcher.BeginInvoke(Atualizar);
        var usado = preferencias.Tema;
        preferencias.PropertyChanged += (_, _) =>
        {
            if (usado != preferencias.Tema)
            {
                usado = preferencias.Tema;
                Atualizar();
            }
        };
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

    // Quem ligou o alto contraste precisa dele: vale sobre qualquer escolha daqui.
    private static ResourceDictionary Escolher(TemaEscolhido tema) => SystemParameters.HighContrast ? AltoContraste() : Ler(escuro: tema switch
    {
        TemaEscolhido.Claro => false,
        TemaEscolhido.Escuro => true,
        _ => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0,
    });
}
