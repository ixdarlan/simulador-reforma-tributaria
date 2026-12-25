using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Simulador.App.Base;

/// <summary>
/// O zoom, de 80% a 200%. Quem tem a marca <see cref="AquiProperty"/> cresce com tudo o que está dentro.
/// Dica, menu e janela pequena ficam fora da janela principal, e por isso a marca também está nos estilos deles.
/// </summary>
public static class Ampliacao
{
    public const int Normal = 100;

    private const int Menor = 80, Maior = 200, Passo = 10;

    public static readonly DependencyProperty AquiProperty = DependencyProperty.RegisterAttached("Aqui", typeof(bool), typeof(Ampliacao), new(false, Marcou));

    /// <summary>A escala de quem está dentro: 1,5 a 150%. Quem desenha à mão acerta os pixels por ela.</summary>
    public static readonly DependencyProperty EscalaProperty = DependencyProperty.RegisterAttached(
        "Escala", typeof(double), typeof(Ampliacao), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>As janelas refazem a conta do tamanho delas.</summary>
    public static event Action? Mudou;

    /// <summary>A escala do programa inteiro.</summary>
    public static double Atual { get; private set; } = 1;

    public static IReadOnlyList<Opcao<int>> Opcoes { get; } =
        [.. Enumerable.Range(Menor / Passo, (Maior - Menor) / Passo + 1).Select(i => new Opcao<int>(i * Passo, $"{i * Passo}%"))];

    public static bool GetAqui(DependencyObject quem) => (bool)quem.GetValue(AquiProperty);

    public static void SetAqui(DependencyObject quem, bool valor) => quem.SetValue(AquiProperty, valor);

    public static double GetEscala(DependencyObject quem) => (double)quem.GetValue(EscalaProperty);

    public static void SetEscala(DependencyObject quem, double valor) => quem.SetValue(EscalaProperty, valor);

    /// <summary>O passo mais perto do que foi pedido.</summary>
    public static int Acertar(int zoom) => Math.Clamp((int)Math.Round((double)zoom / Passo), Menor / Passo, Maior / Passo) * Passo;

    public static bool PodeAumentar(int zoom) => zoom < Maior;

    public static bool PodeDiminuir(int zoom) => zoom > Menor;

    public static void Aumentar(Preferencias preferencias) => preferencias.Zoom += Passo;

    public static void Diminuir(Preferencias preferencias) => preferencias.Zoom -= Passo;

    public static void Aplicar(int zoom)
    {
        var escala = zoom / 100.0;
        if (escala == Atual)
        {
            return;
        }
        Atual = escala;
        var transformacao = new ScaleTransform(escala, escala);
        transformacao.Freeze();
        var recursos = Application.Current.Resources;
        recursos["Zoom"] = transformacao;
        recursos["EscalaDoZoom"] = escala;
        // Em tamanho normal, cada letra é ajustada para cair em pixels inteiros. Aumentada, o ajuste só deixaria o texto torto.
        recursos["ModoDaLetra"] = zoom == Normal ? TextFormattingMode.Display : TextFormattingMode.Ideal;
        Mudou?.Invoke();
    }

    /// <summary>Ctrl +, Ctrl − e Ctrl 0, na janela principal e nas pequenas.</summary>
    public static void PorTeclas(Window janela, Preferencias preferencias)
    {
        void Ligar(string nome, Action fazer, params (Key Tecla, ModifierKeys Junto)[] jeitos)
        {
            foreach (var (tecla, junto) in jeitos)
            {
                janela.InputBindings.Add(new KeyBinding(new Comando(_ => fazer()), new KeyGesture(tecla, junto, nome)));
            }
        }
        // No teclado do Brasil o + divide a tecla com o =, e sai com Shift. Vale dos dois jeitos.
        Ligar("Ctrl +", () => Aumentar(preferencias), (Key.OemPlus, ModifierKeys.Control), (Key.OemPlus, ModifierKeys.Control | ModifierKeys.Shift), (Key.Add, ModifierKeys.Control));
        Ligar("Ctrl −", () => Diminuir(preferencias), (Key.OemMinus, ModifierKeys.Control), (Key.Subtract, ModifierKeys.Control));
        Ligar("Ctrl 0", () => preferencias.Zoom = Normal, (Key.D0, ModifierKeys.Control), (Key.NumPad0, ModifierKeys.Control));
    }

    private static void Marcou(DependencyObject quem, DependencyPropertyChangedEventArgs e)
    {
        var elemento = (FrameworkElement)quem;
        elemento.SetResourceReference(FrameworkElement.LayoutTransformProperty, "Zoom");
        elemento.SetResourceReference(EscalaProperty, "EscalaDoZoom");
        // Um fio de 1 a 110% tem 1,1 pixel: sem isto, sairia borrado.
        elemento.SnapsToDevicePixels = true;
    }
}
