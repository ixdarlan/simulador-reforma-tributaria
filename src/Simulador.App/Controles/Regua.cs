using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.App.Controles;

/// <summary>
/// A régua da transição: o gráfico é também o seletor de período.
/// Por baixo é uma lista, e por isso teclado e leitor de tela funcionam como em qualquer lista.
/// </summary>
public sealed class Regua : Grid
{
    internal const double Topo = 24, Rodape = 42;

    public static readonly DependencyProperty ResultadoProperty = DependencyProperty.Register(
        nameof(Resultado), typeof(Resultado), typeof(Regua), new(null, (d, _) => ((Regua)d).Atualizar()));

    public static readonly DependencyProperty PeriodoProperty = DependencyProperty.Register(
        nameof(Periodo), typeof(string), typeof(Regua), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((Regua)d).Marcar()));

    private readonly ListBox _lista = new() { SelectionMode = SelectionMode.Single };
    private readonly LinhaDeHoje _linha = new() { IsHitTestVisible = false };
    private bool _marcando;

    public Regua()
    {
        _lista.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(FilaDeColunas)));
        _lista.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "ColunaDaRegua");
        ScrollViewer.SetVerticalScrollBarVisibility(_lista, ScrollBarVisibility.Disabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(_lista, ScrollBarVisibility.Disabled);
        AutomationProperties.SetName(_lista, "Períodos da transição");
        _lista.SelectionChanged += (_, _) =>
        {
            if (!_marcando && _lista.SelectedItem is Coluna c)
            {
                SetCurrentValue(PeriodoProperty, c.Barra.Periodo);
            }
        };
        Children.Add(_lista);
        Children.Add(_linha);
        SizeChanged += (_, _) => Atualizar();
        Loaded += (_, _) => Base.Tema.Mudou += Atualizar;
        Unloaded += (_, _) => Base.Tema.Mudou -= Atualizar;
    }

    public Resultado? Resultado { get => (Resultado?)GetValue(ResultadoProperty); set => SetValue(ResultadoProperty, value); }

    public string? Periodo { get => (string?)GetValue(PeriodoProperty); set => SetValue(PeriodoProperty, value); }

    private void Atualizar()
    {
        if (Resultado is not { Periodos.Count: > 0 } r || ActualWidth < 50 || ActualHeight < Topo + Rodape + 20)
        {
            return;
        }
        var g = GeometriaDaRegua.Montar(r, new(0, Topo, ActualWidth, ActualHeight - Topo - Rodape));
        var colunas = _lista.Items.OfType<Coluna>().ToList();
        if (!colunas.Select(c => c.Barra.Periodo).SequenceEqual(g.Barras.Select(b => b.Periodo)))
        {
            _marcando = true;
            _lista.Items.Clear();
            colunas = [.. g.Barras.Select(b => new Coluna(b))];
            colunas.ForEach(c => _lista.Items.Add(c));
            _marcando = false;
        }
        for (var i = 0; i < colunas.Count; i++)
        {
            colunas[i].Mostrar(g.Barras[i], g, r.Periodos[i]);
        }
        _linha.Altura = g.AlturaDeHoje;
        _linha.InvalidateVisual();
        Marcar();
    }

    private void Marcar()
    {
        _marcando = true;
        _lista.SelectedItem = _lista.Items.OfType<Coluna>().FirstOrDefault(c => c.Barra.Periodo == Periodo);
        _marcando = false;
    }

    private sealed class LinhaDeHoje : FrameworkElement
    {
        public double Altura { get; set; }

        protected override void OnRender(DrawingContext dc)
        {
            var caneta = new Pen(Tinta.Pincel(this, "Texto"), 1) { DashStyle = new([4, 3], 0) };
            var y = Math.Round(Altura) + 0.5;
            dc.DrawLine(caneta, new(0, y), new(ActualWidth, y));
        }
    }
}

/// <summary>Colunas da mesma largura, sem arredondar: assim batem com a conta da geometria.</summary>
public sealed class FilaDeColunas : Panel
{
    protected override Size MeasureOverride(Size disponivel)
    {
        foreach (UIElement filho in InternalChildren)
        {
            filho.Measure(new(disponivel.Width / InternalChildren.Count, disponivel.Height));
        }
        return disponivel;
    }

    protected override Size ArrangeOverride(Size final)
    {
        var largura = final.Width / Math.Max(1, InternalChildren.Count);
        for (var i = 0; i < InternalChildren.Count; i++)
        {
            InternalChildren[i].Arrange(new(i * largura, 0, largura, final.Height));
        }
        return final;
    }
}

/// <summary>Uma barra com o preço em cima e o período embaixo.</summary>
public sealed class Coluna : FrameworkElement
{
    public static readonly DependencyProperty EscolhidaProperty = DependencyProperty.Register(
        nameof(Escolhida), typeof(bool), typeof(Coluna), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private GeometriaDaRegua? _geometria;

    public Coluna(Barra barra)
    {
        Barra = barra;
        SetBinding(EscolhidaProperty, new Binding(nameof(ListBoxItem.IsSelected)) { RelativeSource = new(RelativeSourceMode.FindAncestor, typeof(ListBoxItem), 1) });
        Loaded += (_, _) => Nomear();
    }

    public Barra Barra { get; private set; }

    public bool Escolhida { get => (bool)GetValue(EscolhidaProperty); set => SetValue(EscolhidaProperty, value); }

    /// <summary>O que o leitor de tela fala e a caixa mostra.</summary>
    public string Descricao { get; private set; } = "";

    internal void Mostrar(Barra barra, GeometriaDaRegua geometria, Apuracao a)
    {
        (Barra, _geometria) = (barra, geometria);
        var titulo = Textos.Longo(a.Periodo);
        Descricao = string.Join("\n",
        [
            $"{char.ToUpperInvariant(titulo[0])}{titulo[1..]}{(barra.Projecao ? " (projeção)" : "")}",
            $"Preço final: {FormatoBr.Reais(barra.PrecoFinal)}",
            .. barra.Pedacos.Reverse().Select(p => $"{GeometriaDaRegua.Nome(p.Camada)}: {FormatoBr.Reais(p.Valor)}"),
        ]);
        Nomear();
        InvalidateVisual();
    }

    private void Nomear()
    {
        if (ItemsControl.ContainerFromElement(null, this) is ListBoxItem item)
        {
            AutomationProperties.SetName(item, Descricao.Replace("\n", ". "));
            item.ToolTip = Descricao;
        }
    }

    protected override Size MeasureOverride(Size disponivel) => disponivel;

    protected override void OnRender(DrawingContext dc)
    {
        if (_geometria is null)
        {
            return;
        }
        var meio = ActualWidth / 2;
        // A área toda responde ao clique.
        dc.DrawRoundedRectangle(Escolhida ? Tinta.Pincel(this, "Realce") : Brushes.Transparent, null, new(2, 0, Math.Max(0, ActualWidth - 4), ActualHeight), 4, 4);

        foreach (var p in Barra.Pedacos)
        {
            Tinta.Pedaco(dc, this, p.Camada, p.Hachurado, new(p.Area.X - Barra.Alcance.X, p.Area.Y, p.Area.Largura, p.Area.Altura));
        }

        void Escrever(string texto, double topo, string cor, bool forte = false)
        {
            var t = Tinta.Texto(this, texto, 12, cor, forte);
            dc.DrawText(t, new(meio - t.Width / 2, topo));
        }
        var preco = FormatoBr.Numero(Barra.PrecoFinal);
        if (Tinta.Texto(this, preco, 12, "Texto", forte: true).Width > ActualWidth - 4)
        {
            // Preços muito grandes não cabem na coluna. O valor inteiro está na caixa e na tabela.
            preco = Barra.PrecoFinal >= 1_000_000 ? $"{FormatoBr.Numero(Barra.PrecoFinal / 1_000_000)} mi" : $"{FormatoBr.Numero(Barra.PrecoFinal / 1000)} mil";
        }
        Escrever(preco, _geometria.BaseDoRotulo(Barra, 16, 3) - 16, "Texto", forte: true);

        var (linha1, linha2) = Barra.Periodo switch
        {
            "2026" => ("2026", "como hoje"),
            "2027-01" => ("2027", "jan–fev"),
            "2027-03" => ("2027", "mar–dez"),
            var ano => (ano, Barra.Projecao ? "projeção" : ""),
        };
        var pe = ActualHeight - Regua.Rodape + 6;
        Escrever(linha1, pe, "Texto", Escolhida);
        Escrever(linha2, pe + 16, "Apoio");
    }
}
