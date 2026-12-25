namespace Simulador.Relatorio;

/// <summary>Um valor por período, para o que se compara com hoje: preço, sobra, custo.</summary>
public sealed record ValorDoPeriodo(string Periodo, decimal Valor, bool Projecao);

/// <summary>Pontos seguidos da mesma cor. Sem camada, é uma diferença contra hoje.</summary>
public sealed record FaixaDePontos(Camada? Camada, int Pontos, bool Vazado, decimal Valor);

public sealed record ColunaDePontos(string Periodo, IReadOnlyList<FaixaDePontos> Faixas, decimal Valor, bool AbaixoDaLinha);

/// <summary>
/// Quantos pontos cada período recebe e quanto vale cada um. Só conta, sem desenho: a tela, o PDF e o SVG usam a mesma.
/// </summary>
public sealed record GeometriaDePontos(decimal ValorDoPonto, int PontosPorLinha, int LinhasAcima, int LinhasAbaixo, decimal Hoje, IReadOnlyList<ColunaDePontos> Colunas)
{
    private const int MaisEstreita = 4, MaisLarga = 6;

    /// <summary>As partes uma em cima da outra, a partir do zero.</summary>
    public static GeometriaDePontos Empilhar(IReadOnlyList<SerieDoPeriodo> series, decimal hoje, int linhas)
    {
        decimal[] totais = [.. series.Select(s => s.Partes.Sum(p => p.Valor))];
        var maior = totais.Append(hoje).Max();
        var (ponto, largura) = Escolher((ponto, largura) => Linhas(Pontos(maior, ponto), largura) <= linhas);
        ColunaDePontos[] colunas = [.. series.Zip(totais, (s, total) => new ColunaDePontos(s.Periodo, Repartir(s.Partes, total, ponto, linhas * largura), total, false))];
        return new(ponto, largura, colunas.Max(c => Linhas(c.Faixas.Sum(f => f.Pontos), largura)), 0, hoje, colunas);
    }

    /// <summary>O que passa de hoje sobe, o que falta desce. Nulo quando nada muda.</summary>
    public static GeometriaDePontos? Diferencas(IReadOnlyList<ValorDoPeriodo> valores, decimal hoje, int linhas)
    {
        var acima = valores.Max(v => v.Valor - hoje);
        var abaixo = valores.Max(v => hoje - v.Valor);
        if (acima <= 0 && abaixo <= 0)
        {
            return null;
        }
        // Subir e descer no mesmo gráfico pede uma linha de cada lado, no mínimo.
        linhas = Math.Max(2, linhas);
        var (ponto, largura) = Escolher((ponto, largura) => Linhas(AoMenosUm(acima, ponto), largura) + Linhas(AoMenosUm(abaixo, ponto), largura) <= linhas);
        return new(ponto, largura, Linhas(AoMenosUm(acima, ponto), largura), Linhas(AoMenosUm(abaixo, ponto), largura), hoje,
            [.. valores.Select(v => new ColunaDePontos(v.Periodo,
                v.Valor == hoje ? [] : [new(null, AoMenosUm(Math.Abs(v.Valor - hoje), ponto), v.Projecao, v.Valor - hoje)], v.Valor, v.Valor < hoje))]);
    }

    /// <summary>O menor ponto de 1, 2, 2,5 ou 5 vezes uma potência de dez, a partir de um centavo, e com ele a barra mais estreita que cabe.</summary>
    private static (decimal Ponto, int Largura) Escolher(Func<decimal, int, bool> cabe)
    {
        for (var potencia = 0.01m; ; potencia *= 10)
        {
            foreach (var vezes in new[] { 1, 2, 2.5m, 5 })
            {
                if (cabe(potencia * vezes, MaisLarga))
                {
                    return (potencia * vezes, Enumerable.Range(MaisEstreita, MaisLarga - MaisEstreita + 1).First(l => cabe(potencia * vezes, l)));
                }
            }
        }
    }

    /// <summary>Um milhão de pontos já não cabe em gráfico nenhum. O limite evita estourar o inteiro enquanto o valor do ponto ainda é pequeno.</summary>
    private static int Pontos(decimal valor, decimal ponto) => (int)Math.Round(Math.Min(valor / ponto, 1_000_000), MidpointRounding.AwayFromZero);

    private static int AoMenosUm(decimal valor, decimal ponto) => valor > 0 ? Math.Max(1, Pontos(valor, ponto)) : 0;

    private static int Linhas(int pontos, int largura) => (pontos + largura - 1) / largura;

    /// <summary>
    /// Cada camada recebe a parte inteira da sua divisão, e ao menos um ponto. O que falta para o total vai para as maiores
    /// sobras, entre as que valem um ponto ou mais. Se os mínimos passarem do alto, o excesso sai da maior.
    /// </summary>
    private static List<FaixaDePontos> Repartir(IReadOnlyList<ParteDaBarra> partes, decimal total, decimal ponto, int cabem)
    {
        var visiveis = partes.Where(p => p.Valor > 0).ToList();
        int[] pontos = [.. visiveis.Select(p => Math.Max(1, (int)(p.Valor / ponto)))];
        var falta = Pontos(total, ponto) - pontos.Sum();
        foreach (var i in Enumerable.Range(0, pontos.Length).Where(i => visiveis[i].Valor >= ponto).OrderByDescending(i => visiveis[i].Valor / ponto % 1).Take(Math.Max(0, falta)))
        {
            pontos[i]++;
        }
        if (pontos.Sum() - cabem is > 0 and var excesso)
        {
            pontos[Array.IndexOf(pontos, pontos.Max())] -= excesso;
        }
        return [.. visiveis.Zip(pontos, (p, n) => new FaixaDePontos(p.Camada, n, p.Projecao, p.Valor))];
    }
}
