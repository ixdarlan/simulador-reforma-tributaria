using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Threading;
using Microsoft.Win32;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.App.Temas;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App;

public partial class JanelaPrincipal : Window
{
    private const string FiltroDeCaso = "Simulação (*.json)|*.json";

    private readonly SimuladorVM _vm;
    private readonly DispatcherTimer _espera = new() { Interval = TimeSpan.FromMilliseconds(150) };
    private IInputElement? _focoAnterior;

    public JanelaPrincipal(SimuladorVM vm)
    {
        _vm = vm;
        ComandoAbrir = new Comando(_ => Abrir(this, new()));
        ComandoSalvar = new Comando(_ => Salvar(this, new()));
        ComandoExportar = new Comando(_ => Exportar(this, new()));
        ComandoSobre = new Comando(_ => AbrirSobre(this, new()));
        InitializeComponent();
        DataContext = vm;
        _espera.Tick += (_, _) => CalcularJa();
        vm.PrecisaCalcular += () =>
        {
            _espera.Stop();
            _espera.Start();
        };
        SizeChanged += (_, _) => ColunaDoFormulario.Width = new(ActualWidth < 1100 ? 280 : 340);
        SourceInitialized += (_, _) => PintarBarraDeTitulo();
        Tema.Mudou += PintarBarraDeTitulo;
        Closed += (_, _) => Tema.Mudou -= PintarBarraDeTitulo;
    }

    public ICommand ComandoAbrir { get; }

    public ICommand ComandoSalvar { get; }

    public ICommand ComandoExportar { get; }

    public ICommand ComandoSobre { get; }

    public void AbrirArquivo(string caminho)
    {
        try
        {
            _vm.Abrir(File.ReadAllText(caminho));
            _espera.Stop();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _vm.Recado = ArquivoDeCaso.NaoAbriu;
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _vm.Painel != Painel.Nenhum)
        {
            FecharPainel(this, new());
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    private void CalcularJa()
    {
        _espera.Stop();
        _vm.Calcular();
    }

    // Arquivo.
    private void Abrir(object quem, RoutedEventArgs e)
    {
        var caixa = new OpenFileDialog { Filter = FiltroDeCaso, Title = "Abrir simulação" };
        if (caixa.ShowDialog(this) == true)
        {
            AbrirArquivo(caixa.FileName);
        }
    }

    private void Salvar(object quem, RoutedEventArgs e) => Gravar("simulacao.json", FiltroDeCaso, () => System.Text.Encoding.UTF8.GetBytes(_vm.ParaSalvar()));

    private void Exportar(object quem, RoutedEventArgs e)
    {
        var menu = BotaoExportar.ContextMenu!;
        (menu.PlacementTarget, menu.Placement) = (BotaoExportar, PlacementMode.Bottom);
        menu.IsOpen = true;
    }

    private void ExportarPdf(object quem, RoutedEventArgs e) => Gravar("simulacao.pdf", "PDF (*.pdf)|*.pdf", () =>
    {
        var fontes = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        return _vm.Pdf(DateTime.Now, File.ReadAllBytes(Path.Combine(fontes, "segoeui.ttf")), File.ReadAllBytes(Path.Combine(fontes, "seguisb.ttf")));
    });

    // O CSV leva a marca de UTF-8: sem ela o Excel erra os acentos.
    private void ExportarCsv(object quem, RoutedEventArgs e) =>
        Gravar("simulacao.csv", "Planilha (*.csv)|*.csv", () => [.. System.Text.Encoding.UTF8.GetPreamble(), .. System.Text.Encoding.UTF8.GetBytes(Exportacao.Csv(_vm.Resultado!).TrimStart('\uFEFF'))]);

    private void ExportarImagem(object quem, RoutedEventArgs e) => Gravar("grafico.png", "Imagem (*.png)|*.png", () => ImagemDoGrafico(2));

    private void CopiarTabela(object quem, RoutedEventArgs e) => Copiar(() => _vm.TabelaParaColar(), "Tabela copiada.");

    private void CopiarMemoria(object quem, RoutedEventArgs e) => Copiar(() => Exportacao.MemoriaEmTexto(_vm.DoPeriodo!), "Memória copiada.");

    private void Copiar(Func<string> texto, string recado)
    {
        if (!TemOQueExportar())
        {
            return;
        }
        try
        {
            Clipboard.SetText(texto());
            _vm.Recado = recado;
        }
        catch (COMException)
        {
            _vm.Recado = "Outro programa está usando a área de transferência. Tente de novo.";
        }
    }

    private void Gravar(string nome, string filtro, Func<byte[]> conteudo)
    {
        if (!TemOQueExportar() && !nome.EndsWith(".json", StringComparison.Ordinal))
        {
            return;
        }
        var caixa = new SaveFileDialog { FileName = nome, Filter = filtro };
        if (caixa.ShowDialog(this) != true)
        {
            return;
        }
        try
        {
            File.WriteAllBytes(caixa.FileName, conteudo());
            _vm.Recado = $"Salvo em {Path.GetFileName(caixa.FileName)}.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _vm.Recado = "Não consegui gravar o arquivo. Veja se ele está aberto em outro programa.";
        }
    }

    // O que se exporta é sempre o que está digitado, e não a conta de um instante atrás.
    private bool TemOQueExportar()
    {
        if (_espera.IsEnabled)
        {
            CalcularJa();
        }
        if (!_vm.TemConta)
        {
            _vm.Recado = "Esta venda não tem conta para exportar.";
        }
        return _vm.TemConta;
    }

    /// <summary>A frase, a régua e a legenda em uma imagem.</summary>
    internal byte[] ImagemDoGrafico(double escala)
    {
        const double margem = 24;
        var largura = Grafico.ActualWidth + 2 * margem;
        var frase = Controles.Tinta.Texto(this, _vm.Frase, 18, "Texto");
        frase.MaxTextWidth = Grafico.ActualWidth;
        var altura = margem * 2 + frase.Height + 14 + Grafico.ActualHeight + 8 + Legenda.ActualHeight;
        var desenho = new DrawingVisual();
        using (var dc = desenho.RenderOpen())
        {
            dc.DrawRectangle(Controles.Tinta.Pincel(this, "Painel"), null, new(0, 0, largura, altura));
            dc.DrawText(frase, new(margem, margem));
            var y = margem + frase.Height + 14;
            foreach (var parte in new FrameworkElement[] { Grafico, Legenda })
            {
                var onde = VisualTreeHelper.GetOffset(parte);
                var pincel = new VisualBrush(parte) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new(onde.X, onde.Y, parte.ActualWidth, parte.ActualHeight) };
                dc.DrawRectangle(pincel, null, new(margem, y, parte.ActualWidth, parte.ActualHeight));
                y += parte.ActualHeight + 8;
            }
        }
        return Png(desenho, largura, altura, escala);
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

    // Formulário.
    private void VoltarIcms(object quem, RoutedEventArgs e) => _vm.Formulario.VoltarAoPadraoDoEstado();

    private void TirarProduto(object quem, RoutedEventArgs e)
    {
        _vm.Formulario.Produto = null;
        Busca.Focus();
    }

    private void TeclaNaBusca(object quem, KeyEventArgs e)
    {
        if (e.Key == Key.Down && Achados.Items.Count > 0)
        {
            Achados.SelectedIndex = 0;
            (Achados.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && Achados.Items.Count > 0)
        {
            Escolher(Achados.Items[0]);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && Busca.Text.Length > 0)
        {
            _vm.Formulario.TextoDaBusca = "";
            e.Handled = true;
        }
    }

    private void TeclaNoAchado(object quem, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space)
        {
            Escolher(Achados.SelectedItem);
            Busca.Focus();
            e.Handled = true;
        }
    }

    private void CliqueNoAchado(object quem, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(Achados, (DependencyObject)e.OriginalSource) is ListBoxItem item)
        {
            Escolher(item.DataContext);
        }
    }

    private void Escolher(object? achado)
    {
        if (achado is ProdutoEncontrado p)
        {
            _vm.Formulario.Produto = p;
        }
    }

    private void AlternarPeriodos(object quem, RoutedEventArgs e) => _vm.TodosOsPeriodos = !_vm.TodosOsPeriodos;

    // Painéis.
    private void AbrirHipoteses(object quem, RoutedEventArgs e) => Mostrar(Painel.Hipoteses, PainelHipoteses, FecharHipoteses);

    private void AbrirSobre(object quem, RoutedEventArgs e) => Mostrar(Painel.Sobre, PainelSobre, FecharSobre);

    private void AbrirTabelas(object quem, RoutedEventArgs e)
    {
        Mostrar(Painel.Tabelas, null, BuscaNasTabelas);
        if (_vm.TabelasAntigas)
        {
            ProcurarVersao(quem, e);
        }
    }

    private void Mostrar(Painel painel, FrameworkElement? desliza, IInputElement foco)
    {
        if (_vm.Painel == painel)
        {
            FecharPainel(this, new());
            return;
        }
        if (_vm.Painel == Painel.Nenhum)
        {
            _focoAnterior = Keyboard.FocusedElement;
        }
        _vm.Painel = painel;
        Corpo.IsEnabled = painel == Painel.Hipoteses;
        if (desliza is not null && SystemParameters.ClientAreaAnimation)
        {
            var mover = new TranslateTransform();
            desliza.RenderTransform = mover;
            mover.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(desliza.Width, 0, TimeSpan.FromMilliseconds(160)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => foco.Focus());
    }

    private void FecharPainel(object quem, RoutedEventArgs e)
    {
        _vm.Painel = Painel.Nenhum;
        Corpo.IsEnabled = true;
        _focoAnterior?.Focus();
    }

    private void VoltarHipoteses(object quem, RoutedEventArgs e) => _vm.Hipoteses.VoltarAoPadrao();

    private void ProcurarVersao(object quem, RoutedEventArgs e) => Modelos.AbrirNoNavegador(SimuladorVM.Versoes);

    private void AbrirLigacao(object quem, RequestNavigateEventArgs e) => Modelos.AbrirNoNavegador(e.Uri.AbsoluteUri);

    // A barra de título acompanha o tema do conteúdo.
    private void PintarBarraDeTitulo()
    {
        var alca = new WindowInteropHelper(this).Handle;
        if (alca != 0 && TryFindResource("Fundo") is SolidColorBrush fundo)
        {
            var escuro = fundo.Color.R < 128 ? 1 : 0;
            _ = DwmSetWindowAttribute(alca, 20, ref escuro, sizeof(int));
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint janela, int atributo, ref int valor, int tamanho);
}
