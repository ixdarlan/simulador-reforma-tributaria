using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Simulador.App.Base;

/// <summary>A barra de título continua sendo a do Windows, com as cores do tema.</summary>
public static class BarraDeTitulo
{
    // Os números são de dwmapi.h. As três cores existem a partir do Windows 11.
    private const int ModoEscuro = 20, Borda = 34, Fundo = 35, Texto = 36;
    private const int CorDoWindows = -1;

    /// <summary>O Windows que não conhece um atributo o recusa, e a barra fica como estava.</summary>
    public static void Pintar(Window janela, ResourceDictionary tema)
    {
        var alca = new WindowInteropHelper(janela).Handle;
        if (alca == 0)
        {
            return;
        }
        Color Do(string chave) => ((SolidColorBrush)tema[chave]).Color;
        // No alto contraste, a barra já tem as cores que a pessoa escolheu.
        int Cor(string chave) => SystemParameters.HighContrast ? CorDoWindows : ParaOWindows(Do(chave));
        void Definir(int atributo, int valor) => _ = DwmSetWindowAttribute(alca, atributo, ref valor, sizeof(int));
        Definir(ModoEscuro, Do("Fundo").R < 128 ? 1 : 0);
        Definir(Borda, Cor("Fio"));
        Definir(Fundo, Cor("Fundo"));
        Definir(Texto, Cor("Texto"));
    }

    /// <summary>COLORREF: azul, verde e vermelho, nesta ordem.</summary>
    internal static int ParaOWindows(Color cor) => (cor.B << 16) | (cor.G << 8) | cor.R;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint janela, int atributo, ref int valor, int tamanho);
}
