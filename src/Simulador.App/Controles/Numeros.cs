using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Simulador.App.Base;
using Simulador.Relatorio;

namespace Simulador.App.Controles;

/// <summary>Um dos números, já em texto.</summary>
public sealed record NumeroNaTela(Indicador Indicador, int Escolhida) : LinhaRefeita
{
    public string Titulo => Indicador.Titulo;

    public string Valor => FormatoBr.Numero(Indicador.Valor);

    public string Abreviado => FormatoBr.Abreviado(Indicador.Valor);

    /// <summary>"+2,78", ou nada quando não muda.</summary>
    public string Diferenca => !Indicador.QuaseIgual && Indicador.Diferenca is { } d and not 0 ? FormatoBr.ComSinal(d) : "";

    public string DiferencaAbreviada => !Indicador.QuaseIgual && Indicador.Diferenca is { } d and not 0 ? FormatoBr.Abreviado(d) is var texto && d > 0 ? "+" + texto : texto : "";

    public string Complemento => Diferenca.Length > 0 ? " contra hoje" : Indicador.QuaseIgual ? "quase igual a hoje" : "igual a hoje";

    /// <summary>Para as barrinhas. Sobra de arredondamento conta como igual: sozinha, viraria a maior barra.</summary>
    public IReadOnlyList<decimal> Diferencas { get; } = [.. Indicador.Serie.Select(v => v.Valor - Indicador.Hoje is var d && Indicador.EhArredondamento(d) ? 0 : d)];
}

/// <summary>Os números do alto da página. Cada um é uma opção, e o escolhido é o que o gráfico mostra.</summary>
public sealed class Numeros : ListBox
{
    public static readonly DependencyProperty IndicadoresProperty = DependencyProperty.Register(
        nameof(Indicadores), typeof(IReadOnlyList<Indicador>), typeof(Numeros), new(Array.Empty<Indicador>(), (d, _) => ((Numeros)d).Atualizar(), (_, valor) => valor ?? Array.Empty<Indicador>()));

    public static readonly DependencyProperty MedidaProperty = DependencyProperty.Register(
        nameof(Medida), typeof(Medida), typeof(Numeros), new FrameworkPropertyMetadata(default(Medida), FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((Numeros)d).Atualizar()));

    public static readonly DependencyProperty PeriodoProperty = DependencyProperty.Register(
        nameof(Periodo), typeof(string), typeof(Numeros), new("", (d, _) => ((Numeros)d).Atualizar()));

    private static readonly DependencyPropertyKey LetraMenorChave = DependencyProperty.RegisterReadOnly(nameof(LetraMenor), typeof(bool), typeof(Numeros), new(false));
    private static readonly DependencyPropertyKey AbreviarChave = DependencyProperty.RegisterReadOnly(nameof(Abreviar), typeof(bool), typeof(Numeros), new(false));
    private static readonly DependencyPropertyKey SemBarrinhasChave = DependencyProperty.RegisterReadOnly(nameof(SemBarrinhas), typeof(bool), typeof(Numeros), new(false));

    private static readonly DependencyPropertyKey ColunasChave = DependencyProperty.RegisterReadOnly(nameof(Colunas), typeof(int), typeof(Numeros), new(1));

    private static readonly DependencyPropertyKey TituloCortadoChave = DependencyProperty.RegisterReadOnly(nameof(TituloCortado), typeof(bool), typeof(Numeros), new(false));
    private static readonly DependencyPropertyKey AbreviarDiferencaChave = DependencyProperty.RegisterReadOnly(nameof(AbreviarDiferenca), typeof(bool), typeof(Numeros), new(false));

    public static readonly DependencyProperty TituloCortadoProperty = TituloCortadoChave.DependencyProperty;
    public static readonly DependencyProperty AbreviarDiferencaProperty = AbreviarDiferencaChave.DependencyProperty;
    public static readonly DependencyProperty ColunasProperty = ColunasChave.DependencyProperty;
    public static readonly DependencyProperty LetraMenorProperty = LetraMenorChave.DependencyProperty;
    public static readonly DependencyProperty AbreviarProperty = AbreviarChave.DependencyProperty;
    public static readonly DependencyProperty SemBarrinhasProperty = SemBarrinhasChave.DependencyProperty;

    private bool _marcando;

    public IReadOnlyList<Indicador> Indicadores { get => (IReadOnlyList<Indicador>)GetValue(IndicadoresProperty); set => SetValue(IndicadoresProperty, value); }

    public Medida Medida { get => (Medida)GetValue(MedidaProperty); set => SetValue(MedidaProperty, value); }

    /// <summary>O período escolhido, para acender a barrinha dele.</summary>
    public string Periodo { get => (string)GetValue(PeriodoProperty); set => SetValue(PeriodoProperty, value); }

    /// <summary>Na janela estreita, ou quando algum valor não cabe.</summary>
    public bool LetraMenor => (bool)GetValue(LetraMenorProperty);

    /// <summary>Nem com a letra menor cabe: vai "1,2 mi", com o valor inteiro na dica. Número cortado engana.</summary>
    public bool Abreviar => (bool)GetValue(AbreviarProperty);

    public bool SemBarrinhas => (bool)GetValue(SemBarrinhasProperty);

    /// <summary>Algum título termina em reticências: a dica traz o inteiro.</summary>
    public bool TituloCortado => (bool)GetValue(TituloCortadoProperty);

    /// <summary>A diferença também encurta, com a inteira na dica.</summary>
    public bool AbreviarDiferenca => (bool)GetValue(AbreviarDiferencaProperty);

    /// <summary>Todos em uma linha. Com a página empilhada, quatro que não cabem viram duas linhas de dois.</summary>
    public int Colunas => (int)GetValue(ColunasProperty);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        e.Handled |= Keyboard.Modifiers == ModifierKeys.None && this.Andar(e.Key);
        base.OnPreviewKeyDown(e);
    }

    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        base.OnSelectionChanged(e);
        if (!_marcando && SelectedItem is ListBoxItem { Content: NumeroNaTela n })
        {
            SetCurrentValue(MedidaProperty, n.Indicador.Medida);
        }
    }

    protected override Size MeasureOverride(Size disponivel)
    {
        var numeros = Items.OfType<ListBoxItem>().Select(o => o.Content).OfType<NumeroNaTela>().ToList();
        if (numeros.Count > 0 && !double.IsInfinity(disponivel.Width))
        {
            const double entreTextoEBarrinhas = 12;
            var opcao = (ListBoxItem)Items[^1];
            double Livre(int colunas) => disponivel.Width / colunas - opcao.Padding.Left - opcao.Padding.Right - 1;
            var livre = Livre(numeros.Count);
            bool Cabe(Func<NumeroNaTela, string> texto, string letra, double alemDele = 0) =>
                numeros.TrueForAll(n => Tinta.Texto(this, texto(n), (double)FindResource(letra), "Texto", forte: true).Width + alemDele <= livre);
            var estreita = Grade.GetEstreita(this);
            var colunas = numeros.Count;
            if (colunas == 4 && Grade.GetEmpilhada(this) && !(Cabe(n => n.Diferenca + n.Complemento, "LetraPequena") && Cabe(n => n.Titulo, "LetraPequena")))
            {
                (colunas, livre) = (2, Livre(2));
            }
            SetValue(ColunasChave, colunas);
            for (var i = 0; i < Items.Count; i++)
            {
                ((ListBoxItem)Items[i]).BorderThickness = new(i % colunas == 0 ? 0 : 1, i < colunas ? 0 : 1, 0, 0);
            }
            var menor = estreita || !Cabe(n => n.Valor, "LetraNumero");
            SetValue(LetraMenorChave, menor);
            SetValue(AbreviarChave, menor && !Cabe(n => n.Valor, "LetraMedia"));
            SetValue(TituloCortadoChave, !Cabe(n => n.Titulo, "LetraPequena"));
            SetValue(AbreviarDiferencaChave, !Cabe(n => n.Diferenca + n.Complemento, "LetraPequena"));
            SetValue(SemBarrinhasChave, estreita || !Cabe(n => n.Diferenca + n.Complemento, "LetraPequena", entreTextoEBarrinhas + Barrinhas.Largura));
        }
        return base.MeasureOverride(disponivel);
    }

    /// <summary>O fundo do escolhido vai até a borda do painel, e o canto redondo é do painel.</summary>
    protected override void OnRenderSizeChanged(SizeChangedInfo mudanca)
    {
        base.OnRenderSizeChanged(mudanca);
        var raio = ((CornerRadius)FindResource("RaioPainel")).TopLeft;
        Clip = new RectangleGeometry(new(mudanca.NewSize), raio, raio);
    }

    // Marca a escolha daqui, e não por ligação: a lista e a medida chegam em qualquer ordem, e uma apagaria a outra.
    private void Atualizar()
    {
        _marcando = true;
        if (!Items.OfType<ListBoxItem>().Select(o => ((NumeroNaTela)o.Content).Indicador.Medida).SequenceEqual(Indicadores.Select(i => i.Medida)))
        {
            Items.Clear();
            foreach (var i in Indicadores)
            {
                Items.Add(new ListBoxItem { Content = new NumeroNaTela(i, -1) });
            }
        }
        SelectedIndex = Indicadores.ToList().FindIndex(i => i.Medida == Medida);
        for (var k = 0; k < Items.Count; k++)
        {
            var i = Indicadores[k];
            var opcao = (ListBoxItem)Items[k];
            opcao.Content = new NumeroNaTela(i, i.Serie.ToList().FindIndex(v => v.Periodo == Periodo));
            AutomationProperties.SetName(opcao, Textos.DoNumero(i, noGrafico: i.Medida == Medida));
        }
        _marcando = false;
        InvalidateMeasure();
    }
}

/// <summary>Nove barrinhas: a diferença contra hoje em cada período, em volta da linha de hoje.</summary>
public sealed class Barrinhas : FrameworkElement
{
    internal const double Largura = 62;

    private const double Altura = 20;

    public static readonly DependencyProperty DiferencasProperty = DependencyProperty.Register(
        nameof(Diferencas), typeof(IReadOnlyList<decimal>), typeof(Barrinhas), new FrameworkPropertyMetadata(Array.Empty<decimal>(), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty EscolhidaProperty = DependencyProperty.Register(
        nameof(Escolhida), typeof(int), typeof(Barrinhas), new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));

    public Barrinhas()
    {
        (Width, Height) = (Largura, Altura);
        Loaded += (_, _) => Tema.Mudou += InvalidateVisual;
        Unloaded += (_, _) => Tema.Mudou -= InvalidateVisual;
    }

    public IReadOnlyList<decimal> Diferencas { get => (IReadOnlyList<decimal>)GetValue(DiferencasProperty); set => SetValue(DiferencasProperty, value); }

    public int Escolhida { get => (int)GetValue(EscolhidaProperty); set => SetValue(EscolhidaProperty, value); }

    /// <summary>A linha de hoje fica no meio, embaixo ou em cima, conforme haja diferenças dos dois lados ou de um só.</summary>
    internal static IReadOnlyList<Rect> Desenhar(IReadOnlyList<decimal> diferencas)
    {
        var maior = diferencas.Select(Math.Abs).DefaultIfEmpty().Max();
        var (sobe, desce) = (diferencas.Any(d => d > 0), diferencas.Any(d => d < 0));
        var (linha, cabem) = (sobe, desce) switch
        {
            (true, true) => (Altura / 2, Altura / 2 - 1),
            (true, false) => (Altura - 1, Altura - 2),
            _ => (1, Altura - 2),
        };
        return [.. diferencas.Select((d, i) =>
        {
            var altura = maior == 0 ? 1 : Math.Max(1, Math.Round((double)(Math.Abs(d) / maior) * cabem, MidpointRounding.AwayFromZero));
            return new Rect(i * 7, d > 0 ? linha - altura : linha, 4, altura);
        })];
    }

    protected override void OnRender(DrawingContext dc)
    {
        var escala = VisualTreeHelper.GetDpi(this).DpiScaleX * Ampliacao.GetEscala(this);
        double NoPixel(double valor) => Math.Round(valor * escala, MidpointRounding.AwayFromZero) / escala;
        var barras = Desenhar(Diferencas);
        for (var i = 0; i < barras.Count; i++)
        {
            var b = barras[i];
            dc.PushOpacity(i == Escolhida ? 1 : 0.55);
            dc.DrawRectangle(Tinta.Pincel(this, i == Escolhida ? "Texto" : "Apoio"), null, new(new Point(NoPixel(b.Left), NoPixel(b.Top)), new Point(NoPixel(b.Right), NoPixel(b.Bottom))));
            dc.Pop();
        }
    }
}
