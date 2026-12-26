using Simulador.Motor;

namespace Simulador.Relatorio;

public readonly record struct Retangulo(double X, double Y, double Largura, double Altura)
{
    public double Base => Y + Altura;
}

/// <summary>Os pontos de um imposto em um período. No vazado, cada ponto é um quadrado com outro dentro, e pinta-se só o que fica entre os dois.</summary>
public sealed record FaixaNoPapel(Camada Camada, bool Vazado, IReadOnlyList<Retangulo> Quadrados);

/// <param name="Meio">Onde o valor e o nome do período se centram.</param>
public sealed record ColunaNoPapel(string Periodo, double Meio, decimal Valor, bool Projecao, IReadOnlyList<FaixaNoPapel> Faixas);

/// <summary>Os impostos de cada período em pontos, com o lugar de cada quadrado. O PDF e o SVG desenham a mesma, que é a da tela.</summary>
/// <param name="ValorDoPonto">Nulo quando não há imposto nenhum, e aí não há pontos.</param>
public sealed record ReguaNoPapel(IReadOnlyList<ColunaNoPapel> Colunas, double AlturaDeHoje, decimal? ValorDoPonto)
{
    public const string Titulo = "Impostos em cada período";

    /// <summary>O ponto ocupa cinco sextos do passo, como na tela.</summary>
    public static ReguaNoPapel Montar(Resultado r, Retangulo area, double passo)
    {
        var series = Camadas.DosImpostos(r);
        var hoje = r.Hoje.TotalTributos;
        var g = hoje == 0 && r.Periodos.All(a => a.TotalTributos == 0) ? null : GeometriaDePontos.Empilhar(series, hoje, (int)(area.Altura / passo));
        var (ponto, fio) = (passo * 5 / 6, passo / 6);
        var largura = area.Largura / series.Count;

        FaixaNoPapel[] Faixas(int coluna)
        {
            if (g is null)
            {
                return [];
            }
            var esquerda = area.X + largura * coluna + (largura - (g.PontosPorLinha * passo - fio)) / 2;
            var n = 0;
            return [.. g.Colunas[coluna].Faixas.Select(f =>
            {
                var quadrados = new List<Retangulo>();
                for (var ate = n + f.Pontos; n < ate; n++)
                {
                    var (x, y) = (esquerda + n % g.PontosPorLinha * passo, area.Base - (n / g.PontosPorLinha + 1) * passo);
                    quadrados.Add(new(x, y, ponto, ponto));
                    if (f.Vazado)
                    {
                        quadrados.Add(new(x + fio, y + fio, ponto - 2 * fio, ponto - 2 * fio));
                    }
                }
                return new FaixaNoPapel(f.Camada!.Value, f.Vazado, quadrados);
            })];
        }

        return new([.. r.Periodos.Select((a, i) => new ColunaNoPapel(a.Periodo, area.X + largura * (i + 0.5), a.TotalTributos, a.Situacao == Situacao.Projecao, Faixas(i)))],
            g is null ? area.Base : area.Base - (double)(hoje / g.ValorDoPonto / g.PontosPorLinha) * passo, g?.ValorDoPonto);
    }

    /// <summary>Só o que existe nesta venda, na ordem da barra.</summary>
    public IEnumerable<Camada> Presentes => Colunas.SelectMany(c => c.Faixas).Select(f => f.Camada).Distinct().Order();

    /// <summary>"cada ponto vale R$ 5,00 · ponto vazado é projeção · linha tracejada é hoje".</summary>
    public string Legenda => string.Join(" · ", new[]
    {
        ValorDoPonto is { } v ? Textos.CadaPonto(v) : "",
        Colunas.Any(c => c.Faixas.Any(f => f.Vazado)) ? "ponto vazado é projeção" : "",
        "linha tracejada é hoje",
    }.Where(p => p.Length > 0));
}
