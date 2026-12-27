using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Simulador.App.Base;
using Simulador.Relatorio;

namespace Simulador.App.Controles;

/// <summary>
/// Os pontos, os valores, os períodos e as linhas da régua. Não recebe clique nem foco.
/// Cada cor de cada coluna é uma geometria só, congelada: são cerca de mil pontos por gráfico.
/// </summary>
public sealed class DesenhoDaRegua : FrameworkElement
{
    /// <summary>O lugar do valor em cima e do período embaixo. O colchete da projeção só entra quando sobra altura.</summary>
    private const double Topo = 34, AlturaDoValor = 24, Pe = 28, PeComColchete = 44, AlturaParaOColchete = 180, EntreOsValores = 8, DaEtiqueta = 14;

    private static readonly DependencyProperty AndamentoProperty = DependencyProperty.Register(
        "Andamento", typeof(double), typeof(DesenhoDaRegua), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Com zoom, o canto do desenho pode cair no meio de um pixel. Esta guia o leva para o pixel inteiro, e tudo anda junto com ele.
    /// As do WPF são duas, no topo e no pé: os pontos seguiriam a do pé, que não é múltiplo deles.
    /// </summary>
    private static readonly GuidelineSet _canto = Congelada(new([0], [0]));

    private Indicador? _indicador;
    private string? _escolhido;
    private IReadOnlyList<Coluna> _colunas = [], _antes = [];

    public DesenhoDaRegua()
    {
        Loaded += (_, _) => Tema.Mudou += InvalidateVisual;
        Unloaded += (_, _) => Tema.Mudou -= InvalidateVisual;
        SizeChanged += (_, _) => Refazer?.Invoke();
    }

    /// <summary>Mudou o tamanho ou a escala da tela: a conta das linhas é outra.</summary>
    internal Action? Refazer { get; set; }

    /// <summary>Uma cor de uma coluna, e as linhas de pontos que a coluna ocupa.</summary>
    private sealed record Coluna(IReadOnlyList<(Geometry Forma, string Cor)> Formas, int Linhas, bool Abaixo);

    internal GeometriaDePontos? Geometria { get; private set; }

    internal IReadOnlyList<string> Valores { get; private set; } = [];

    internal IReadOnlyList<string> Periodos { get; private set; } = [];

    /// <summary>As colunas de um gráfico de diferença que não têm ponto por serem iguais à referência: vazias, pareceriam zero.</summary>
    internal IReadOnlyList<int> Iguais => EhDiferenca && Geometria is { } g ? [.. Enumerable.Range(0, g.Colunas.Count).Where(i => g.Colunas[i].Faixas.Count == 0)] : [];

    internal bool TemColchete => ActualHeight >= AlturaParaOColchete;

    private double Escala => VisualTreeHelper.GetDpi(this).DpiScaleX * Ampliacao.GetEscala(this);

    /// <summary>Um pixel de verdade.</summary>
    private double Pixel => 1 / Escala;

    private double Ponto => Math.Round(4 * Escala) / Escala;

    private double Vao => Math.Max(1, Math.Round(2 * Escala)) / Escala;

    private double Passo => Ponto + Vao;

    private int Linhas => Math.Max(2, (int)((ActualHeight - Topo - (TemColchete ? PeComColchete : Pe)) / Passo + 0.001));

    /// <summary>Onde a barra mais baixa encosta.</summary>
    private double Chao => NoPixel(Topo + Linhas * Passo + 2);

    /// <summary>De onde as barras saem: a base, ou a linha de hoje quando o gráfico é de diferença.</summary>
    private double Eixo => Chao - (Geometria?.LinhasAbaixo ?? 0) * Passo;

    private double LarguraDaColuna => ActualWidth / Math.Max(1, _indicador?.Serie.Count ?? 1);

    private bool EhDiferenca => _indicador?.Partes is null;

    internal void Mostrar(Indicador indicador, string? periodo, Duration? crescendo)
    {
        var mesmoTipo = _indicador?.Partes is null == indicador.Partes is null;
        (_indicador, _escolhido) = (indicador, periodo);
        Geometria = indicador.Geometria(Linhas);
        Valores = Caber(EntreOsValores, v => v.Valor, FormatoBr.Numero, FormatoBr.SemCentavosAteUmMilhao, FormatoBr.Abreviado);
        Periodos = Caber(DaEtiqueta, v => v.Periodo, Textos.NaRegua, Textos.NaReguaCurto);
        _antes = mesmoTipo ? _colunas : [];
        _colunas = Geometria is { } g ? [.. g.Colunas.Select((c, i) => Preparar(c, i, g.PontosPorLinha))] : [];
        BeginAnimation(AndamentoProperty, crescendo is { } tempo
            ? new DoubleAnimation(0, 1, tempo) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop }
            : null);
        InvalidateVisual();
    }

    /// <summary>O primeiro jeito de escrever que cabe em todas as colunas. Se nenhum couber, o último.</summary>
    private IReadOnlyList<string> Caber<T>(double alemDoTexto, Func<ValorDoPeriodo, T> parte, params Func<T, string>[] jeitos)
    {
        IReadOnlyList<string> textos = [];
        foreach (var jeito in jeitos)
        {
            textos = [.. _indicador!.Serie.Select(v => jeito(parte(v)))];
            if (textos.All(t => Tinta.Texto(this, t, 12, "Texto", forte: true).Width <= LarguraDaColuna - alemDoTexto))
            {
                break;
            }
        }
        return textos;
    }

    internal void Escolher(string? periodo)
    {
        _escolhido = periodo;
        InvalidateVisual();
    }

    /// <summary>O fundo da coluna escolhida: da linha do valor até a base, ou só atrás do valor quando há uma frase no lugar dos pontos.</summary>
    internal Rect Acesa(int coluna) => new(NoPixel(coluna * LarguraDaColuna + 5), 0, NoPixel(Math.Max(0, LarguraDaColuna - 10)), Geometria is null ? AlturaDoValor : Chao + 2);

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == Ampliacao.EscalaProperty)
        {
            Refazer?.Invoke();
        }
    }

    protected override void OnDpiChanged(DpiScale antes, DpiScale depois)
    {
        base.OnDpiChanged(antes, depois);
        Refazer?.Invoke();
    }

    private double NoPixel(double valor) => Math.Round(valor * Escala) / Escala;

    private Coluna Preparar(ColunaDePontos coluna, int i, int porLinha)
    {
        var esquerda = NoPixel(i * LarguraDaColuna + (LarguraDaColuna - (porLinha * Passo - Vao)) / 2);
        var formas = new List<(Geometry, string)>();
        var n = 0;
        foreach (var faixa in coluna.Faixas)
        {
            // Par e ímpar: o quadrado de dentro abre o buraco do ponto vazado, sem depender de contorno.
            var forma = new StreamGeometry { FillRule = FillRule.EvenOdd };
            using (var traco = forma.Open())
            {
                for (var ate = n + faixa.Pontos; n < ate; n++)
                {
                    var linha = n / porLinha;
                    var (x, y) = (esquerda + n % porLinha * Passo, coluna.AbaixoDaLinha ? Eixo + Vao + linha * Passo : Eixo - (linha + 1) * Passo);
                    Quadrado(traco, x, y, Ponto);
                    if (faixa.Vazado)
                    {
                        Quadrado(traco, x + Pixel, y + Pixel, Ponto - 2 * Pixel);
                    }
                }
            }
            forma.Freeze();
            formas.Add((forma, faixa.Camada?.ToString() ?? "Apoio"));
        }
        return new(formas, (n + porLinha - 1) / porLinha, coluna.AbaixoDaLinha);
    }

    private static void Quadrado(StreamGeometryContext traco, double x, double y, double lado)
    {
        traco.BeginFigure(new(x, y), true, true);
        traco.PolyLineTo([new(x + lado, y), new(x + lado, y + lado), new(x, y + lado)], false, false);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_indicador is not { } indicador || ActualWidth < 1 || ActualHeight < 1)
        {
            return;
        }
        dc.PushGuidelineSet(_canto);
        if (!EhDiferenca)
        {
            Linha(dc, Chao, new(Tinta.Pincel(this, "Borda"), Pixel), 0.55);
        }
        for (var i = 0; i < _colunas.Count; i++)
        {
            var acesa = indicador.Serie[i].Periodo == _escolhido;
            dc.PushOpacity(acesa ? 1 : 0.86);
            Barra(dc, i, acesa);
            dc.Pop();
        }
        LinhaDeHoje(dc);
        foreach (var i in Iguais)
        {
            Igual(dc, i);
        }
        for (var i = 0; i < indicador.Serie.Count; i++)
        {
            Rotulos(dc, i, indicador.Serie[i].Periodo);
        }
        Colchete(dc, indicador);
        dc.Pop();
    }

    private static GuidelineSet Congelada(GuidelineSet guias)
    {
        guias.Freeze();
        return guias;
    }

    /// <summary>A barra pronta, ou no meio do caminho entre a altura de antes e a de agora, contada em linhas inteiras.</summary>
    private void Barra(DrawingContext dc, int i, bool acesa)
    {
        var agora = _colunas[i];
        var andamento = (double)GetValue(AndamentoProperty);
        if (andamento >= 1)
        {
            Pintar(agora);
            return;
        }
        var antes = i < _antes.Count && _antes[i].Abaixo == agora.Abaixo ? _antes[i] : null;
        var visiveis = (int)Math.Round((antes?.Linhas ?? 0) + (agora.Linhas - (antes?.Linhas ?? 0)) * andamento);
        Recortar(agora, 0, Math.Min(visiveis, agora.Linhas));
        if (antes is not null && visiveis > agora.Linhas)
        {
            Recortar(antes, agora.Linhas, visiveis);
        }

        void Recortar(Coluna coluna, int de, int ate)
        {
            var altura = Math.Max(0, ate - de) * Passo;
            dc.PushClip(new RectangleGeometry(new(i * LarguraDaColuna, coluna.Abaixo ? Eixo + Vao + de * Passo : Eixo - ate * Passo, LarguraDaColuna, altura)));
            Pintar(coluna);
            dc.Pop();
        }

        void Pintar(Coluna coluna)
        {
            foreach (var (forma, cor) in coluna.Formas)
            {
                // Diferença não é tributo: não usa violeta, e na coluna escolhida fica mais forte.
                dc.DrawGeometry(Tinta.Pincel(this, EhDiferenca && acesa ? "Texto" : cor), null, forma);
            }
        }
    }

    private void LinhaDeHoje(DrawingContext dc)
    {
        var altura = Geometria switch
        {
            null => NoPixel((Topo + Chao) / 2 + 24),
            { } g when EhDiferenca => NoPixel(Eixo),
            { } g => NoPixel(Chao - (double)(g.Hoje / g.ValorDoPonto / g.PontosPorLinha) * Passo),
        };
        Linha(dc, altura, new(Tinta.Pincel(this, "Apoio"), Pixel) { DashStyle = new([6 * Escala, 4 * Escala], 0) }, 0.8);
        var hoje = Tinta.Texto(this, _indicador!.Referencia.NaLinha, 12, "Apoio");
        // À direita, a não ser que a última barra chegue lá: aí a palavra vai para o vão entre as duas primeiras, onde nunca há ponto.
        var chega = _colunas.Count > 0 && (_colunas[^1] is { Abaixo: false } ultima && ultima.Linhas > 0 && Eixo - ultima.Linhas * Passo < altura
            || Geometria!.LinhasAcima > 0 && Iguais.Contains(_colunas.Count - 1));
        dc.DrawText(hoje, new(NoPixel(chega ? LarguraDaColuna - hoje.Width / 2 : ActualWidth - hoje.Width), altura - 2 - hoje.Height));
    }

    /// <summary>"igual", encostado na linha: em cima dela ou, quando todas as barras descem e ela está no alto, embaixo.</summary>
    private void Igual(DrawingContext dc, int i)
    {
        var texto = Tinta.Texto(this, "igual", 12, "Apoio");
        var y = Geometria!.LinhasAcima > 0 ? Eixo - 2 - texto.Height : Eixo + 2;
        dc.DrawText(texto, new(NoPixel((i + 0.5) * LarguraDaColuna - texto.Width / 2), NoPixel(y)));
    }

    private void Linha(DrawingContext dc, double y, Pen caneta, double opacidade)
    {
        dc.PushOpacity(opacidade);
        dc.DrawLine(caneta, new(0, y + Pixel / 2), new(ActualWidth, y + Pixel / 2));
        dc.Pop();
    }

    private void Rotulos(DrawingContext dc, int i, string periodo)
    {
        var acesa = periodo == _escolhido;
        var meio = (i + 0.5) * LarguraDaColuna;
        var valor = Tinta.Texto(this, Valores[i], 12, acesa ? "Texto" : "Apoio", acesa);
        dc.DrawText(valor, new(meio - valor.Width / 2, 3));

        var nome = Tinta.Texto(this, Periodos[i], 12, acesa ? "TextoNoAcento" : "Apoio", acesa);
        var etiqueta = new Rect(NoPixel(meio - (nome.Width + DaEtiqueta) / 2), Chao + 5, NoPixel(nome.Width + DaEtiqueta), 20);
        if (acesa)
        {
            dc.DrawRoundedRectangle(Tinta.Pincel(this, "Acento"), null, etiqueta, 6, 6);
        }
        dc.DrawText(nome, new(meio - nome.Width / 2, etiqueta.Y + (etiqueta.Height - nome.Height) / 2));
    }

    /// <summary>Quais períodos são projeção. Baixa, a régua não tem lugar para isto, e a legenda diz.</summary>
    private void Colchete(DrawingContext dc, Indicador indicador)
    {
        var projetados = Enumerable.Range(0, _colunas.Count).Where(i => Geometria!.Colunas[i].Faixas.Any(f => f.Vazado)).ToList();
        var texto = Tinta.Texto(this, "projeção em ponto vazado", 12, "Apoio");
        if (!TemColchete || projetados.Count == 0)
        {
            return;
        }
        var (de, ate) = (NoPixel(projetados[0] * LarguraDaColuna + 8), NoPixel((projetados[^1] + 1) * LarguraDaColuna - 8));
        var (y, meio) = (NoPixel(Chao + 33), (de + ate) / 2);
        if (ate - de < texto.Width + 40)
        {
            return;
        }
        var caneta = new Pen(Tinta.Pincel(this, "Borda"), Pixel);
        var m = Pixel / 2;
        dc.PushOpacity(0.7);
        dc.DrawLine(caneta, new(de, y + m), new(NoPixel(meio - texto.Width / 2 - 8), y + m));
        dc.DrawLine(caneta, new(NoPixel(meio + texto.Width / 2 + 8), y + m), new(ate, y + m));
        dc.DrawLine(caneta, new(de + m, y - 3), new(de + m, y));
        dc.DrawLine(caneta, new(ate - m, y - 3), new(ate - m, y));
        dc.Pop();
        dc.DrawText(texto, new(meio - texto.Width / 2, y + m - texto.Height / 2));
    }
}
