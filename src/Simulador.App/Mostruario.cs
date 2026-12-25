using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Simulador.App.Base;
using Simulador.App.Controles;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.App;

/// <summary>Cada componente em cada estado, nos dois temas, em uma página só. Serve para conferir o desenho.</summary>
internal sealed class Mostruario : UniformGrid
{
    private static readonly string[] Poses = ["normal", "mouse", "apertado", "foco", "desligado"];

    private readonly List<Action> _poses = [];

    public Mostruario()
    {
        Columns = 2;
        Children.Add(Folha("Escuro", Tema.Ler(escuro: true)));
        Children.Add(Folha("Claro", Tema.Ler(escuro: false)));
    }

    /// <summary>Os estados entram depois que a página aparece: antes disso o controle ainda não tem desenho.</summary>
    public void Posar() => _poses.ForEach(p => p());

    private Border Folha(string nome, ResourceDictionary cores)
    {
        var pilha = new Pilha { Vao = 16, Margin = new(24) };
        pilha.Children.Add(Texto("Titulo", nome));
        void Secao(string titulo, params IEnumerable<UIElement> partes) => pilha.Children.Add(Juntar(Orientation.Vertical, 8, Texto("Suave", titulo), Juntar(Orientation.Horizontal, 16, [.. partes])));

        Secao("Botão principal", Botoes("BotaoPrincipal", "Exportar"));
        Secao("Botão", Botoes("Comum", "Salvar"));
        Secao("Botão de decisão", Botoes("Decisao", "Trocar"));
        Secao("Ligação", Botoes("Ligacao", "Voltar ao padrão"));
        var icones = new ResourceDictionary { Source = new("pack://application:,,,/SimuladorReforma;component/Temas/Icones.xaml") };
        Secao("Botão de ícone", Poses.Select(e => Pose(e, Botao("DeIcone", icones["IconeDesfazer"]!))));
        Secao("Ícones", Juntar(Orientation.Vertical, 12, [.. icones.Keys.Cast<string>().Order().Chunk(13).Select(l => Juntar(Orientation.Horizontal, 24, [.. l.Select(i => Desenho(icones[i]!))]))]));
        Secao("Campo", [
            .. new[] { "normal", "mouse", "foco", "desligado" }.Select(e => Pose(e, Numero("1.000,00"))),
            Pose("erro", new Campo { Width = 170, Erro = "Não entendi este número. Exemplo: 1.234,56.", Content = Numero("abc") }),
        ]);
        Secao("Lista de escolha", new[] { "normal", "mouse", "foco", "desligado" }.Select(e => Pose(e, new ComboBox { Width = 118, ItemsSource = new[] { "Lucro Real" }, SelectedIndex = 0 })));
        Secao("Escolha entre poucas opções", Pose("marcada e normal", Opcoes("", "Repassar tudo", "Segurar o preço")), Pose("foco e contagem", Opcoes("3", "Impostos", "Em aberto")));
        Secao("Opção e marca", [
            Pose("normal", new RadioButton { Content = "Janeiro" }), Pose("mouse", new RadioButton { Content = "Janeiro" }), Pose("marcada", new RadioButton { Content = "Março", IsChecked = true }),
            Pose("normal", new CheckBox { Content = "Frete" }), Pose("marcada", new CheckBox { Content = "Frete", IsChecked = true }), Pose("desligado", new CheckBox { Content = "Frete" }),
        ]);
        Secao("Item de lista", [
            .. new[] { "normal", "mouse", "desligado" }.Select(e => Pose(e, new ListBoxItem { Width = 96, Content = "ICMS" })), Pose("escolhido", new ListBoxItem { Width = 96, Content = "ICMS", IsSelected = true }),
        ]);
        pilha.Children.Add(Juntar(Orientation.Vertical, 8, Texto("Suave", "Números que escolhem o gráfico: escolhido, mouse e normal"), DosNumeros()));
        Secao("Situação do número", Enum.GetValues<Situacao>().Select(s => Juntar(Orientation.Horizontal, 6, new Marca { Situacao = s }, Texto("Corpo", s.Nome()))));
        Secao("Cores do gráfico", Enum.GetValues<Camada>().Select(c => Juntar(Orientation.Horizontal, 6, new Amostra { Cor = c.ToString() }, Texto("Corpo", Camadas.Nome(c)))));
        Secao("Etiqueta, progresso e controle deslizante",
            new Etiqueta { Content = "Tabelas de 23/12/2026" }, new Etiqueta { Content = "Tabelas de 23/12/2026", PedeAtencao = true },
            new ProgressBar { Width = 90, Value = 40 }, new Slider { Width = 90, Maximum = 100, Value = 50 });
        pilha.Children.Add(Juntar(Orientation.Vertical, 8, Texto("Suave", "Aviso com decisão"), new Controles.Aviso
        {
            Titulo = "CBS e IBS na base do ICMS estão em disputa",
            Texto = "Se ficarem fora, o preço de março de 2027 cai R$\u00A017,15.",
            Content = Botao("Decisao", "Trocar"),
        }));

        var folha = new Border { Child = pilha };
        folha.Resources.MergedDictionaries.Add(cores);
        folha.Resources["ColunaDoNome"] = new GridLength(0);
        folha.SetResourceReference(Border.BackgroundProperty, "Painel");
        return folha;
    }

    private Numeros DosNumeros()
    {
        Indicador Um(Medida medida, string titulo, decimal hoje, params decimal[] diferencas) =>
            new(medida, titulo, hoje + diferencas[2], diferencas[2], hoje, [.. diferencas.Select((d, i) => new ValorDoPeriodo($"{i}", hoje + d, i > 2))]);
        var numeros = new Numeros
        {
            Periodo = "2",
            Indicadores =
            [
                Um(Medida.Impostos, "Impostos", 255.85m, 0, 0, 2.78m, 2.78m, -13.60m, -18.08m, -22.39m, -26.51m, -48.15m),
                Um(Medida.PrecoFinal, "Preço final", 1000, 0, 0, 2.78m, 2.78m, -13.60m, -18.08m, -22.39m, -26.51m, -48.15m),
                Um(Medida.Sobra, "Sobra para você", 744.15m, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            ],
        };
        _poses.Add(() => VisualStateManager.GoToState((Control)numeros.Items[1]!, "MouseOver", false));
        return numeros;
    }

    private IEnumerable<UIElement> Botoes(string estilo, string texto) => Poses.Select(e => Pose(e, Botao(estilo, texto)));

    private static Button Botao(string estilo, object conteudo)
    {
        var botao = new Button { Content = conteudo };
        botao.SetResourceReference(StyleProperty, estilo);
        return botao;
    }

    private static ContentControl Desenho(object icone)
    {
        var desenho = new ContentControl { Content = icone, Focusable = false };
        desenho.SetResourceReference(ContentControl.ContentTemplateProperty, "Desenho");
        desenho.SetResourceReference(Control.ForegroundProperty, "Texto");
        return desenho;
    }

    private static TextBox Numero(string texto)
    {
        var caixa = new TextBox { Text = texto, Width = 84, HorizontalAlignment = HorizontalAlignment.Left };
        caixa.SetResourceReference(StyleProperty, "Numero");
        return caixa;
    }

    private static Segmento Opcoes(string contagem, params string[] nomes)
    {
        var segmento = new Segmento();
        foreach (var nome in nomes)
        {
            segmento.Items.Add(new RadioButton { Content = nome, IsChecked = nome == nomes[0] });
        }
        Segmento.SetContagem((RadioButton)segmento.Items[^1]!, contagem);
        return segmento;
    }

    private Pilha Pose(string nome, Control quem)
    {
        var lugar = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
        lugar.Children.Add(quem);
        void Estado(string estado) => _poses.Add(() => VisualStateManager.GoToState(quem, estado, false));
        switch (nome)
        {
            case "mouse":
                Estado("MouseOver");
                break;
            case "apertado":
                Estado("Pressed");
                break;
            case "desligado":
                quem.IsEnabled = false;
                break;
            case "foco" when quem is TextBox or ComboBox:
                Estado("Focused");
                break;
            case "foco" or "foco e contagem":
                // O anel do WPF só aparece com o foco de verdade, e aqui ninguém tem.
                var anel = new Control { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Focusable = false };
                anel.SetResourceReference(StyleProperty, "Foco");
                lugar.Children.Add(anel);
                _poses.Add(() =>
                {
                    var alvo = quem is Segmento s ? (Control)s.Items[0]! : quem;
                    var onde = alvo.TranslatePoint(new(), lugar);
                    (anel.Width, anel.Height, anel.Margin) = (alvo.ActualWidth, alvo.ActualHeight, new(onde.X, onde.Y, 0, 0));
                });
                break;
        }
        return Juntar(Orientation.Vertical, 6, lugar, Texto("Suave", nome));
    }

    private static Pilha Juntar(Orientation sentido, double vao, params UIElement[] partes)
    {
        var pilha = new Pilha { Orientation = sentido, Vao = vao };
        Array.ForEach(partes, p => pilha.Children.Add(p));
        return pilha;
    }

    private static TextBlock Texto(string estilo, string texto)
    {
        var bloco = new TextBlock { Text = texto, VerticalAlignment = VerticalAlignment.Center };
        bloco.SetResourceReference(StyleProperty, estilo);
        return bloco;
    }
}
