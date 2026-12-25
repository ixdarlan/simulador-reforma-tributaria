using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Simulador.App.Base;

/// <summary>Janela para fotografar e medir: longe da tela, sem ícone na barra e sem tomar o foco de quem está usando o computador.</summary>
internal static class ForaDaTela
{
    public static T Levar<T>(T janela)
        where T : Window
    {
        (janela.WindowStartupLocation, janela.Left, janela.Top) = (WindowStartupLocation.Manual, -4000, 0);
        (janela.ShowInTaskbar, janela.ShowActivated) = (false, false);
        return janela;
    }

    /// <summary>Com este tamanho, mesmo que a tela seja menor. A do GitHub tem 1024 × 768.</summary>
    public static T Levar<T>(T janela, double largura, double altura)
        where T : Window
    {
        janela.SourceInitialized += (_, _) =>
        {
            HwndSource.FromHwnd(new WindowInteropHelper(janela).Handle).AddHook(SemLimite);
            (janela.Width, janela.Height) = (largura, altura);
        };
        return Levar(janela);
    }

    /// <summary>O Windows não deixa uma janela passar da tela. Ele pergunta o limite nesta mensagem, e o último par de números é o maior tamanho.</summary>
    private static IntPtr SemLimite(IntPtr janela, int mensagem, IntPtr w, IntPtr limites, ref bool atendida)
    {
        const int PedeOsLimites = 0x0024, MaiorTamanho = 32;
        if (mensagem == PedeOsLimites)
        {
            Marshal.WriteInt32(limites, MaiorTamanho, 8000);
            Marshal.WriteInt32(limites, MaiorTamanho + 4, 8000);
        }
        return IntPtr.Zero;
    }
}
