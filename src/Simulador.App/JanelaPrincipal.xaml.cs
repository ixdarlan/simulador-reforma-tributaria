using System.ComponentModel;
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
    private readonly DispatcherTimer _protecao = new() { Interval = TimeSpan.FromSeconds(2) };
    private UIElement? _focoAnterior;
    private bool _semPerguntar;

    public JanelaPrincipal(JanelaVM vm)
    {
        _vm = vm;
        Perguntar = pergunta =>
        {
            var janela = new JanelaPergunta(pergunta) { Owner = this };
            janela.ShowDialog();
            return janela.Resposta;
        };
        ComandoNova = new Comando(_ => Nova(this, new()));
        ComandoAbrir = new Comando(_ => Abrir(this, new()));
        ComandoSalvar = new Comando(_ => Salvar(this, new()));
        ComandoSalvarComo = new Comando(_ => SalvarComo(this, new()));
        ComandoExportar = new Comando(_ => Exportar(this, new()));
        ComandoSobre = new Comando(_ => AbrirSobre(this, new()));
        InitializeComponent();
        DataContext = vm;
        // Dentro de um campo com texto por desfazer, o próprio campo atende antes.
        CommandBindings.Add(new(ApplicationCommands.Undo, Desfazer, (_, e) => e.CanExecute = vm.Arquivo.PodeDesfazer));
        CommandBindings.Add(new(ApplicationCommands.Redo, Refazer, (_, e) => e.CanExecute = vm.Arquivo.PodeRefazer));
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
        _protecao.Tick += (_, _) =>
        {
            _protecao.Stop();
            vm.Arquivo.Proteger();
        };
        vm.Venda.Calculou += _ =>
        {
            _protecao.Stop();
            _protecao.Start();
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

    /// <summary>Pergunta se salva antes de fechar. Quem fotografa ou testa a janela responde sem abrir outra.</summary>
    internal Func<string, bool?> Perguntar { get; set; }

    public ICommand ComandoNova { get; }

    public ICommand ComandoAbrir { get; }

    public ICommand ComandoSalvar { get; }

    public ICommand ComandoSalvarComo { get; }

    public ICommand ComandoExportar { get; }

    public ICommand ComandoSobre { get; }

    /// <summary>O Windows está desligando ou trocando de usuário: guarda a venda e fecha sem perguntar.</summary>
    public void FimDeSessao()
    {
        _semPerguntar = true;
        _vm.Arquivo.Proteger();
        _vm.Arquivo.Cair();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        _vm.Venda.EmDia();
        if (e.Cancel || _semPerguntar || !_vm.Arquivo.TemMudancas)
        {
            return;
        }
        var pergunta = _vm.Arquivo.Nome is { Length: > 0 } nome ? $"Salvar as mudanças em {nome}?" : "Salvar esta venda antes de fechar?";
        e.Cancel = Perguntar(pergunta) switch
        {
            true => !Saidas.Salvar(this, _vm.Arquivo),
            false => false,
            null => true,
        };
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _espera.Stop();
        _protecao.Stop();
        if (!_semPerguntar)
        {
            _vm.Arquivo.Fechar();
        }
    }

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

    private void AbrirMenuDaEmpresa(object quem, RoutedEventArgs e)
    {
        var recentes = _vm.Arquivo.Recentes.Caminhos.Select(c => new ArquivoRecente(c)).ToList();
        (Recentes.ItemsSource, Recentes.IsEnabled) = (recentes, recentes.Count > 0);
        // Pasta de rede desligada demora a responder: o menu abre antes.
        recentes.ForEach(r => _ = r.Conferir());
        Descer(Empresa);
    }

    private void AbrirSobre(object quem, RoutedEventArgs e) => new JanelaSobre(_vm.Tabelas.Data) { Owner = this }.ShowDialog();

    private void AbrirPreferencias(object quem, RoutedEventArgs e) => new JanelaPreferencias(_vm.Arquivo) { Owner = this }.ShowDialog();

    private void Desfazer(object quem, RoutedEventArgs e) => _vm.Arquivo.Desfazer();

    private void Refazer(object quem, RoutedEventArgs e) => _vm.Arquivo.Refazer();

    private void Recuperar(object quem, RoutedEventArgs e) => _vm.Arquivo.Recuperar();

    private void Descartar(object quem, RoutedEventArgs e) => _vm.Arquivo.Descartar();

    // Arquivo.
    private void Nova(object quem, RoutedEventArgs e) => _vm.Arquivo.Nova();

    private void Abrir(object quem, RoutedEventArgs e) => Saidas.Abrir(this, _vm.Arquivo);

    private void AbrirRecente(object quem, RoutedEventArgs e)
    {
        if (quem is FrameworkElement { DataContext: ArquivoRecente recente })
        {
            _vm.Arquivo.Abrir(recente);
        }
    }

    private void Salvar(object quem, RoutedEventArgs e) => Saidas.Salvar(this, _vm.Arquivo);

    private void SalvarComo(object quem, RoutedEventArgs e) => Saidas.SalvarComo(this, _vm.Arquivo);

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
