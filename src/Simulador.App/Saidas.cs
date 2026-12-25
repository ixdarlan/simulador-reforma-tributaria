using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Simulador.App.Controles;
using Simulador.App.Telas;
using Simulador.Relatorio;

namespace Simulador.App;

/// <summary>O que entra e sai do programa: arquivos e área de transferência.</summary>
internal static class Saidas
{
    private const string FiltroDeCaso = "Simulação (*.json)|*.json";

    public static void Abrir(Window dona, SimuladorVM venda)
    {
        var caixa = new OpenFileDialog { Filter = FiltroDeCaso, Title = "Abrir simulação" };
        if (caixa.ShowDialog(dona) == true)
        {
            AbrirArquivo(venda, caixa.FileName);
        }
    }

    public static void AbrirArquivo(SimuladorVM venda, string caminho)
    {
        try
        {
            venda.Abrir(File.ReadAllText(caminho));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            venda.Recado = ArquivoDeCaso.NaoAbriu;
        }
    }

    public static void Salvar(Window dona, SimuladorVM venda)
    {
        venda.EmDia();
        Gravar(dona, venda, "simulacao.json", FiltroDeCaso, () => Encoding.UTF8.GetBytes(venda.ParaSalvar()));
    }

    public static void Pdf(Window dona, SimuladorVM venda) => Exportar(dona, venda, "simulacao.pdf", "PDF (*.pdf)|*.pdf", () =>
    {
        var fontes = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        return venda.Pdf(DateTime.Now, File.ReadAllBytes(Path.Combine(fontes, "segoeui.ttf")), File.ReadAllBytes(Path.Combine(fontes, "seguisb.ttf")));
    });

    // O CSV leva a marca de UTF-8: sem ela o Excel erra os acentos.
    public static void Csv(Window dona, SimuladorVM venda) =>
        Exportar(dona, venda, "simulacao.csv", "Planilha (*.csv)|*.csv", () => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(Exportacao.Csv(venda.Resultado!).TrimStart('\uFEFF'))]);

    public static void Imagem(Window dona, SimuladorVM venda) => Exportar(dona, venda, "grafico.png", "Imagem (*.png)|*.png", () => Grafico(venda, 2));

    public static void CopiarTabela(SimuladorVM venda) => Copiar(venda, venda.TabelaParaColar, "Tabela copiada.");

    public static void CopiarConta(SimuladorVM venda) => Copiar(venda, () => Exportacao.MemoriaEmTexto(venda.DoPeriodo!), "Conta copiada.");

    /// <summary>A resposta e a régua em uma imagem do mesmo tamanho para todo mundo, qualquer que seja a janela.</summary>
    internal static byte[] Grafico(SimuladorVM venda, double escala)
    {
        static TextBlock Escrever(string texto, string estilo)
        {
            var bloco = new TextBlock { Text = texto, Margin = new(0, 0, 0, 4) };
            bloco.SetResourceReference(FrameworkElement.StyleProperty, estilo);
            return bloco;
        }
        var regua = new Regua { Indicador = venda.Indicador, Mensagem = venda.MensagemDoGrafico, Periodo = venda.Periodo, Height = 320 };
        var folha = new Border
        {
            Width = 960,
            Padding = new(24),
            Child = new StackPanel { Children = { Escrever(venda.Resposta, "Frase"), Escrever(venda.ComplementoDaConta, "Suave"), regua } },
        };
        folha.SetResourceReference(Border.BackgroundProperty, "Painel");
        folha.SetResourceReference(TextElement.FontFamilyProperty, "Letra");
        folha.SetResourceReference(TextElement.FontSizeProperty, "LetraCorpo");
        folha.Measure(new(folha.Width, double.PositiveInfinity));
        folha.Arrange(new(folha.DesiredSize));
        folha.UpdateLayout();
        folha.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
        folha.UpdateLayout();
        return Png(folha, folha.ActualWidth, folha.ActualHeight, escala);
    }

    internal static byte[] Png(Visual visual, double largura, double altura, double escala)
    {
        var imagem = new RenderTargetBitmap((int)Math.Round(largura * escala), (int)Math.Round(altura * escala), 96 * escala, 96 * escala, PixelFormats.Pbgra32);
        imagem.Render(visual);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(imagem));
        using var memoria = new MemoryStream();
        png.Save(memoria);
        return memoria.ToArray();
    }

    private static void Copiar(SimuladorVM venda, Func<string> texto, string recado)
    {
        if (!TemOQueExportar(venda))
        {
            return;
        }
        try
        {
            Clipboard.SetText(texto());
            venda.Recado = recado;
        }
        catch (COMException)
        {
            venda.Recado = "Outro programa está usando a área de transferência. Tente de novo.";
        }
    }

    private static void Exportar(Window dona, SimuladorVM venda, string nome, string filtro, Func<byte[]> conteudo)
    {
        if (TemOQueExportar(venda))
        {
            Gravar(dona, venda, nome, filtro, conteudo);
        }
    }

    private static void Gravar(Window dona, SimuladorVM venda, string nome, string filtro, Func<byte[]> conteudo)
    {
        var caixa = new SaveFileDialog { FileName = nome, Filter = filtro };
        if (caixa.ShowDialog(dona) != true)
        {
            return;
        }
        try
        {
            File.WriteAllBytes(caixa.FileName, conteudo());
            venda.Recado = $"Salvo em {Path.GetFileName(caixa.FileName)}.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            venda.Recado = "Não consegui gravar o arquivo. Veja se ele está aberto em outro programa.";
        }
    }

    private static bool TemOQueExportar(SimuladorVM venda)
    {
        venda.EmDia();
        if (!venda.TemConta)
        {
            venda.Recado = "Esta venda não tem conta para exportar.";
        }
        return venda.TemConta;
    }
}
