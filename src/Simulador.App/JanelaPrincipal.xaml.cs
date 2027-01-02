using System.ComponentModel;
using System.IO;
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
            Abrir(janela);
            return janela.Resposta;
        };
        Mostrar = janela => janela.ShowDialog();
        EscolherPlanilha = dona => Saidas.EscolherPlanilha(dona, vm.Arquivo);
        vm.Arquivo.AchouPlanilha += Receber;
        vm.Arquivo.PodeTrocar = oQue => !Desistiu(oQue, "trocar");
        ComandoIrPara = new Comando(_ => AbrirIrPara(this, new()));
        ComandoNova = new Comando(_ => Nova(this, new()));
        ComandoAbrir = new Comando(_ => Abrir(this, new()));
        ComandoSalvar = new Comando(_ => Salvar(this, new()));
        ComandoSalvarComo = new Comando(_ => SalvarComo(this, new()));
        ComandoExportar = new Comando(_ => Exportar(this, new()));
        ComandoHipoteses = new Comando(_ => Ir(Pagina.Hipoteses));
        ComandoImportar = new Comando(_ => Ir(Pagina.Importar));
        ComandoSobre = new Comando(_ => AbrirSobre(this, new()));
        ComandoParteSeguinte = new Comando(_ => MudarDeParte(1));
        ComandoParteAnterior = new Comando(_ => MudarDeParte(-1));
        InitializeComponent();
        DataContext = vm;
        // Dentro de um campo com texto por desfazer, o próprio campo atende antes.
        CommandBindings.Add(new(ApplicationCommands.Undo, Desfazer, (_, e) => e.CanExecute = vm.PodeDesfazer));
        CommandBindings.Add(new(ApplicationCommands.Redo, Refazer, (_, e) => e.CanExecute = vm.PodeRefazer));
        _espera.Tick += async (_, _) =>
        {
            _espera.Stop();
            vm.Venda.EmDia();
            if (vm.Ferramenta is AreaVM)
            {
                // A conta da empresa é feita fora da linha da janela. Quem voltou a digitar fica com a da pausa seguinte.
                await vm.Empresa.Adiantar();
                if (_espera.IsEnabled)
                {
                    return;
                }
            }
            vm.Ferramenta?.EmDia();
        };
        vm.Venda.PrecisaCalcular += Esperar;
        foreach (var ferramenta in vm.Ferramentas)
        {
            ferramenta.PrecisaCalcular += Esperar;
        }
        _protecao.Tick += (_, _) =>
        {
            _protecao.Stop();
            vm.Arquivo.Proteger();
        };
        void GuardarDaquiAPouco()
        {
            _protecao.Stop();
            _protecao.Start();
        }
        vm.Venda.Calculou += _ => GuardarDaquiAPouco();
        vm.Empresa.Calculou += GuardarDaquiAPouco;
        vm.Cadastros.Mudou += GuardarDaquiAPouco;
        var resposta = new Anuncio(this, () => vm.Desatualizado ? vm.Complemento : vm.Resposta);
        FormularioVM Formulario() => vm.Ferramenta?.Formulario ?? vm.Venda.Formulario;
        var busca = new Anuncio(this, () => Formulario().BuscaEmVoz);
        foreach (var conta in vm.Ferramentas.Prepend<Observavel>(vm.Venda))
        {
            conta.PropertyChanged += (_, _) => resposta.Mexeu();
        }
        foreach (var formulario in vm.Ferramentas.Select(f => f.Formulario).OfType<FormularioVM>().Prepend(vm.Venda.Formulario))
        {
            formulario.PropertyChanged += (_, _) => busca.Mexeu();
        }
        vm.Arquivo.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ArquivoVM.Recado) && vm.Arquivo.Recado.Length > 0)
            {
                Leitor.Dizer(this, vm.Arquivo.Recado);
            }
        };
        foreach (var hipoteses in new[] { vm.Venda.Hipoteses, vm.Comparar.Hipoteses, vm.Empresa.Hipoteses })
        {
            LevarOFoco(hipoteses, nameof(HipotesesVM.Aberta), () => hipoteses.Aberta, () => Hipoteses.Voltar);
        }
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

    /// <summary>Pergunta se salva antes de fechar ou de trocar. Quem fotografa ou testa a janela responde sem abrir outra.</summary>
    internal Func<string, bool?> Perguntar { get; set; }

    /// <summary>Mostra uma janela pequena e espera. Quem testa olha dentro dela sem parar ali.</summary>
    internal Action<JanelaPequena> Mostrar { get; set; }

    internal Func<Window, string?> EscolherPlanilha { get; set; }

    public ICommand ComandoIrPara { get; }

    public ICommand ComandoNova { get; }

    public ICommand ComandoAbrir { get; }

    public ICommand ComandoSalvar { get; }

    public ICommand ComandoSalvarComo { get; }

    public ICommand ComandoExportar { get; }

    public ICommand ComandoHipoteses { get; }

    public ICommand ComandoImportar { get; }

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
        _vm.Comparar.EmDia();
        _vm.Empresa.EmDia();
        if (e.Cancel || _semPerguntar)
        {
            return;
        }
        e.Cancel = Enum.GetValues<Trabalho>().Any(t => Desistiu(t, "fechar"));
    }

    private bool Desistiu(Trabalho oQue, string antesDe) => oQue switch
    {
        Trabalho.Venda => _vm.Arquivo.TemMudancas && Desistiu(_vm.Arquivo.Nome, $"Salvar esta venda antes de {antesDe}?", () => Saidas.SalvarVenda(this, _vm.Arquivo)),
        Trabalho.Comparacao => _vm.Comparar.FaltaSalvar && Desistiu(Path.GetFileName(_vm.Comparar.Caminho) ?? "", $"Salvar a comparação antes de {antesDe}?", () => Saidas.SalvarComparacao(this, _vm)),
        Trabalho.Empresa => _vm.Empresa.TemMudancas && Desistiu(_vm.Empresa.NomeDoArquivo, $"Salvar esta empresa antes de {antesDe}?", () => Saidas.SalvarEmpresa(this, _vm)),
        Trabalho.Cadastros => _vm.Cadastros.TemMudancas && Desistiu(_vm.Cadastros.NomeDoArquivo, $"Salvar a lista de produtos antes de {antesDe}?", () => Saidas.SalvarCadastros(this, _vm)),
        _ => throw new ArgumentOutOfRangeException(nameof(oQue)),
    };

    // Cancelou, ou disse que sim e não salvou.
    private bool Desistiu(string nome, string semNome, Func<bool> salvar) => Perguntar(nome.Length > 0 ? $"Salvar as mudanças em {nome}?" : semNome) switch
    {
        true => !salvar(),
        false => false,
        null => true,
    };

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _espera.Stop();
        _protecao.Stop();
        _vm.Importar.Cancelar();
        if (!_semPerguntar)
        {
            _vm.Arquivo.Fechar();
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && (_vm.IrPara.Aberto || _vm.MenuAberto || _vm.Hipoteses.Aberta))
        {
            if (_vm.IrPara.Aberto)
            {
                _vm.IrPara.Aberto = false;
            }
            else if (_vm.MenuAberto)
            {
                _vm.MenuAberto = false;
                Focar(() => BotaoDoMenu);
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
            Activate();
            // Uma pergunta aberta aqui dentro travaria a pasta de onde o arquivo veio.
            Dispatcher.BeginInvoke(() =>
            {
                if (arquivos is [var um] && um.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && File.Exists(um))
                {
                    _ = _vm.Arquivo.AbrirSemTravar(um);
                }
                else
                {
                    _vm.Arquivo.Soltar(arquivos);
                }
            });
            e.Handled = true;
        }
        base.OnPreviewDrop(e);
    }

    // Menu.

    // Na janela estreita: os nomes por cima da página, até a pessoa escolher ou sair.
    private void AbrirMenuDePaginas(object quem, RoutedEventArgs e)
    {
        _vm.MenuAberto = true;
        Focar(() => Itens.Dentro<Button>().FirstOrDefault(b => b.DataContext is ItemDoMenu { Aberta: true }) ?? Empresa);
    }

    // Clicar ou levar o foco para a página fecha o menu. Lista suspensa e menu do Windows ficam fora da árvore da janela.
    private void FecharMenuSeSaiu(object quem)
    {
        if (_vm.MenuAberto && quem is Visual parte && IsAncestorOf(parte) && !Lateral.IsAncestorOf(parte))
        {
            _vm.MenuAberto = false;
        }
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        FecharMenuSeSaiu(e.OriginalSource);
        base.OnPreviewMouseDown(e);
    }

    protected override void OnPreviewGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        FecharMenuSeSaiu(e.NewFocus);
        base.OnPreviewGotKeyboardFocus(e);
    }

    // O cartão do IBS só ocupa o pé do menu quando as páginas cabem inteiras acima dele.
    private double _alturaDoCartao;

    private void AjustarCartaoDoMenu(object quem, ScrollChangedEventArgs e)
    {
        var sobra = RolagemDoMenu.ViewportHeight - RolagemDoMenu.ExtentHeight;
        if (sobra < 0 && CartaoDoMenu.Visibility == Visibility.Visible && CartaoDoMenu.ActualHeight > 0)
        {
            _alturaDoCartao = CartaoDoMenu.ActualHeight;
            CartaoDoMenu.Visibility = Visibility.Collapsed;
        }
        else if (CartaoDoMenu.Visibility == Visibility.Collapsed && sobra >= _alturaDoCartao)
        {
            CartaoDoMenu.Visibility = Visibility.Visible;
        }
    }

    private void Escolher(object quem, RoutedEventArgs e)
    {
        if (quem is FrameworkElement { DataContext: ItemDoMenu item })
        {
            Ir(item.Pagina);
        }
    }

    private void Importar(object quem, RoutedEventArgs e) => Ir(Pagina.Importar);

    private void SomarNotas(object quem, RoutedEventArgs e)
    {
        Ir(Pagina.Importar);
        Saidas.ImportarPastaDeNotas(this, _vm.Importar);
    }

    private void AbrirNota(object quem, RoutedEventArgs e)
    {
        Ir(Pagina.Nota);
        Saidas.AbrirNota(this, _vm.Arquivo, _vm.Nota);
    }

    private void AbrirPrecos(object quem, RoutedEventArgs e) => Ir(Pagina.Precos);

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
            .. Conteudo.Dentro<PaginaDaConta>().FirstOrDefault() is { } pagina ? [pagina.Entrada, pagina.Resultado] : new FrameworkElement?[] { Conteudo },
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
        Destino.Acao("Salvar", "Ctrl+S", () => Saidas.Salvar(this, _vm), "gravar guardar"),
        Destino.Acao("Salvar como…", "Ctrl+Shift+S", () => Saidas.SalvarComo(this, _vm), "gravar guardar copia"),
        .. DaLista(),
        .. DaConta(),
        Destino.Acao("Preferências", null, () => AbrirPreferencias(this, new()), "opções configurações tema zoom recentes recuperação"),
        Destino.Acao("Sobre o programa", "F1", () => AbrirSobre(this, new()), "ajuda atalhos teclado versão licença"),
    ];

    // Vale para a lista da página aberta. Fora delas, leva a uma que recebe planilha.
    private IEnumerable<Destino> DaLista()
    {
        void Na(Action<ListaDaPlanilha> fazer)
        {
            if (_vm.ListaDaPlanilha() is null)
            {
                _vm.IrAPagina(_vm.Empresa.Aberta ? Pagina.Vendas : Pagina.Cadastros);
            }
            fazer(_vm.ListaDaPlanilha()!);
        }
        yield return Destino.Acao("Abrir planilha", null, () => Na(AbrirPlanilha), "planilha", "excel", "csv", "xlsx importar colunas lista produtos");
        yield return Destino.Acao("Abrir nota fiscal", null, () => AbrirNota(this, new()), "xml nfe nf-e danfe nota");
        yield return Destino.Acao("Tabela de preços novos", null, () => Ir(Pagina.Precos), "lista loja cardápio etiqueta preço novo ncm");
        yield return Destino.Acao("Somar uma pasta de notas", null, () => SomarNotas(this, new()), "xml nfe nf-e mês pasta notas importar");
        yield return Destino.Acao("Colar do Excel", null, () => Na(Colar), "planilha copiar lista produtos colunas");
    }

    // Nas páginas sem conta, o que sai é a venda aberta.
    private IEnumerable<Destino> DaConta()
    {
        if (_vm.Ferramenta is { } f ? f.TemPdf : _vm.Venda.TemConta && _vm.Pagina != Pagina.Cadastros)
        {
            yield return Destino.Acao("Relatório em PDF", null, () => Saidas.Pdf(this, _vm), "exportar imprimir");
        }
        if (_vm.TemOQueSair)
        {
            yield return Destino.Acao("Planilha em CSV", null, () => Saidas.Csv(this, _vm), "exportar excel");
            if (_vm.TemTodosOsPeriodos)
            {
                yield return Destino.Acao("Todos os períodos (CSV)", null, () => Saidas.TodosOsPeriodos(this, _vm), "exportar excel transição empresa");
            }
            if (_vm.TemGrafico)
            {
                yield return Destino.Acao("Imagem do gráfico", null, () => Saidas.Imagem(this, _vm), "exportar png figura");
            }
            yield return Destino.Acao("Copiar a tabela", null, () => Saidas.CopiarTabela(_vm), "exportar excel colar");
        }
    }

    private void AbrirMenuDaEmpresa(object quem, RoutedEventArgs e)
    {
        var recentes = _vm.Arquivo.Recentes.Caminhos.Select(c => new ArquivoRecente(c)).ToList();
        (Recentes.ItemsSource, Recentes.IsEnabled) = (recentes, recentes.Count > 0);
        // Pasta de rede desligada demora a responder: o menu abre antes.
        recentes.ForEach(r => _ = r.Conferir());
        Descer(Empresa);
    }

    private void AbrirSobre(object quem, RoutedEventArgs e) => Abrir(new JanelaSobre(_vm.Tabelas.Data));

    private void AbrirPreferencias(object quem, RoutedEventArgs e) => Abrir(new JanelaPreferencias(_vm.Arquivo));

    internal void Abrir(JanelaPequena janela)
    {
        janela.Owner = this;
        Ampliacao.PorTeclas(janela, _vm.Preferencias);
        Mostrar(janela);
    }

    /// <summary>Pergunta qual é a planilha e abre a janela de escolher as colunas.</summary>
    internal void AbrirPlanilha(ListaDaPlanilha lista)
    {
        if (EscolherPlanilha(this) is { } caminho)
        {
            AbrirPlanilha(lista, vm => vm.Abrir(caminho));
        }
    }

    /// <summary>Com alguma dúvida, ou com itens na lista, a pessoa confere antes. Sem nenhuma, entra direto.</summary>
    internal void Colar(ListaDaPlanilha lista)
    {
        if (Saidas.Copiado(_vm.Arquivo) is { } texto)
        {
            Colar(lista, texto);
        }
    }

    internal void Colar(ListaDaPlanilha lista, string texto)
    {
        if (PlanilhaVM.PedeConferir(lista, texto))
        {
            AbrirPlanilha(lista, vm => vm.Colar(texto));
            return;
        }
        var recado = lista.Colar(texto);
        // A conta refeita apaga o recado: primeiro ela.
        _vm.Empresa.EmDia();
        _vm.Arquivo.Recado = recado;
    }

    // Um arquivo solto na janela, ou aberto por Abrir.
    private void Receber(string caminho)
    {
        if (_vm.Pagina == Pagina.Precos)
        {
            _vm.Precos.Abrir(caminho);
        }
        else if (_vm.ListaDaPlanilha() is { } lista)
        {
            AbrirPlanilha(lista, vm => vm.Abrir(caminho));
        }
        else
        {
            _vm.Arquivo.Recado = "É uma planilha. Abra antes a página que vai recebê-la: Vendas, Compras, Estoque, Contratos ou Cadastros.";
        }
    }

    private void AbrirPlanilha(ListaDaPlanilha lista, Func<PlanilhaVM, Task> comecar)
    {
        var vm = new PlanilhaVM(lista, _vm.Arquivo.Colunas);
        // Depois que a janela fechar: a página muda.
        vm.PediuSped += () => Dispatcher.BeginInvoke(() =>
        {
            _vm.IrAPagina(Pagina.Importar);
            _ = _vm.Importar.Ler([vm.Caminho]);
        });
        vm.PediuNota += () => Dispatcher.BeginInvoke(() =>
        {
            _vm.IrAPagina(Pagina.Nota);
            _ = _vm.Nota.Abrir(vm.Caminho);
        });
        _ = comecar(vm);
        Abrir(new JanelaPlanilha(vm, EscolherPlanilha));
        if (vm.Recado.Length > 0)
        {
            _vm.Arquivo.Recado = vm.Recado;
        }
    }

    private void Desfazer(object quem, RoutedEventArgs e) => _vm.Desfazer();

    private void Refazer(object quem, RoutedEventArgs e) => _vm.Refazer();

    private void Recuperar(object quem, RoutedEventArgs e) => _vm.Arquivo.Recuperar();

    private void Descartar(object quem, RoutedEventArgs e) => _vm.Arquivo.Descartar();

    // Arquivo.
    private void Nova(object quem, RoutedEventArgs e) => _vm.Arquivo.Nova();

    private void NovaEmpresa(object quem, RoutedEventArgs e) => _vm.NovaEmpresa();

    private void AbrirEmpresaDeExemplo(object quem, RoutedEventArgs e) => _vm.Arquivo.Abrir(Exemplo.Loja);

    private void Abrir(object quem, RoutedEventArgs e) => Saidas.Abrir(this, _vm.Arquivo);

    private void AbrirRecente(object quem, RoutedEventArgs e)
    {
        if (quem is FrameworkElement { DataContext: ArquivoRecente recente })
        {
            _ = _vm.Arquivo.AbrirSemTravar(recente);
        }
    }

    private void AbrirExemplo(object quem, RoutedEventArgs e)
    {
        if (quem is FrameworkElement { DataContext: Exemplo exemplo })
        {
            _vm.Arquivo.Abrir(exemplo);
        }
    }

    private void Salvar(object quem, RoutedEventArgs e) => Saidas.Salvar(this, _vm);

    private void SalvarComo(object quem, RoutedEventArgs e) => Saidas.SalvarComo(this, _vm);

    private void Exportar(object quem, RoutedEventArgs e)
    {
        if (_vm.TemOQueExportar)
        {
            Descer(BotaoExportar);
        }
    }

    private void ExportarPdf(object quem, RoutedEventArgs e) => Saidas.Pdf(this, _vm);

    private void ExportarCsv(object quem, RoutedEventArgs e) => Saidas.Csv(this, _vm);

    private void ExportarTodosOsPeriodos(object quem, RoutedEventArgs e) => Saidas.TodosOsPeriodos(this, _vm);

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

    private void Esperar()
    {
        _espera.Stop();
        _espera.Start();
    }

    private void Medir() => _vm.Medir(ActualWidth / Ampliacao.Atual, ActualHeight / Ampliacao.Atual);

    private void PintarBarraDeTitulo() => BarraDeTitulo.Pintar(this, Tema.Atual);
}
