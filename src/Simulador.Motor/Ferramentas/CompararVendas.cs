namespace Simulador.Motor;

/// <summary>B menos A, só no que as duas contas calculam.</summary>
public sealed record DiferencaDoPeriodo(string Periodo, Apuracao A, Apuracao B)
{
    /// <summary>
    /// IRPJ, CSLL ou CPP que só um lado traz. O DAS junta os três (LC 123, art. 13), e fora dele eles dependem do lucro e da folha:
    /// somar de um lado só faria a diferença misturar tributos.
    /// </summary>
    public IReadOnlyList<Tributo> SoDeUmLado =>
        [.. new[] { Tributo.Irpj, Tributo.Csll, Tributo.Cpp }.Where(t => A.Tributos.ContainsKey(t) != B.Tributos.ContainsKey(t))];

    public decimal ImpostosDeA => A.TotalTributos - ForaDaDiferenca(A);

    public decimal ImpostosDeB => B.TotalTributos - ForaDaDiferenca(B);

    public decimal Impostos => ImpostosDeB - ImpostosDeA;

    public decimal Preco => B.PrecoFinal - A.PrecoFinal;

    /// <summary>A sobra na mesma base dos impostos: antes do que ficou fora da diferença.</summary>
    public decimal SobraDeA => A.PrecoLiquido + ForaDaDiferenca(A);

    public decimal SobraDeB => B.PrecoLiquido + ForaDaDiferenca(B);

    public decimal Sobra => SobraDeB - SobraDeA;

    public decimal ForaDaDiferenca(Apuracao de) => SoDeUmLado.Sum(de.Valor);
}

/// <summary>Duas vendas lado a lado.</summary>
public static class CompararVendas
{
    /// <summary>Vazio quando falta a resposta sobre o PIS e a Cofins de uma das duas. Só hoje quando uma das duas não tem conta na reforma. O início da cobrança é o de A: sem isso os períodos não casam.</summary>
    public static IReadOnlyList<DiferencaDoPeriodo> Calcular(Operacao a, Operacao b, Hipoteses ha, Hipoteses hb, ITabelas t)
    {
        hb = hb with { InicioDaCobranca = ha.InicioDaCobranca };
        if (Comparador.FaltaDoPisCofins(a, ha, t) is not null || Comparador.FaltaDoPisCofins(b, hb, t) is not null)
        {
            return [];
        }
        List<DiferencaDoPeriodo> linhas = [new(CalculoHoje.Id, CalculoHoje.Calcular(a, ha, t), CalculoHoje.Calcular(b, hb, t))];
        if (Comparador.MotivoSemConta(a, ha, t) is null && Comparador.MotivoSemConta(b, hb, t) is null)
        {
            linhas.AddRange(Comparador.Periodos(a, ha, t).Zip(Comparador.Periodos(b, hb, t), (x, y) => new DiferencaDoPeriodo(x.Periodo, x, y)));
        }
        return [.. linhas.Select(l => l.SoDeUmLado.Count == 0 ? l : l with { A = ComASeparacao(l, l.A, t), B = ComASeparacao(l, l.B, t) })];
    }

    /// <summary>Junta à conta as linhas que separam o que não se compara, para cada número da tela ter a sua.</summary>
    private static Apuracao ComASeparacao(DiferencaDoPeriodo l, Apuracao de, ITabelas t)
    {
        var m = new Memoria();
        IReadOnlyList<Fonte> fontes = [t.Norma("lc123"), t.Norma("metodo")];
        Operando[] fora = [.. l.SoDeUmLado.Where(de.Tributos.ContainsKey).Select(x => Operando.Reais(x.ToString().ToUpperInvariant(), de.Valor(x)))];
        var soma = fora.Length == 0 ? 0 : m.Somar("soDeUmLado", "O que fica fora da diferença", fora, "nada", de.Situacao, fontes);
        var sobreAVenda = m.Registrar("sobreAVenda", "Impostos sobre a venda, para comparar", fora.Length == 0 ? "{0}" : "{0} − {1}",
            [Operando.Reais("total de impostos", de.TotalTributos), Operando.Reais("fora da diferença", soma)], de.TotalTributos - soma, de.Situacao, fontes);
        m.Registrar("sobraComparavel", "Sobra, para comparar", "{0} − {1}",
            [Operando.Reais("preço final", de.PrecoFinal), Operando.Reais("impostos sobre a venda", sobreAVenda)], de.PrecoFinal - sobreAVenda, de.Situacao, fontes);
        return de with { Memoria = [.. de.Memoria, .. m.Linhas] };
    }
}
