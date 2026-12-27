namespace Simulador.Motor;

/// <summary>
/// O PIS e a Cofins de hoje desta venda: a escolha da pessoa, a regra do produto ou o que a EFD declarou.
/// Um lugar só decide, para a conta, o crédito de quem compra e os avisos dizerem o mesmo.
/// </summary>
internal sealed record PisCofinsDeHoje(PisCofinsHoje Modo, Parametro<decimal> Pis, Parametro<decimal> Cofins)
{
    public const string Manual = "manual", Declarado = "declarado", DaOperacao = "operacao";

    /// <summary>A regra do produto que valeu. Nulo: valeu o que está na venda.</summary>
    public RegraDoPisCofins? Regra { get; private init; }

    /// <summary>Por que não dá para fazer a conta. Os valores daqui são os da venda, e não são resposta.</summary>
    public string? Pendencia { get; private init; }

    /// <summary>De onde veio a venda: antes do ponto, quem decide; depois, só o motivo.</summary>
    public static string? Marca(Operacao op) =>
        op.Hoje.RegraDoPisCofins?.Split('.')[0] ?? (op.Hoje.PisCofins == PisCofinsHoje.Normal ? null : Manual);

    public static PisCofinsDeHoje Da(Operacao op, ITabelas t)
    {
        var daVenda = DaVenda(op, t);
        // No Simples o produto não muda o DAS, e em serviço não há regra por NBS.
        if (op.Vendedor == RegimeVendedor.SimplesNacional || op.Tipo != TipoOperacao.Mercadoria)
        {
            return daVenda;
        }
        var marca = Marca(op);
        if (marca is Manual or DaOperacao)
        {
            return daVenda;
        }
        if (marca is not (null or Declarado))
        {
            return t.RegraDoPisCofinsPorId(marca) is { Tratamento: not TratamentoDoPisCofins.Escolher } confirmada
                ? PelaRegra(op, confirmada, t)
                : daVenda with { Pendencia = "Falta dizer o PIS e a Cofins deste produto: esta versão não conhece a resposta gravada no arquivo. Escolha a alíquota em PIS e Cofins." };
        }
        return t.RegraDoPisCofins(op.Produto) switch
        {
            null => daVenda,
            { Confirmar: false, Tratamento: not TratamentoDoPisCofins.Escolher } regra => PelaRegra(op, regra, t),
            { } regra => daVenda with { Pendencia = Pergunta(regra) },
        };
    }

    /// <summary>As alíquotas como estão na venda, sem olhar o produto.</summary>
    public static PisCofinsDeHoje DaVenda(Operacao op, ITabelas t)
    {
        var modo = op.Hoje.PisCofins;
        if (modo != PisCofinsHoje.Informado)
        {
            return new(modo, t.Pis(op.Vendedor, modo), t.Cofins(op.Vendedor, modo));
        }
        const string regra = "Informado por você";
        IReadOnlyList<Fonte> fontes = [t.Norma("usuario")];
        return new(modo,
            new("pis.informado", op.Hoje.PisInformado, Situacao.Informado, regra, fontes),
            new("cofins.informado", op.Hoje.CofinsInformado, Situacao.Informado, regra, fontes));
    }

    private static PisCofinsDeHoje PelaRegra(Operacao op, RegraDoPisCofins regra, ITabelas t)
    {
        var semCorte = regra.Tratamento == TratamentoDoPisCofins.Zero;
        var modo = semCorte ? PisCofinsHoje.Zero : PisCofinsHoje.ZeroComCorte;
        Parametro<decimal> DaLei(Parametro<decimal> p) => p with
        {
            Situacao = semCorte ? Situacao.Oficial : p.Situacao,
            Regra = $"{regra.Nome} ({regra.Lei})",
            Fontes = regra.Fontes,
        };
        return new(modo, DaLei(t.Pis(op.Vendedor, modo)), DaLei(t.Cofins(op.Vendedor, modo))) { Regra = regra };
    }

    private static string Pergunta(RegraDoPisCofins regra) => regra.Tratamento == TratamentoDoPisCofins.Escolher
        ? $"Falta dizer o PIS e a Cofins deste produto. A {regra.Lei}, zera {regra.Nome}, e o código sozinho não responde. Escolha a alíquota em PIS e Cofins."
        : $"Falta dizer o PIS e a Cofins deste produto. O código sozinho não diz se é este o caso da {regra.Lei}: {regra.Nome}. Se é, escolha \"É o da lei\"; se não, escolha a alíquota em PIS e Cofins.";
}
