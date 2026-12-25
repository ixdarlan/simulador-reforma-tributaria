using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Telas;

namespace Simulador.App;

public partial class JanelaPrincipal : Window
{
    private readonly JanelaVM _vm;
    private readonly DispatcherTimer _espera = new() { Interval = TimeSpan.FromMilliseconds(150) };
    private UIElement? _focoAnterior;

    public JanelaPrincipal(JanelaVM vm)
    {
        _vm = vm;
        ComandoAbrir = new Comando(_ => Abrir(this, new()));
        ComandoSalvar = new Comando(_ => Salvar(this, new()));
        ComandoExportar = new Comando(_ => Exportar(this, new()));
        ComandoSobre = new Comando(_ => AbrirSobre(this, new()));
        InitializeComponent();
        DataContext = vm;
        // Dentro de um campo com texto por desfazer, o próprio campo atende antes.
        CommandBindings.Add(new(ApplicationCommands.Undo, Desfazer, (_, e) => e.CanExecute = vm.PodeDesfazer));
        CommandBindings.Add(new(ApplicationCommands.Redo, Refazer, (_, e) => e.CanExecute = vm.PodeRefazer));
        _espera.Tick += (_, _) =>
        {
            _espera.Stop();
            vm.Venda.EmDia();
        };
        vm.Venda.PrecisaCalcular += () =>
        {
            _espera.Stop();
            _espera.Start();
        };
        vm.Venda.Hipoteses.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(HipotesesVM.Aberta))
            {
                LevarOFoco();
            }
        };
        SizeChanged += (_, _) => vm.Largura = ActualWidth;
        SourceInitialized += (_, _) => PintarBarraDeTitulo();
        Tema.Mudou += PintarBarraDeTitulo;
        Closed += (_, _) => Tema.Mudou -= PintarBarraDeTitulo;
    }

    public ICommand ComandoAbrir { get; }

    public ICommand ComandoSalvar { get; }

    public ICommand ComandoExportar { get; }

    public ICommand ComandoSobre { get; }

    public void AbrirArquivo(string caminho) => Saidas.AbrirArquivo(_vm, caminho);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _vm.Venda.Hipoteses.Aberta)
        {
            Ir(Pagina.Hipoteses);
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    // Menu.
    private void Escolher(object quem, RoutedEventArgs e)
    {
        if (quem is FrameworkElement { DataContext: ItemDoMenu item })
        {
            Ir(item.Pagina);
        }
    }

    private void AbrirTabelas(object quem, RoutedEventArgs e) => Ir(Pagina.Tabelas);

    private void Ir(Pagina pagina)
    {
        _vm.Ir(pagina);
        if (pagina != Pagina.Hipoteses)
        {
            Focar(() => TituloDaPagina);
        }
    }

    // Abriu, vai para dentro. Fechou, volta para onde a pessoa estava.
    private void LevarOFoco()
    {
        if (_vm.Venda.Hipoteses.Aberta)
        {
            _focoAnterior = FocusManager.GetFocusedElement(this) as UIElement;
            Focar(() => Hipoteses.Voltar);
        }
        else
        {
            Focar(() => _focoAnterior is { IsVisible: true } antes ? antes : TituloDaPagina);
        }
    }

    // A página nova só existe depois que o WPF a monta.
    private void Focar(Func<UIElement> onde) => Dispatcher.BeginInvoke(DispatcherPriority.Input, () => onde().Focus());

    private void AbrirMenuDaEmpresa(object quem, RoutedEventArgs e) => Descer(Empresa);

    private void AbrirSobre(object quem, RoutedEventArgs e) => new JanelaSobre(_vm.Tabelas.Data) { Owner = this }.ShowDialog();

    private void Desfazer(object quem, RoutedEventArgs e) => _vm.Desfazer();

    private void Refazer(object quem, RoutedEventArgs e) => _vm.Refazer();

    // Arquivo.
    private void Abrir(object quem, RoutedEventArgs e) => Saidas.Abrir(this, _vm);

    private void Salvar(object quem, RoutedEventArgs e) => Saidas.Salvar(this, _vm);

    private void Exportar(object quem, RoutedEventArgs e)
    {
        if (_vm.NaVenda)
        {
            Descer(BotaoExportar);
        }
    }

    private void ExportarPdf(object quem, RoutedEventArgs e) => Saidas.Pdf(this, _vm);

    private void ExportarCsv(object quem, RoutedEventArgs e) => Saidas.Csv(this, _vm);

    private void ExportarImagem(object quem, RoutedEventArgs e) => Saidas.Imagem(this, _vm);

    private void CopiarTabela(object quem, RoutedEventArgs e) => Saidas.CopiarTabela(_vm);

    /// <summary>Abre o menu do botão embaixo dele.</summary>
    private static void Descer(Button botao)
    {
        var menu = botao.ContextMenu!;
        (menu.PlacementTarget, menu.Placement) = (botao, PlacementMode.Bottom);
        menu.IsOpen = true;
    }

    private void PintarBarraDeTitulo() => BarraDeTitulo.Pintar(this, Tema.Atual);
}
