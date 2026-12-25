using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.App.Controles;

/// <summary>
/// Desenha um <see cref="Quadro"/>: títulos à esquerda, números alinhados à direita e um fio entre as linhas.
/// Quando ela é o conteúdo de uma rolagem, o cabeçalho, a primeira coluna e a linha fixa continuam à vista.
/// </summary>
public sealed class TabelaNaTela : Panel
{
    /// <summary>Cinco linhas e o cabeçalho cabem no painel das abas, que é a venda mais comum, sem rolar.</summary>
    private const double Linha = 28, LinhaEstreita = 24;

    /// <summary>Com todos os períodos são dez colunas: letra e vãos menores.</summary>
    private const int Muitas = 6;

    /// <summary>Com poucas colunas, a primeira tem ao menos isto: os números não andam quando o período muda.</summary>
    private const double PrimeiraColuna = 200;

    public static readonly DependencyProperty QuadroProperty = DependencyProperty.Register(
        nameof(Quadro), typeof(Quadro), typeof(TabelaNaTela), new(null, (d, e) => ((TabelaNaTela)d).Montar(e.OldValue as Quadro)));

    private readonly List<(Border Caixa, int Linha, int Coluna)> _celulas = [];
    private readonly Border _corte = new() { Width = 1 };
    private double[] _naturais = [], _esquerdas = [];
    private int _fixa;
    private ScrollViewer? _rolagem;

    /// <summary>Algarismos da mesma largura: assim os centavos ficam um embaixo do outro.</summary>
    public TabelaNaTela()
    {
        Typography.SetNumeralAlignment(this, FontNumeralAlignment.Tabular);
        _corte.SetResourceReference(Border.BackgroundProperty, "Fio");
        Loaded += (_, _) => Acompanhar(Parent as ScrollViewer);
        Unloaded += (_, _) => Acompanhar(null);
    }

    public Quadro? Quadro { get => (Quadro?)GetValue(QuadroProperty); set => SetValue(QuadroProperty, value); }

    private double Altura => Grade.GetEstreita(this) ? LinhaEstreita : Linha;

    protected override Size MeasureOverride(Size disponivel)
    {
        _naturais = new double[_celulas.Count == 0 ? 0 : _celulas.Max(c => c.Coluna) + 1];
        foreach (var (caixa, _, coluna) in _celulas)
        {
            caixa.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
            _naturais[coluna] = Math.Max(_naturais[coluna], Math.Ceiling(caixa.DesiredSize.Width));
        }
        _corte.Measure(disponivel);
        return new(_naturais.Sum(), _celulas.Count == 0 ? 0 : (_celulas[^1].Linha + 1) * Altura);
    }

    protected override Size ArrangeOverride(Size final)
    {
        // O que sobra da largura é dividido por igual entre as colunas.
        var folga = _naturais.Length == 0 ? 0 : Math.Floor(Math.Max(0, final.Width - _naturais.Sum()) / _naturais.Length);
        _esquerdas = new double[_naturais.Length + 1];
        for (var c = 0; c < _naturais.Length; c++)
        {
            _esquerdas[c + 1] = _esquerdas[c] + _naturais[c] + folga;
        }
        var (paraOLado, paraBaixo) = (_rolagem?.HorizontalOffset ?? 0, _rolagem?.VerticalOffset ?? 0);
        foreach (var (caixa, linha, coluna) in _celulas)
        {
            var (x, y, altura) = (_esquerdas[coluna], linha * Altura, Altura);
            if (coluna == 0)
            {
                x += paraOLado;
            }
            if (linha == 0)
            {
                y += paraBaixo;
            }
            else if (linha == _fixa)
            {
                // Sobe 1 para o fio de cima cair no da linha anterior. Para antes do fim enquanto o lugar dela não aparece.
                (y, altura) = (y - 1, altura + 1);
                y = _rolagem is null ? y : Math.Max(paraBaixo + Altura, Math.Min(y, paraBaixo + _rolagem.ViewportHeight - altura));
            }
            caixa.Arrange(new(x, y, _naturais[coluna] + folga, altura));
        }
        _corte.Arrange(paraOLado > 0 ? new(_esquerdas[1] + paraOLado - 1, 0, 1, final.Height) : default);
        return final;
    }

    private void Montar(Quadro? antes)
    {
        Children.Clear();
        _celulas.Clear();
        _fixa = 0;
        if (Quadro is not { } q)
        {
            return;
        }
        var muitas = q.Colunas.Count > Muitas;
        _fixa = 1 + q.Linhas.ToList().FindIndex(l => l.Fixa);
        Celula(Texto(q.Titulo, "Suave"), 0, 0, muitas);
        for (var c = 0; c < q.Colunas.Count; c++)
        {
            var titulo = Texto(q.Colunas[c], "Suave");
            if (c == q.Escolhida)
            {
                titulo.SetResourceReference(TextBlock.ForegroundProperty, "Texto");
                titulo.FontWeight = FontWeights.SemiBold;
            }
            Celula(titulo, 0, c + 1, muitas);
        }
        if (q.ComSituacao)
        {
            Celula(Texto("Situação", "Suave"), 0, q.Colunas.Count + 1, muitas, aEsquerda: true);
        }
        for (var i = 0; i < q.Linhas.Count; i++)
        {
            var linha = q.Linhas[i];
            Celula(DaLinha(linha.Titulo, linha), i + 1, 0, muitas);
            for (var c = 0; c < linha.Celulas.Count; c++)
            {
                var texto = DaLinha(linha.Celulas[c], linha);
                AutomationProperties.SetName(texto, $"{linha.Titulo}, {q.Colunas[c]}: {linha.Celulas[c]}");
                Celula(texto, i + 1, c + 1, muitas);
            }
            if (q.ComSituacao)
            {
                Celula(DaSituacao(linha), i + 1, q.Colunas.Count + 1, muitas, aEsquerda: true);
            }
        }
        SetZIndex(_corte, 4);
        Children.Add(_corte);
        InvalidateMeasure();
        if (q.Escolhida is not null && (antes?.Escolhida, antes?.Colunas.Count) != (q.Escolhida, q.Colunas.Count))
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, MostrarEscolhida);
        }

        TextBlock DaLinha(string texto, LinhaDoQuadro linha)
        {
            var bloco = Texto(texto, muitas || linha.Apoio ? "Suave" : "Corpo");
            if (!linha.Apoio)
            {
                bloco.SetResourceReference(TextBlock.ForegroundProperty, "Texto");
            }
            bloco.FontWeight = linha.Forte ? FontWeights.SemiBold : FontWeights.Normal;
            return bloco;
        }
    }

    private static TextBlock Texto(string texto, string estilo)
    {
        var bloco = new TextBlock { Text = texto, VerticalAlignment = VerticalAlignment.Center };
        bloco.SetResourceReference(StyleProperty, estilo);
        bloco.TextWrapping = TextWrapping.NoWrap;
        return bloco;
    }

    private static StackPanel? DaSituacao(LinhaDoQuadro linha)
    {
        if (linha.Situacao is not { } s)
        {
            return null;
        }
        var nome = Texto(s.Nome(), "Suave");
        nome.Margin = new(6, 0, 0, 0);
        AutomationProperties.SetName(nome, $"{linha.Titulo}, situação: {s.Nome()}");
        return new() { Orientation = Orientation.Horizontal, Children = { new Marca { Situacao = s, VerticalAlignment = VerticalAlignment.Center }, nome } };
    }

    private void Celula(FrameworkElement? conteudo, int linha, int coluna, bool muitas, bool aEsquerda = false)
    {
        var (primeira, fixa) = (coluna == 0, linha == 0 || linha == _fixa);
        if (conteudo is not null)
        {
            conteudo.HorizontalAlignment = primeira || aEsquerda ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        }
        var caixa = new Border
        {
            Child = conteudo,
            MinWidth = primeira && !muitas ? PrimeiraColuna : 0,
            Padding = new(primeira ? 0 : aEsquerda ? 28 : muitas ? 6 : 24, 0, 0, 0),
            BorderThickness = new(0, linha == _fixa && linha > 0 ? 1 : 0, 0, linha == Quadro!.Linhas.Count ? 0 : 1),
        };
        caixa.SetResourceReference(Border.BorderBrushProperty, "Fio");
        if (primeira || fixa)
        {
            // O que passa por trás não pode aparecer através dela.
            caixa.SetResourceReference(Border.BackgroundProperty, "Painel");
        }
        SetZIndex(caixa, (primeira ? 1 : 0) + (fixa ? 2 : 0));
        _celulas.Add((caixa, linha, coluna));
        Children.Add(caixa);
    }

    private void Acompanhar(ScrollViewer? rolagem)
    {
        if (_rolagem is not null)
        {
            _rolagem.ScrollChanged -= Rolou;
        }
        _rolagem = rolagem;
        if (_rolagem is not null)
        {
            _rolagem.ScrollChanged += Rolou;
        }
        InvalidateArrange();
    }

    private void Rolou(object quem, ScrollChangedEventArgs e) => InvalidateArrange();

    /// <summary>Quando as colunas não cabem, começa mostrando a do período escolhido.</summary>
    private void MostrarEscolhida()
    {
        if (_rolagem is not { ScrollableWidth: > 0 } || Quadro?.Escolhida is not { } c || c + 2 >= _esquerdas.Length)
        {
            return;
        }
        var (de, ate, titulos) = (_esquerdas[c + 1], _esquerdas[c + 2], _esquerdas[1]);
        if (ate > _rolagem.HorizontalOffset + _rolagem.ViewportWidth)
        {
            _rolagem.ScrollToHorizontalOffset(ate - _rolagem.ViewportWidth);
        }
        else if (de < _rolagem.HorizontalOffset + titulos)
        {
            _rolagem.ScrollToHorizontalOffset(de - titulos);
        }
    }
}
