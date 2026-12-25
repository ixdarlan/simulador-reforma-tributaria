namespace Simulador.Motor;

/// <summary>B menos A.</summary>
public sealed record DiferencaDoPeriodo(string Periodo, Apuracao A, Apuracao B)
{
    public decimal Impostos => B.TotalTributos - A.TotalTributos;

    public decimal Preco => B.PrecoFinal - A.PrecoFinal;

    public decimal Sobra => B.PrecoLiquido - A.PrecoLiquido;
}

/// <summary>Duas vendas lado a lado.</summary>
public static class CompararVendas
{
    /// <summary>Só hoje quando uma das duas não tem conta na reforma. O início da cobrança é o de A: sem isso os períodos não casam.</summary>
    public static IReadOnlyList<DiferencaDoPeriodo> Calcular(Operacao a, Operacao b, Hipoteses ha, Hipoteses hb, ITabelas t)
    {
        hb = hb with { InicioDaCobranca = ha.InicioDaCobranca };
        List<DiferencaDoPeriodo> linhas = [new(CalculoHoje.Id, CalculoHoje.Calcular(a, ha, t), CalculoHoje.Calcular(b, hb, t))];
        if (Comparador.MotivoSemConta(a, ha, t) is null && Comparador.MotivoSemConta(b, hb, t) is null)
        {
            linhas.AddRange(Comparador.Periodos(a, ha, t).Zip(Comparador.Periodos(b, hb, t), (x, y) => new DiferencaDoPeriodo(x.Periodo, x, y)));
        }
        return linhas;
    }
}
