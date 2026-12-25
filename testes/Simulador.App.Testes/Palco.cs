using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.App.Temas;
using Simulador.Parametros;

namespace Simulador.App.Testes;

/// <summary>
/// Uma linha de execução só, com os temas de verdade, para os testes que precisam do WPF.
/// O WPF aceita um programa por processo, e os controles dele só vivem na linha em que nasceram.
/// </summary>
internal static class Palco
{
    private static readonly Lazy<TabelasEmbutidas> Tabelas = new(TabelasEmbutidas.Carregar);

    private static readonly Lazy<Dispatcher> Linha = new(() =>
    {
        var pronto = new TaskCompletionSource<Dispatcher>();
        var linha = new Thread(() =>
        {
            try
            {
                // Não é o App: ele abriria a janela assim que a fila andasse.
                var programa = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                programa.Resources.MergedDictionaries.Add(Tema.Ler(escuro: false));
                programa.Resources.MergedDictionaries.Add(new Modelos());
                pronto.SetResult(Dispatcher.CurrentDispatcher);
            }
            catch (Exception e)
            {
                pronto.SetException(e);
                return;
            }
            Dispatcher.Run();
        })
        {
            IsBackground = true,
        };
        linha.SetApartmentState(ApartmentState.STA);
        linha.Start();
        return pronto.Task.GetAwaiter().GetResult();
    });

    private static readonly Lock Vez = new();

    /// <summary>Um por vez: enquanto um teste espera o WPF terminar, a fila anda, e outro teste entraria no meio dele.</summary>
    public static void Rodar(Action teste)
    {
        lock (Vez)
        {
            Linha.Value.Invoke(teste);
        }
    }

    /// <summary>A janela de verdade, longe da tela e sem tomar o foco de quem está usando o computador.</summary>
    public static void Abrir(double largura, Action<JanelaVM, JanelaPrincipal> teste, PastaDoPrograma? pasta = null) => Rodar(() =>
    {
        var vm = new JanelaVM(Tabelas.Value, pasta);
        var janela = ForaDaTela.Levar(new JanelaPrincipal(vm) { Perguntar = _ => false }, largura, largura > 1100 ? 760 : 640);
        // Quem mede não pode pegar nada no meio do caminho.
        Movimento.Parado = true;
        janela.Show();
        try
        {
            Assentar();
            Assert.Equal(largura, janela.ActualWidth);
            teste(vm, janela);
        }
        finally
        {
            Movimento.Parado = false;
            janela.Close();
            Ampliacao.Aplicar(Ampliacao.Normal);
        }
    });

    /// <summary>Onde o elemento está na janela.</summary>
    public static Rect Onde(FrameworkElement elemento, Window janela) => elemento.TransformToAncestor(janela).TransformBounds(new(elemento.RenderSize));

    /// <summary>Deixa o WPF terminar o que ficou na fila: ligações, medidas e desenho.</summary>
    public static void Assentar() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    /// <summary>Mede e coloca o elemento, sem abrir janela.</summary>
    public static T Montar<T>(T elemento, double largura = 400, double altura = 300)
        where T : FrameworkElement
    {
        elemento.Measure(new(largura, altura));
        elemento.Arrange(new(0, 0, largura, altura));
        elemento.UpdateLayout();
        return elemento;
    }

    /// <summary>A cor que a pessoa veria naquele ponto.</summary>
    public static Color Pixel(FrameworkElement elemento, int x, int y)
    {
        var imagem = new RenderTargetBitmap((int)elemento.ActualWidth, (int)elemento.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        imagem.Render(elemento);
        var ponto = new byte[4];
        imagem.CopyPixels(new(x, y, 1, 1), ponto, 4, 0);
        return Color.FromArgb(ponto[3], ponto[2], ponto[1], ponto[0]);
    }

    /// <summary>O texto aparece inteiro, sem reticências.</summary>
    public static void Cabe(TextBlock texto) => Cabe(texto.Text, texto.FontFamily, texto.FontSize, texto.ActualWidth);

    public static void Cabe(string texto, FontFamily letra, double tamanho, double espaco)
    {
        var medida = new TextBlock { Text = texto, FontFamily = letra, FontSize = tamanho };
        TextOptions.SetTextFormattingMode(medida, TextFormattingMode.Display);
        medida.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
        Assert.True(medida.DesiredSize.Width <= espaco + 0.5, string.Create(CultureInfo.InvariantCulture, $"{texto}: {medida.DesiredSize.Width} em {espaco}"));
    }

    /// <summary>A tecla passa pela janela como as de verdade, sem Ctrl nem Shift.</summary>
    public static void Teclar(UIElement onde, Key tecla)
    {
        foreach (var evento in new[] { Keyboard.PreviewKeyDownEvent, Keyboard.KeyDownEvent })
        {
            var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(onde)!, 0, tecla) { RoutedEvent = evento };
            onde.RaiseEvent(e);
            if (e.Handled)
            {
                return;
            }
        }
    }

    public static IEnumerable<T> Dentro<T>(DependencyObject raiz)
        where T : DependencyObject => raiz.Dentro<T>();
}
