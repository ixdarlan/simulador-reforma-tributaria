using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using Simulador.App.Telas;

namespace Simulador.App.Controles;

/// <summary>Desenha um <see cref="Quadro"/>: títulos à esquerda, números alinhados à direita.</summary>
public sealed class TabelaNaTela : Grid
{
    public static readonly DependencyProperty QuadroProperty = DependencyProperty.Register(
        nameof(Quadro), typeof(Quadro), typeof(TabelaNaTela), new(null, (d, _) => ((TabelaNaTela)d).Montar()));

    /// <summary>Algarismos da mesma largura: assim os centavos ficam um embaixo do outro.</summary>
    public TabelaNaTela() => Typography.SetNumeralAlignment(this, FontNumeralAlignment.Tabular);

    public Quadro? Quadro { get => (Quadro?)GetValue(QuadroProperty); set => SetValue(QuadroProperty, value); }

    private void Montar()
    {
        Children.Clear();
        ColumnDefinitions.Clear();
        RowDefinitions.Clear();
        if (Quadro is not { } q)
        {
            return;
        }
        ColumnDefinitions.Add(new() { Width = GridLength.Auto, MinWidth = 190 });
        foreach (var _ in q.Colunas)
        {
            ColumnDefinitions.Add(new() { Width = GridLength.Auto, MinWidth = q.Colunas.Count > 5 ? 74 : 112 });
        }
        for (var c = 0; c < q.Colunas.Count; c++)
        {
            Celula(q.Colunas[c], 0, c + 1, "Suave", false);
        }
        for (var i = 0; i < q.Linhas.Count; i++)
        {
            var linha = q.Linhas[i];
            if (linha.Separada)
            {
                var fio = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top };
                fio.SetResourceReference(Border.BackgroundProperty, "Fio");
                SetRow(fio, i + 1);
                SetColumnSpan(fio, q.Colunas.Count + 1);
                Children.Add(fio);
            }
            Celula(linha.Titulo, i + 1, 0, "Corpo", linha.Forte);
            for (var c = 0; c < linha.Celulas.Count; c++)
            {
                var texto = Celula(linha.Celulas[c], i + 1, c + 1, q.UltimaColunaEmApoio && c == linha.Celulas.Count - 1 ? "Suave" : "Corpo", linha.Forte);
                AutomationProperties.SetName(texto, $"{linha.Titulo}, {q.Colunas[c]}: {linha.Celulas[c]}");
            }
        }
    }

    private TextBlock Celula(string texto, int linha, int coluna, string estilo, bool forte)
    {
        while (RowDefinitions.Count <= linha)
        {
            RowDefinitions.Add(new() { Height = GridLength.Auto });
        }
        var bloco = new TextBlock
        {
            Text = texto,
            Margin = new(coluna == 0 ? 0 : 14, 5, 0, 5),
            HorizontalAlignment = coluna == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        bloco.SetResourceReference(StyleProperty, estilo);
        bloco.TextWrapping = TextWrapping.NoWrap;
        if (forte)
        {
            bloco.FontWeight = FontWeights.SemiBold;
        }
        SetRow(bloco, linha);
        SetColumn(bloco, coluna);
        Children.Add(bloco);
        return bloco;
    }
}
