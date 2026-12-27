using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Simulador.App.Base;
using Simulador.App.Controles;

namespace Simulador.App.Testes;

public sealed class ComponentesTestes
{
    /// <summary>Estado que o modelo não declara é estado que a pessoa não vê.</summary>
    [Theory]
    [InlineData("BotaoPrincipal")]
    [InlineData("Comum")]
    [InlineData("Decisao")]
    [InlineData("DeIcone")]
    [InlineData("Ligacao")]
    public void Todo_botao_tem_todos_os_estados(string estilo) => Palco.Rodar(() =>
        TemEstados(new Button { Content = "Salvar", Style = Estilo(estilo) }, "Normal", "MouseOver", "Pressed", "Disabled"));

    [Fact]
    public void Todo_campo_e_opcao_tem_os_estados() => Palco.Rodar(() =>
    {
        TemEstados(new TextBox(), "Normal", "MouseOver", "Focused", "Unfocused", "Disabled");
        TemEstados(new ComboBox(), "Normal", "MouseOver", "Focused", "Unfocused", "Disabled");
        TemEstados(new RadioButton(), "Normal", "MouseOver", "Pressed", "Disabled");
        TemEstados(new CheckBox(), "Normal", "MouseOver", "Pressed", "Disabled");
        TemEstados(new TabItem(), "Normal", "MouseOver", "Disabled");
        TemEstados(new ListBoxItem(), "Normal", "MouseOver", "Disabled");
    });

    /// <summary>A área de clique mínima das WCAG 2.2 (2.5.8).</summary>
    [Theory]
    [InlineData("BotaoPrincipal")]
    [InlineData("Comum")]
    [InlineData("Discreto")]
    [InlineData("DeIcone")]
    [InlineData("Ligacao")]
    public void Todo_botao_tem_pelo_menos_24_px_de_area_de_clique(string estilo) => Palco.Rodar(() =>
    {
        var botao = new Button { Content = "a", Style = Estilo(estilo), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };

        Palco.Montar(new Border { Child = botao });

        Assert.True(botao.ActualHeight >= 24 && botao.ActualWidth >= 24, $"{estilo}: {botao.ActualWidth} x {botao.ActualHeight}");
    });

    /// <summary>Caixas e opções também: com texto de uma linha, e sem texto, como a caixa de cada linha da planilha.</summary>
    [Theory]
    [InlineData("a")]
    [InlineData(null)]
    public void Toda_caixa_e_opcao_tem_pelo_menos_24_px_de_area_de_clique(string? texto) => Palco.Rodar(() =>
    {
        foreach (var controle in new ToggleButton[] { new CheckBox(), new RadioButton() })
        {
            (controle.Content, controle.HorizontalAlignment, controle.VerticalAlignment) = (texto, HorizontalAlignment.Left, VerticalAlignment.Top);

            Palco.Montar(new Border { Child = controle });

            Assert.True(controle.ActualHeight >= 24 && controle.ActualWidth >= 24, $"{controle.GetType().Name}: {controle.ActualWidth} x {controle.ActualHeight}");
        }
    });

    private static Style Estilo(string nome) => (Style)Application.Current.FindResource(nome);

    private static void TemEstados(Control controle, params string[] estados)
    {
        // Sem um pai, o WPF não aplica o estilo do tipo.
        Palco.Montar(new Border { Child = controle });
        Assert.All(estados, e => Assert.True(VisualStateManager.GoToState(controle, e, false), $"{controle.GetType().Name} não tem o estado {e}"));
    }

    [Fact]
    public void Erro_no_campo_pinta_a_linha_e_vai_para_o_leitor_de_tela() => Palco.Rodar(() =>
    {
        var caixa = new TextBox { Text = "abc" };
        var linha = Palco.Montar(new Campo { Nome = "Valor", Content = caixa });
        Border Marca() => (Border)caixa.Template.FindName("erro", caixa);
        Assert.Equal(("Valor", Visibility.Collapsed), (AutomationProperties.GetName(caixa), Marca().Visibility));

        linha.Erro = "Não entendi este número. Exemplo: 1.234,56.";
        linha.UpdateLayout();
        Assert.Equal((linha.Erro, Visibility.Visible), (AutomationProperties.GetHelpText(caixa), Marca().Visibility));
        Assert.Contains(Palco.Dentro<TextBlock>(linha), t => t.Text == linha.Erro && t.IsVisible | t.Visibility == Visibility.Visible);

        linha.Erro = "";
        linha.UpdateLayout();
        Assert.Equal(("", Visibility.Collapsed), (AutomationProperties.GetHelpText(caixa), Marca().Visibility));
    });

    [Fact]
    public void Nome_ja_escrito_no_campo_fica() => Palco.Rodar(() =>
    {
        var caixa = new TextBox();
        AutomationProperties.SetName(caixa, "ICMS em porcentagem");
        Palco.Montar(new Campo { Nome = "ICMS", Content = caixa });
        Assert.Equal("ICMS em porcentagem", AutomationProperties.GetName(caixa));
    });

    /// <summary>O WPF repassa o Padding da caixa para a rolagem de dentro. Contado duas vezes, o texto pula quando a pessoa digita.</summary>
    [Fact]
    public void Texto_do_campo_fica_no_lugar_da_dica() => Palco.Rodar(() =>
    {
        var caixa = new TextBox { Text = "abc", Width = 200 };
        var numero = new TextBox { Text = "1.000,00", Width = 200, Style = Estilo("Numero") };
        Palco.Montar(new StackPanel { Children = { caixa, numero } });
        Assert.Equal(8, caixa.GetRectFromCharacterIndex(0).Left, 1);
        Assert.Equal(200 - 8, numero.GetRectFromCharacterIndex(numero.Text.Length).Right, 1);
    });

    [Fact]
    public void Setas_trocam_a_opcao_do_segmento() => Palco.Rodar(() =>
    {
        RadioButton[] opcoes = [new() { Content = "A", IsChecked = true }, new() { Content = "B" }, new() { Content = "C", IsEnabled = false }];
        var segmento = new Segmento();
        Array.ForEach(opcoes, o => segmento.Items.Add(o));
        var janela = new Window { Content = segmento, Left = -4000, ShowInTaskbar = false, ShowActivated = false };
        janela.Show();
        try
        {
            void Tecla(Key tecla) => segmento.Andar(tecla);
            Tecla(Key.Right);
            Assert.Equal([false, true, false], opcoes.Select(o => o.IsChecked == true));
            Tecla(Key.Right);
            Assert.True(opcoes[1].IsChecked);
            Tecla(Key.Left);
            Assert.Equal([true, false, false], opcoes.Select(o => o.IsChecked == true));
            // O Tab entra só na marcada.
            Assert.Equal([true, false, false], opcoes.Select(o => o.IsTabStop));
        }
        finally
        {
            janela.Close();
        }
    });

    [Fact]
    public void Segmento_e_um_grupo_com_nome_para_o_leitor() => Palco.Rodar(() =>
    {
        var segmento = new Segmento();
        AutomationProperties.SetName(segmento, "O que fazer com o preço");
        segmento.Items.Add(new RadioButton { Content = "Repassar tudo", IsChecked = true });
        Palco.Montar(segmento);
        var leitor = UIElementAutomationPeer.CreatePeerForElement(segmento);
        Assert.Equal((AutomationControlType.Group, "O que fazer com o preço"), (leitor.GetAutomationControlType(), leitor.GetName()));
        var opcao = Assert.Single(leitor.GetChildren());
        Assert.True(((ISelectionItemProvider)opcao.GetPattern(PatternInterface.SelectionItem)).IsSelected);
    });

    [Fact]
    public void Icones_existem_e_cabem_em_16_por_16() => Palco.Rodar(() =>
    {
        string[] nomes =
        [
            "Painel", "Etiqueta", "Comparar", "Alvo", "Bifurca", "Sacola", "Caixa", "Banco", "Carteira", "Barras", "Camadas", "Papel", "Lista",
            "Losango", "Ajustes", "Tabela", "Lupa", "Desfazer", "Refazer", "Seta", "Fechar", "Lapis", "Igual", "Interrogacao", "Traco", "Baixar",
        ];
        Assert.Equal(26, nomes.Length);
        var traco = new Pen(Brushes.Black, 1.4);
        Assert.All(nomes, nome =>
        {
            var area = Assert.IsAssignableFrom<Geometry>(Application.Current.TryFindResource("Icone" + nome)).GetRenderBounds(traco);
            Assert.True(new Rect(0, 0, 16, 16).Contains(area), $"{nome} passa da grade: {area}");
            Assert.True(Math.Max(area.Width, area.Height) >= 7, $"{nome} está pequeno demais: {area}");
        });
    });

    /// <summary>O WPF pinta o encontro das duas barras com a cor de janela do Windows: um quadrado branco no tema escuro.</summary>
    [Fact]
    public void Canto_da_rolagem_segue_o_tema() => Palco.Rodar(() =>
    {
        var rolagem = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Visible,
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            Content = new Border { Width = 500, Height = 500 },
        };
        var painel = new Border { Child = rolagem };
        painel.Resources.MergedDictionaries.Add(Tema.Ler(escuro: true));
        painel.SetResourceReference(Border.BackgroundProperty, "Painel");
        Palco.Montar(painel, 100, 100);
        Assert.Equal(((SolidColorBrush)painel.FindResource("Painel")).Color, Palco.Pixel(painel, 95, 95));
        // Parada, a barra tem 6 de grossura e deixa livre o resto da faixa de 10.
        Assert.Equal(((SolidColorBrush)painel.FindResource("Borda")).Color, Palco.Pixel(painel, 97, 10));
        Assert.Equal(((SolidColorBrush)painel.FindResource("Painel")).Color, Palco.Pixel(painel, 91, 10));
    });

    /// <summary>Na Segoe UI Variable, o 1 é mais estreito que o 8. Em coluna, os centavos ficariam desalinhados.</summary>
    [Fact]
    public void Numeros_da_tabela_tem_a_mesma_largura() => Palco.Rodar(() =>
    {
        double Largura(string texto)
        {
            var tabela = new TabelaNaTela { Quadro = new(["Hoje"], [new("ICMS", [texto])]) };
            Palco.Montar(new ContentControl { Content = tabela, FontFamily = (FontFamily)Application.Current.FindResource("Letra"), FontSize = 13 });
            return Palco.Dentro<TextBlock>(tabela).Single(t => t.Text == texto).ActualWidth;
        }
        Assert.Equal(Largura("8.888,88"), Largura("1.111,11"), 3);
    });

    [Fact]
    public void Pilha_nao_deixa_vao_no_que_esta_escondido() => Palco.Rodar(() =>
    {
        var pilha = new Pilha { Vao = 8 };
        foreach (var visivel in new[] { true, false, true })
        {
            pilha.Children.Add(new Border { Height = 10, Width = 20, Visibility = visivel ? Visibility.Visible : Visibility.Collapsed });
        }
        pilha.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
        Assert.Equal(new Size(20, 28), pilha.DesiredSize);

        pilha.Orientation = Orientation.Horizontal;
        pilha.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
        Assert.Equal(new Size(48, 10), pilha.DesiredSize);
    });

    /// <summary>O WPF só procura os estados na raiz do modelo. Um nível abaixo eles não dão erro: só não acontecem.</summary>
    [Fact]
    public void Estados_ficam_na_raiz_do_modelo() => Palco.Rodar(() =>
    {
        var modelos = Dicionarios(Application.Current.Resources).SelectMany(d => d.Keys.Cast<object>().Select(k => (Nome: k.ToString(), Estilo: d[k] as Style)))
            .Where(m => m.Estilo is not null)
            .Select(m => (m.Nome, Modelo: m.Estilo!.Setters.OfType<Setter>().FirstOrDefault(s => s.Property == Control.TemplateProperty)?.Value as ControlTemplate))
            .Where(m => m.Modelo is not null).ToList();
        Assert.InRange(modelos.Count, 20, 100);
        Assert.Empty(modelos.Where(m => Palco.Dentro<FrameworkElement>(m.Modelo!.LoadContent()).Any(e => VisualStateManager.GetVisualStateGroups(e).Count > 0)).Select(m => m.Nome));

        static IEnumerable<ResourceDictionary> Dicionarios(ResourceDictionary d) => d.MergedDictionaries.SelectMany(Dicionarios).Prepend(d);
    });
}
