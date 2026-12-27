using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Simulador.App.Base;
using Simulador.Relatorio;

namespace Simulador.App.Controles;

/// <summary>Uma linha da dica: a cor, o nome e o valor.</summary>
public sealed record LinhaDaDica(string Cor, bool Vazado, string Nome, string Valor) : LinhaRefeita
{
    public override string ToString() => Valor.Length > 0 ? $"{Nome}: {Valor}" : Nome;
}

/// <summary>O que aparece com o mouse ou o foco em uma coluna.</summary>
public sealed record DicaDoPeriodo(string Titulo, IReadOnlyList<LinhaDaDica> Partes, string Nome, string Valor, string Diferenca, bool Projecao, string Nota);

/// <summary>
/// A régua da transição: mostra um número em todos os períodos e escolhe um deles.
/// O desenho é um elemento só. Por cima dele fica uma lista sem tinta, e por isso o teclado e o leitor de tela
/// funcionam como em qualquer lista.
/// </summary>
[TemplatePart(Name = "PART_Desenho", Type = typeof(DesenhoDaRegua))]
[TemplatePart(Name = "PART_Lista", Type = typeof(ListBox))]
[TemplatePart(Name = "PART_Acesa", Type = typeof(FrameworkElement))]
public sealed class Regua : Control
{
    public static readonly DependencyProperty IndicadorProperty = DependencyProperty.Register(
        nameof(Indicador), typeof(Indicador), typeof(Regua), new(null, (d, e) => ((Regua)d).Trocar(e.OldValue as Indicador)));

    public static readonly DependencyProperty PeriodoProperty = DependencyProperty.Register(
        nameof(Periodo), typeof(string), typeof(Regua), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((Regua)d).Marcar(Movimento.Ligado)));

    /// <summary>A frase no lugar dos pontos, quando nada muda.</summary>
    public static readonly DependencyProperty MensagemProperty = DependencyProperty.Register(nameof(Mensagem), typeof(string), typeof(Regua), new(""));

    private static readonly DependencyPropertyKey PontoChave = DependencyProperty.RegisterReadOnly(nameof(Ponto), typeof(string), typeof(Regua), new(""));
    private static readonly DependencyPropertyKey PontoCurtoChave = DependencyProperty.RegisterReadOnly(nameof(PontoCurto), typeof(string), typeof(Regua), new(""));
    private static readonly DependencyPropertyKey LegendaChave = DependencyProperty.RegisterReadOnly(nameof(Legenda), typeof(IReadOnlyList<LinhaDaDica>), typeof(Regua), new(Array.Empty<LinhaDaDica>()));
    private static readonly DependencyPropertyKey SemPontosChave = DependencyProperty.RegisterReadOnly(nameof(SemPontos), typeof(bool), typeof(Regua), new(false));

    public static readonly DependencyProperty PontoProperty = PontoChave.DependencyProperty;
    public static readonly DependencyProperty PontoCurtoProperty = PontoCurtoChave.DependencyProperty;
    public static readonly DependencyProperty LegendaProperty = LegendaChave.DependencyProperty;
    public static readonly DependencyProperty SemPontosProperty = SemPontosChave.DependencyProperty;

    private static readonly Duration Tempo = new(TimeSpan.FromMilliseconds(160));

    private readonly TranslateTransform _deslize = new();
    private DesenhoDaRegua? _desenho;
    private ListBox? _lista;
    private FrameworkElement? _acesa;
    private bool _marcando;

    public Indicador? Indicador { get => (Indicador?)GetValue(IndicadorProperty); set => SetValue(IndicadorProperty, value); }

    public string? Periodo { get => (string?)GetValue(PeriodoProperty); set => SetValue(PeriodoProperty, value); }

    public string Mensagem { get => (string)GetValue(MensagemProperty); set => SetValue(MensagemProperty, value); }

    /// <summary>"cada ponto vale R$ 2,00".</summary>
    public string Ponto => (string)GetValue(PontoProperty);

    /// <summary>A mesma escala, para quando a legenda é comprida e a janela é estreita.</summary>
    public string PontoCurto => (string)GetValue(PontoCurtoProperty);

    /// <summary>Só o que existe nesta venda.</summary>
    public IReadOnlyList<LinhaDaDica> Legenda => (IReadOnlyList<LinhaDaDica>)GetValue(LegendaProperty);

    public bool SemPontos => (bool)GetValue(SemPontosProperty);

    /// <summary>O que está escrito em cima de cada coluna.</summary>
    internal IReadOnlyList<string> Valores => _desenho?.Valores ?? [];

    /// <summary>As colunas em que se lê "igual" no lugar dos pontos.</summary>
    internal IReadOnlyList<int> Iguais => _desenho?.Iguais ?? [];

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _desenho = (DesenhoDaRegua)GetTemplateChild("PART_Desenho");
        _lista = (ListBox)GetTemplateChild("PART_Lista");
        _acesa = (FrameworkElement)GetTemplateChild("PART_Acesa");
        _acesa.RenderTransform = _deslize;
        _desenho.Refazer = () => Atualizar(null);
        _lista.SelectionChanged += (_, _) =>
        {
            if (!_marcando && _lista.SelectedItem is ListBoxItem { Content: string periodo })
            {
                SetCurrentValue(PeriodoProperty, periodo);
            }
        };
        Atualizar(null);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        e.Handled |= Keyboard.Modifiers == ModifierKeys.None && Andar(e.Key);
        base.OnPreviewKeyDown(e);
    }

    /// <summary>A coluna do período escolhido: é nela que as setas andam.</summary>
    internal ListBoxItem? Escolhida => _lista?.SelectedItem as ListBoxItem;

    internal bool Andar(Key tecla) => _lista?.Andar(tecla) == true;

    /// <summary>Trocar de número ou de venda faz a barra crescer uma vez. Digitar um valor só atualiza.</summary>
    private void Trocar(Indicador? antes) => Atualizar(IsLoaded && Movimento.Ligado && antes?.Medida != Indicador?.Medida ? Tempo : null);

    private void Atualizar(Duration? crescendo)
    {
        if (_desenho is not { ActualHeight: > 0 } || _lista is null || Indicador is not { } i)
        {
            return;
        }
        _desenho.Mostrar(i, Periodo, crescendo);
        var g = _desenho.Geometria;
        SetValue(SemPontosChave, g is null);
        SetValue(PontoChave, g is null ? "" : Textos.CadaPonto(g.ValorDoPonto));
        SetValue(PontoCurtoChave, g is null ? "" : Textos.CadaPonto(g.ValorDoPonto, curto: true));
        SetValue(LegendaChave, g is null ? [] : (IReadOnlyList<LinhaDaDica>)[.. MontarLegenda(i, g)]);

        _marcando = true;
        if (!_lista.Items.OfType<ListBoxItem>().Select(c => c.Content).SequenceEqual(i.Serie.Select(v => v.Periodo)))
        {
            _lista.Items.Clear();
            foreach (var v in i.Serie)
            {
                _lista.Items.Add(new ListBoxItem { Content = v.Periodo });
            }
        }
        foreach (ListBoxItem coluna in _lista.Items)
        {
            var periodo = (string)coluna.Content;
            AutomationProperties.SetName(coluna, Textos.DaColuna(i, periodo));
            coluna.ToolTip = Dica(i, periodo);
        }
        _marcando = false;
        Marcar(false);
    }

    private IEnumerable<LinhaDaDica> MontarLegenda(Indicador i, GeometriaDePontos g)
    {
        var partes = i.Partes?.SelectMany(s => s.Partes).Where(p => p.Valor > 0).ToList() ?? [];
        foreach (var (camada, _) in Camadas.DeImposto.Where(c => partes.Exists(p => p.Camada == c.Camada)))
        {
            yield return new(camada.ToString(), false, camada.Nome(), "");
        }
        if (!_desenho!.TemColchete && g.Colunas.Any(c => c.Faixas.Any(f => f.Vazado)))
        {
            yield return new("Apoio", true, "projeção", "");
        }
    }

    private static DicaDoPeriodo Dica(Indicador i, string periodo)
    {
        var v = i.Serie.First(x => x.Periodo == periodo);
        var partes = (i.Partes?.First(s => s.Periodo == periodo).Partes ?? []).Where(p => p.Valor > 0).Reverse()
            .Select(p => new LinhaDaDica(p.Camada.ToString(), p.Projecao, p.Camada.Nome(), FormatoBr.Numero(p.Valor)));
        return new(Textos.Maiusculo(Textos.Longo(periodo)), [.. partes], i.Titulo, FormatoBr.Numero(v.Valor), Textos.Contra(i.Referencia, v.Valor - i.Hoje), v.Projecao,
            Termos.De(Textos.Curto(periodo)) ?? "");
    }

    /// <summary>Acende a coluna do período, deslizando até ela quando a troca é da pessoa.</summary>
    private void Marcar(bool deslizando)
    {
        if (_lista is null || _desenho is null || _acesa is null || Indicador is not { } i)
        {
            return;
        }
        var qual = i.Serie.ToList().FindIndex(v => v.Periodo == Periodo);
        _marcando = true;
        _lista.SelectedIndex = qual;
        _marcando = false;
        _desenho.Escolher(Periodo);
        _acesa.Visibility = qual < 0 ? Visibility.Collapsed : Visibility.Visible;
        if (qual < 0)
        {
            return;
        }
        var area = _desenho.Acesa(qual);
        (_acesa.Width, _acesa.Height) = (area.Width, area.Height);
        if (deslizando && IsLoaded)
        {
            _deslize.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(area.X, Tempo) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
        else
        {
            _deslize.BeginAnimation(TranslateTransform.XProperty, null);
            _deslize.X = area.X;
        }
    }
}

internal static class ListaDeitada
{
    /// <summary>← e → vão à opção vizinha; Home e End, às pontas.</summary>
    public static bool Andar(this ListBox lista, Key tecla)
    {
        var ultimo = lista.Items.Count - 1;
        int? destino = tecla switch
        {
            Key.Left => Math.Max(0, lista.SelectedIndex - 1),
            Key.Right => Math.Min(ultimo, lista.SelectedIndex + 1),
            Key.Home => 0,
            Key.End => ultimo,
            _ => null,
        };
        if (ultimo < 0 || destino is not { } i)
        {
            return false;
        }
        lista.SelectedIndex = i;
        ((ListBoxItem)lista.Items[i]).Focus();
        return true;
    }
}

/// <summary>Colunas da mesma largura, sem arredondar: assim batem com o desenho.</summary>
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
