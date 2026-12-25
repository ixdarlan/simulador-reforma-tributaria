using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Controles;
using Simulador.App.Paginas;
using Simulador.App.Telas;

namespace Simulador.App;

public partial class JanelaPrincipal : Window
{
    private readonly JanelaVM _vm;
    private readonly DispatcherTimer _espera = new() { Interval = TimeSpan.FromMilliseconds(150) };
    private readonly DispatcherTimer _protecao = new() { Interval = TimeSpan.FromSeconds(2) };
    private bool _semPerguntar;

    public JanelaPrincipal(JanelaVM vm)
    {
        _vm = vm;
        Perguntar = pergunta =>
        {
            var janela = new JanelaPergunta(pergunta);
            Mostrar(janela);
            return janela.Resposta;
        };
        ComandoIrPara = new Comando(_ => AbrirIrPara(this, new()));
        ComandoNova = new Comando(_ => Nova(this, new()));
        ComandoAbrir = new Comando(_ => Abrir(this, new()));
        ComandoSalvar = new Comando(_ => Salvar(this, new()));
        ComandoSalvarComo = new Comando(_ => SalvarComo(this, new()));
        ComandoExportar = new Comando(_ => Exportar(this, new()));
        ComandoHipoteses = new Comando(_ => Ir(Pagina.Hipoteses));
        ComandoSobre = new Comando(_ => AbrirSobre(this, new()));
        ComandoParteSeguinte = new Comando(_ => MudarDeParte(1));
        ComandoParteAnterior = new Comando(_ => MudarDeParte(-1));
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
        var resposta = new Anuncio(this, () => vm.Venda.Desatualizado ? vm.Venda.Complemento : vm.Venda.Resposta);
        vm.Venda.PropertyChanged += (_, _) => resposta.Mexeu();
        var busca = new Anuncio(this, () => vm.Venda.Formulario.BuscaEmVoz);
        vm.Venda.Formulario.PropertyChanged += (_, _) => busca.Mexeu();
        vm.Arquivo.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ArquivoVM.Recado) && vm.Arquivo.Recado.Length > 0)
            {
                Leitor.Dizer(this, vm.Arquivo.Recado);
            }
        };
        LevarOFoco(vm.Venda.Hipoteses, nameof(HipotesesVM.Aberta), () => vm.Venda.Hipoteses.Aberta, () => Hipoteses.Voltar);
        LevarOFoco(vm.IrPara, nameof(IrParaVM.Aberto), () => vm.IrPara.Aberto, () => IrPara.Caixa);
        vm.IrPara.DaJanela = SoDaJanela;
        vm.Chegou += (lugar, qual) => Focar(() => Onde(lugar, qual) ?? TituloDaPagina);
        Ampliacao.Aplicar(vm.Preferencias.Zoom);
        Ampliacao.PorTeclas(this, vm.Preferencias);
        vm.Preferencias.PropertyChanged += MudouPreferencia;
        SizeChanged += (_, _) => Medir();
        SourceInitialized += (_, _) => PintarBarraDeTitulo();
        Tema.Mudou += PintarBarraDeTitulo;
        Ampliacao.Mudou += Medir;
        Closed += (_, _) =>
        {
            resposta.Parar();
            busca.Parar();
            vm.Preferencias.PropertyChanged -= MudouPreferencia;
            Tema.Mudou -= PintarBarraDeTitulo;
            Ampliacao.Mudou -= Medir;
        };
    }

    /// <summary>Pergunta se salva antes de fechar. Quem fotografa ou testa a janela responde sem abrir outra.</summary>
    internal Func<string, bool?> Perguntar { get; set; }

    public ICommand ComandoIrPara { get; }

    public ICommand ComandoNova { get; }

    public ICommand ComandoAbrir { get; }

    public ICommand ComandoSalvar { get; }

    public ICommand ComandoSalvarComo { get; }

    public ICommand ComandoExportar { get; }

    public ICommand ComandoHipoteses { get; }

    public ICommand ComandoSobre { get; }

    public ICommand ComandoParteSeguinte { get; }

    public ICommand ComandoParteAnterior { get; }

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
        if (e.Key == Key.Escape && (_vm.IrPara.Aberto || _vm.Venda.Hipoteses.Aberta))
        {
            if (_vm.IrPara.Aberto)
            {
                _vm.IrPara.Aberto = false;
            }
            else
            {
                Ir(Pagina.Hipoteses);
            }
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    // Os campos de texto recusam arquivo por conta própria: a janela responde antes deles.
    protected override void OnPreviewDragOver(DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            (e.Effects, e.Handled) = (DragDropEffects.Copy, true);
        }
        base.OnPreviewDragOver(e);
    }

    protected override void OnPreviewDrop(DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] arquivos)
        {
            _vm.Arquivo.Soltar(arquivos);
            Activate();
            e.Handled = true;
        }
        base.OnPreviewDrop(e);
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
    private void LevarOFoco(Observavel quem, string nome, Func<bool> aberto, Func<FrameworkElement> dentro)
    {
        FrameworkElement? antes = null;
        quem.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nome)
            {
                return;
            }
            if (aberto())
            {
                antes = FocusManager.GetFocusedElement(this) as FrameworkElement;
                Focar(dentro);
            }
            else
            {
                Focar(() => antes is { IsVisible: true } ? antes : TituloDaPagina);
            }
        };
    }

    // A página nova só existe depois que o WPF a monta.
    private void Focar(Func<FrameworkElement> onde) => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
    {
        var quem = onde();
        quem.Focus();
        quem.BringIntoView();
    });

    private FrameworkElement? Onde(Lugar lugar, string qual) => lugar switch
    {
        Lugar.Produto => Conteudo.Dentro<EntradaDaVenda>().FirstOrDefault()?.Busca,
        Lugar.Regua => Conteudo.Dentro<Regua>().FirstOrDefault()?.Escolhida,
        Lugar.Conta => Conteudo.Dentro<ResultadoDaVenda>().FirstOrDefault()?.LinhaAberta,
        Lugar.Hipotese => Hipoteses.Marcada(qual),
        Lugar.Ponto => Conteudo.Dentro<PaginaDosPontos>().FirstOrDefault()?.Linha(qual),
        _ => null,
    };

    /// <summary>F6: menu, topo, entrada (ou hipóteses) e resultado, em roda.</summary>
    internal void MudarDeParte(int passo)
    {
        FrameworkElement?[] todas =
        [
            Lateral, Topo, Hipoteses,
            .. _vm.NaVenda ? [Conteudo.Dentro<EntradaDaVenda>().FirstOrDefault(), Conteudo.Dentro<ResultadoDaVenda>().FirstOrDefault()] : new FrameworkElement?[] { Conteudo },
        ];
        var partes = todas.OfType<FrameworkElement>().Where(p => p.IsVisible).ToList();
        var foco = FocusManager.GetFocusedElement(this) as DependencyObject;
        while (foco is not null and not Visual)
        {
            // Um link é parte do texto, e não um elemento desenhado.
            foco = LogicalTreeHelper.GetParent(foco);
        }
        var agora = partes.FindIndex(p => foco is not null && p.IsAncestorOf(foco));
        partes[(agora + passo + partes.Count) % partes.Count].MoveFocus(new(FocusNavigationDirection.First));
    }

    private void AbrirIrPara(object quem, RoutedEventArgs e) => _vm.IrPara.Aberto = !_vm.IrPara.Aberto;

    private IEnumerable<Destino> SoDaJanela() =>
    [
        Destino.Acao("Abrir…", "Ctrl+O", () => Saidas.Abrir(this, _vm.Arquivo), "arquivo carregar"),
        Destino.Acao("Salvar", "Ctrl+S", () => Saidas.Salvar(this, _vm.Arquivo), "gravar guardar"),
        Destino.Acao("Salvar como…", "Ctrl+Shift+S", () => Saidas.SalvarComo(this, _vm.Arquivo), "gravar guardar copia"),
        .. !_vm.Venda.TemConta ? [] : new[]
        {
            Destino.Acao("Relatório em PDF", null, () => Saidas.Pdf(this, _vm), "exportar imprimir"),
            Destino.Acao("Planilha em CSV", null, () => Saidas.Csv(this, _vm), "exportar excel"),
            Destino.Acao("Imagem do gráfico", null, () => Saidas.Imagem(this, _vm), "exportar png figura"),
            Destino.Acao("Copiar a tabela", null, () => Saidas.CopiarTabela(_vm), "exportar excel colar"),
        },
        Destino.Acao("Preferências", null, () => AbrirPreferencias(this, new()), "opções configurações tema zoom recentes recuperação"),
        Destino.Acao("Sobre o programa", "F1", () => AbrirSobre(this, new()), "ajuda atalhos teclado versão licença"),
    ];

    private void AbrirMenuDaEmpresa(object quem, RoutedEventArgs e)
    {
        var recentes = _vm.Arquivo.Recentes.Caminhos.Select(c => new ArquivoRecente(c)).ToList();
        (Recentes.ItemsSource, Recentes.IsEnabled) = (recentes, recentes.Count > 0);
        // Pasta de rede desligada demora a responder: o menu abre antes.
        recentes.ForEach(r => _ = r.Conferir());
        Descer(Empresa);
    }

    private void AbrirSobre(object quem, RoutedEventArgs e) => Mostrar(new JanelaSobre(_vm.Tabelas.Data));

    private void AbrirPreferencias(object quem, RoutedEventArgs e) => Mostrar(new JanelaPreferencias(_vm.Arquivo));

    internal void Mostrar(JanelaPequena janela)
    {
        janela.Owner = this;
        Ampliacao.PorTeclas(janela, _vm.Preferencias);
        janela.ShowDialog();
    }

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

    private void AbrirExemplo(object quem, RoutedEventArgs e)
    {
        if (quem is FrameworkElement { DataContext: Exemplo exemplo })
        {
            _vm.Arquivo.Abrir(exemplo);
        }
    }

    private void Salvar(object quem, RoutedEventArgs e) => Saidas.Salvar(this, _vm.Arquivo);

    private void SalvarComo(object quem, RoutedEventArgs e) => Saidas.SalvarComo(this, _vm.Arquivo);

    private void Exportar(object quem, RoutedEventArgs e)
    {
        if (_vm.TemOQueExportar)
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

    private void MudouPreferencia(object? quem, PropertyChangedEventArgs e) => Ampliacao.Aplicar(_vm.Preferencias.Zoom);

    private void Medir() => _vm.Medir(ActualWidth / Ampliacao.Atual, ActualHeight / Ampliacao.Atual);

    private void PintarBarraDeTitulo() => BarraDeTitulo.Pintar(this, Tema.Atual);
}
