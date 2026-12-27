using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.App.Controles;

/// <summary>
/// Desenha um <see cref="Quadro"/>: títulos à esquerda, números alinhados à direita e um fio entre as linhas.
/// Quando ela é o conteúdo de uma rolagem, o cabeçalho, a primeira coluna e a linha fixa continuam à vista.
/// O número que tem conta é um botão. O Tab para uma vez na tabela, e as setas vão de um número a outro.
/// </summary>
public sealed class TabelaNaTela : Panel
{
    /// <summary>Cinco linhas e o cabeçalho cabem no painel das abas, que é a venda mais comum, sem rolar.</summary>
    private const double Linha = 28, LinhaEstreita = 24;

    /// <summary>Com todos os períodos são dez colunas: letra e vãos menores.</summary>
    private const int Muitas = 6;

    /// <summary>Com poucas colunas, a primeira tem ao menos isto: os números não andam quando o período muda. Quando falta lugar, ela cede.</summary>
    private const double PrimeiraColuna = 200;

    /// <summary>A coluna de texto fica com o que sobra da largura, e nunca com menos que isto. O texto inteiro está na dica.</summary>
    private const double MenorTexto = 160;

    public static readonly DependencyProperty QuadroProperty = DependencyProperty.Register(
        nameof(Quadro), typeof(Quadro), typeof(TabelaNaTela), new(null, (d, e) => ((TabelaNaTela)d).Montar(e.OldValue as Quadro)));

    private readonly List<(Border Caixa, int Linha, int Coluna)> _celulas = [];
    private readonly List<Numero> _numeros = [];
    private readonly Border _corte = new() { Width = 1 };
    private double[] _naturais = [], _esquerdas = [];
    private int _fixa;
    private double _larguraDoTexto = MenorTexto;
    private Numero? _aqui;
    private ScrollViewer? _rolagem;

    /// <summary>Algarismos da mesma largura: assim os centavos ficam um embaixo do outro.</summary>
    public TabelaNaTela()
    {
        Typography.SetNumeralAlignment(this, FontNumeralAlignment.Tabular);
        _corte.SetResourceReference(Border.BackgroundProperty, "Fio");
        // Depois do último número, a seta rola a página, e não pula para fora da tabela.
        KeyboardNavigation.SetDirectionalNavigation(this, KeyboardNavigationMode.Contained);
        RequestBringIntoView += Aparecer;
        Loaded += (_, _) => Acompanhar(Parent as ScrollViewer);
        Unloaded += (_, _) => Acompanhar(null);
    }

    /// <summary>A pessoa quer ver a conta de um número.</summary>
    public event EventHandler<ContaPedida>? Pediu;

    /// <summary>O número em que a pessoa parou.</summary>
    internal Button? Parada => _aqui?.Botao;

    public Quadro? Quadro { get => (Quadro?)GetValue(QuadroProperty); set => SetValue(QuadroProperty, value); }

    private double Altura => Grade.GetEstreita(this) ? LinhaEstreita : Linha;

    protected override Size MeasureOverride(Size disponivel)
    {
        _naturais = new double[_celulas.Count == 0 ? 0 : _celulas.Max(c => c.Coluna) + 1];
        var doTexto = Quadro is { TituloDoTexto.Length: > 0, ComSituacao: false } ? _naturais.Length - 1 : -1;
        foreach (var (caixa, _, coluna) in _celulas)
        {
            caixa.Measure(new(coluna == doTexto ? _larguraDoTexto : double.PositiveInfinity, double.PositiveInfinity));
            _naturais[coluna] = Math.Max(_naturais[coluna], Math.Ceiling(caixa.DesiredSize.Width));
        }
        if (_naturais.Length is > 1 and <= Muitas + 1)
        {
            _naturais[0] = Math.Max(_naturais[0], Math.Min(PrimeiraColuna, disponivel.Width - _naturais[1..].Sum()));
        }
        _corte.Measure(disponivel);
        return new(_naturais.Sum(), _celulas.Count == 0 ? 0 : (_celulas[^1].Linha + 1) * Altura);
    }

    protected override Size ArrangeOverride(Size final)
    {
        if (Quadro is { TituloDoTexto.Length: > 0, ComSituacao: false })
        {
            // Só aqui se sabe a largura de verdade: dentro da rolagem, a medida vem sem limite.
            var lugar = Math.Max(MenorTexto, Math.Floor(final.Width - _naturais[..^1].Sum()));
            if (Math.Abs(lugar - _larguraDoTexto) >= 1)
            {
                _larguraDoTexto = lugar;
                InvalidateMeasure();
            }
        }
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

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        e.Handled |= Keyboard.Modifiers == ModifierKeys.None && Andar(e.Key);
    }

    /// <summary>Vai ao número vizinho ou à ponta da linha. O traço não tem conta, e fica para trás.</summary>
    private bool Andar(Key tecla)
    {
        if (_aqui is not { Linha: var linha, Coluna: var coluna })
        {
            return false;
        }
        var destino = tecla switch
        {
            Key.Left => _numeros.FindLast(n => n.Linha == linha && n.Coluna < coluna),
            Key.Right => _numeros.Find(n => n.Linha == linha && n.Coluna > coluna),
            Key.Up => _numeros.FindLast(n => n.Coluna == coluna && n.Linha < linha),
            Key.Down => _numeros.Find(n => n.Coluna == coluna && n.Linha > linha),
            Key.Home => _numeros.Find(n => n.Linha == linha),
            Key.End => _numeros.FindLast(n => n.Linha == linha),
            _ => null,
        };
        return destino is not null && destino.Botao.Focus();
    }

    private void Montar(Quadro? antes)
    {
        var comFoco = _aqui is { Botao.IsFocused: true } ? _aqui : null;
        Children.Clear();
        _celulas.Clear();
        _numeros.Clear();
        _aqui = null;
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
            Explicacao.SetTermo(titulo, q.Colunas[c]);
            Celula(titulo, 0, c + 1, muitas);
        }
        if (q.ComSituacao)
        {
            var situacao = Texto("Situação", "Suave");
            Explicacao.SetTermo(situacao, situacao.Text);
            Celula(situacao, 0, q.Colunas.Count + 1, muitas, aEsquerda: true);
        }
        else if (q.TituloDoTexto.Length > 0)
        {
            Celula(Texto(q.TituloDoTexto, "Suave"), 0, q.Colunas.Count + 1, muitas, aEsquerda: true);
        }
        for (var i = 0; i < q.Linhas.Count; i++)
        {
            var linha = q.Linhas[i];
            var nome = DaLinha(linha.Titulo, linha);
            Explicacao.SetTermo(nome, linha.Titulo);
            Celula(nome, i + 1, 0, muitas);
            for (var c = 0; c < linha.Celulas.Count; c++)
            {
                FrameworkElement celula = DaLinha(linha.Celulas[c], linha);
                if (q.Conta(i, c) is { } conta)
                {
                    celula = Botao(celula, i + 1, c + 1, conta);
                }
                AutomationProperties.SetName(celula, $"{linha.Titulo}, {q.Colunas[c]}: {linha.Celulas[c]}");
                Celula(celula, i + 1, c + 1, muitas);
            }
            if (q.ComSituacao)
            {
                Celula(DaSituacao(linha), i + 1, q.Colunas.Count + 1, muitas, aEsquerda: true);
            }
            else if (q.TituloDoTexto.Length > 0)
            {
                var texto = Texto(linha.Texto, "Suave");
                (texto.TextTrimming, texto.ToolTip) = (TextTrimming.CharacterEllipsis, linha.Texto.Length > 0 ? linha.Texto : null);
                AutomationProperties.SetName(texto, linha.Texto.Length > 0 ? $"{linha.Titulo}, {q.TituloDoTexto}: {linha.Texto}" : "");
                Celula(texto, i + 1, q.Colunas.Count + 1, muitas, aEsquerda: true);
            }
        }
        SetZIndex(_corte, 4);
        Children.Add(_corte);
        InvalidateMeasure();
        Voltar(comFoco, 1 + (q.Escolhida ?? 1));
        if (q.Escolhida is { } escolhida && (antes?.Escolhida, antes?.Colunas.Count) != (escolhida, q.Colunas.Count))
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Mostrar(0, escolhida + 1));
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

    /// <summary>
    /// Refeita a tabela, quem estava em um número continua nele: no mesmo lugar ou, se a coluna andou, onde ele foi parar.
    /// Fora isso, o Tab entra pelo primeiro número do período escolhido.
    /// </summary>
    private void Voltar(Numero? antes, int doPeriodo)
    {
        var volta = _numeros.Where(n => n.Conta.Equals(antes?.Conta)).MinBy(n => (n.Linha != antes!.Linha, Math.Abs(n.Coluna - antes.Coluna)))
            ?? _numeros.Find(n => n.Coluna == doPeriodo) ?? _numeros.FirstOrDefault();
        if (volta is null)
        {
            return;
        }
        Parar(volta);
        if (antes is not null)
        {
            FocusManager.SetFocusedElement(FocusManager.GetFocusScope(this), volta.Botao);
        }
    }

    // O Tab volta ao número em que a pessoa parou, e não passa pelos outros.
    private void Parar(Numero numero)
    {
        if (_aqui is not null)
        {
            _aqui.Botao.IsTabStop = false;
        }
        (_aqui, numero.Botao.IsTabStop) = (numero, true);
    }

    private Button Botao(FrameworkElement texto, int linha, int coluna, ContaPedida conta)
    {
        var numero = new Numero(new() { Content = texto, IsTabStop = false }, linha, coluna, conta);
        numero.Botao.SetResourceReference(StyleProperty, "NumeroComConta");
        numero.Botao.GotFocus += (_, _) => Parar(numero);
        numero.Botao.Click += (_, _) => Pediu?.Invoke(this, conta);
        _numeros.Add(numero);
        return numero.Botao;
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
        Explicacao.SetTermo(nome, s.Nome());
        nome.Margin = new(6, 0, 0, 0);
        AutomationProperties.SetName(nome, $"{linha.Titulo}, situação: {s.Nome()}");
        return new() { Orientation = Orientation.Horizontal, Children = { new Marca { Situacao = s, VerticalAlignment = VerticalAlignment.Center }, nome } };
    }

    private void Celula(FrameworkElement? conteudo, int linha, int coluna, bool muitas, bool aEsquerda = false)
    {
        var (primeira, fixa) = (coluna == 0, linha == 0 || linha == _fixa);
        // O vão entre as colunas fica dos dois lados do número: a marca do mouse não encosta nele.
        Thickness vao = primeira ? default : aEsquerda ? new(22, 0, 0, 0) : muitas ? new(3, 0, 3, 0) : new(18, 0, 6, 0);
        if (conteudo is Button numero)
        {
            // O número inteiro responde ao mouse, e não só os algarismos.
            (numero.Padding, vao) = (vao, default);
        }
        else if (conteudo is not null)
        {
            conteudo.HorizontalAlignment = primeira || aEsquerda ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        }
        var caixa = new Border
        {
            Child = conteudo,
            Padding = vao,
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

    // A rolagem não sabe do cabeçalho, dos títulos e da linha fixa: deixaria o número com o foco atrás deles.
    private void Aparecer(object quem, RequestBringIntoViewEventArgs e)
    {
        if (_rolagem is not null && _numeros.Find(n => n.Botao == e.TargetObject) is { } numero)
        {
            e.Handled = true;
            // O foco pode chegar a uma tabela que acabou de ser refeita, ainda sem medidas.
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Mostrar(numero.Linha, numero.Coluna));
        }
    }

    /// <summary>Rola só o que falta para a célula aparecer inteira. No cabeçalho, só para o lado.</summary>
    private void Mostrar(int linha, int coluna)
    {
        if (_rolagem is not { } r || coluna + 1 >= _esquerdas.Length)
        {
            return;
        }
        static double Entre(double agora, double minimo, double maximo) => Math.Min(Math.Max(agora, minimo), maximo);
        r.ScrollToHorizontalOffset(Entre(r.HorizontalOffset, _esquerdas[coluna + 1] - r.ViewportWidth, _esquerdas[coluna] - _esquerdas[1]));
        if (linha > 0 && linha != _fixa)
        {
            // A linha fixa fica embaixo de quem vem antes dela e, para quem vem depois, encosta no cabeçalho.
            var (emCima, embaixo) = linha < _fixa ? (Altura, Altura + 1) : (_fixa > 0 ? (2 * Altura) + 1 : Altura, 0);
            r.ScrollToVerticalOffset(Entre(r.VerticalOffset, ((linha + 1) * Altura) + embaixo - r.ViewportHeight, (linha * Altura) - emCima));
        }
    }

    /// <summary>Um número que abre a conta dele, e onde ele está.</summary>
    private sealed record Numero(Button Botao, int Linha, int Coluna, ContaPedida Conta);
}
