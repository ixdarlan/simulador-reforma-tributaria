namespace Simulador.Motor;

/// <summary>
/// O PIS e a Cofins de hoje desta venda: a escolha da pessoa, a regra do produto ou o que a EFD declarou.
/// Um lugar só decide, para a conta, o crédito de quem compra e os avisos dizerem o mesmo.
/// </summary>
internal sealed record PisCofinsDeHoje(PisCofinsHoje Modo, Parametro<decimal> Pis, Parametro<decimal> Cofins)
{
    public const string Manual = "manual", Declarado = "declarado", DaOperacao = "operacao", Bebidas = "bebidasFrias";

    /// <summary>A regra do produto que valeu. Nulo: valeu o que está na venda.</summary>
    public RegraDoPisCofins? Regra { get; private init; }

    /// <summary>Por que não dá para fazer a conta. Os valores daqui são os da venda, e não são resposta.</summary>
    public string? Pendencia { get; private init; }

    /// <summary>De onde veio a venda: antes do ponto, quem decide; depois, só o motivo.</summary>
    public static string? Marca(Operacao op) =>
        op.Hoje.RegraDoPisCofins?.Split('.')[0] ?? (op.Hoje.PisCofins == PisCofinsHoje.Normal ? null : Manual);

    /// <param name="h">Só o corte na revenda de monofásicos pesa aqui. Sem as hipóteses, vale o padrão.</param>
    public static PisCofinsDeHoje Da(Operacao op, ITabelas t, Hipoteses? h = null)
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
                ? Aplicar(op, confirmada, t, h)
                : daVenda with { Pendencia = "Falta dizer o PIS e a Cofins deste produto: esta versão não conhece a resposta gravada no arquivo. Escolha a alíquota em PIS e Cofins." };
        }
        return t.RegraDoPisCofins(op.Produto) switch
        {
            null => daVenda,
            { Confirmar: false, Tratamento: not TratamentoDoPisCofins.Escolher } regra => Aplicar(op, regra, t, h),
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

    private static PisCofinsDeHoje Aplicar(Operacao op, RegraDoPisCofins regra, ITabelas t, Hipoteses? h) => regra.Tratamento == TratamentoDoPisCofins.Monofasico
        ? Monofasico(op, regra, t, h)
        : Zerado(op, regra, t, semCorte: regra.Tratamento == TratamentoDoPisCofins.Zero,
            situacao: regra.Tratamento == TratamentoDoPisCofins.Zero ? Situacao.Oficial : null);

    /// <param name="situacao">Nulo: a da alíquota na tabela.</param>
    private static PisCofinsDeHoje Zerado(Operacao op, RegraDoPisCofins regra, ITabelas t, bool semCorte, Situacao? situacao)
    {
        var modo = semCorte ? PisCofinsHoje.Zero : PisCofinsHoje.ZeroComCorte;
        Parametro<decimal> DaLei(Parametro<decimal> p) => p with
        {
            Situacao = situacao ?? p.Situacao,
            Regra = $"{regra.Nome} ({regra.Lei})",
            Fontes = regra.Fontes,
        };
        return new(modo, DaLei(t.Pis(op.Vendedor, modo)), DaLei(t.Cofins(op.Vendedor, modo))) { Regra = regra };
    }

    // A indústria e o importador pagam a alíquota própria. A revenda não paga, menos a de bebidas no atacado.
    internal static PisCofinsDeHoje Monofasico(Operacao op, RegraDoPisCofins regra, ITabelas t, Hipoteses? h)
    {
        var daVenda = DaVenda(op, t);
        var industria = op.Papel != PapelDoVendedor.Revende;
        if (!industria && op.Revenda is null)
        {
            return daVenda with { Pendencia = $"Falta dizer o PIS e a Cofins deste produto: {regra.Nome} têm alíquota própria ({regra.Lei}). Você fabrica ou importa, vende no atacado ou vende no varejo?" };
        }
        if (!industria && (op.Revenda == TipoDeRevenda.Varejo || regra.Tipo != Bebidas))
        {
            // Não aplicar o corte é uma leitura da lei, e aplicar é outra.
            return Zerado(op, regra, t, semCorte: h?.CorteNaRevendaDeMonofasicos != true, situacao: Situacao.Interpretacao);
        }
        // O CST 05 da indústria serve para a venda à Zona Franca, que é zero, e a EFD não separa.
        if (industria && op.Hoje.RegraDoPisCofins == "declarado.05" && regra.Tipo is "perfumaria" or "autopecas" or "pneus")
        {
            return daVenda with { Pendencia = "Falta dizer o PIS e a Cofins deste produto: esta venda vai para a Zona Franca de Manaus ou para uma área de livre comércio? Escolha em PIS e Cofins." };
        }
        // Quem compra para uso próprio é consumidor: só na revenda ou na produção importa o que o comprador faz.
        var naCadeia = op.CompradorEhEmpresa && op.CompradorRevende;
        var dependeDoComprador = regra.Tipo is Bebidas or "autopecas";
        if (dependeDoComprador && naCadeia && op.AtividadeDoComprador is null)
        {
            return DentroDoDeclarado(op, regra, t)
                ?? daVenda with { Pendencia = $"Falta dizer o que o comprador faz: a alíquota de PIS e Cofins de {regra.Nome} muda se ele fabrica, vende no atacado ou no varejo." };
        }
        var menor = regra.Tipo switch
        {
            Bebidas => !naCadeia || op.AtividadeDoComprador == AtividadeDoComprador.Varejo,
            "autopecas" => naCadeia && op.AtividadeDoComprador == AtividadeDoComprador.Fabricante,
            _ => false,
        };
        var (pis, cofins) = t.PisCofinsMonofasico(regra.Tipo!, menor);
        return new(PisCofinsHoje.Informado, pis with { Fontes = regra.Fontes }, cofins with { Fontes = regra.Fontes }) { Regra = regra };
    }

    // A EFD já traz a mistura de compradores: entre as duas alíquotas, vale a declarada.
    private static PisCofinsDeHoje? DentroDoDeclarado(Operacao op, RegraDoPisCofins regra, ITabelas t)
    {
        if (op.Hoje.RegraDoPisCofins != Declarado || op.Hoje.PisCofins != PisCofinsHoje.Informado)
        {
            return null;
        }
        var (um, outro) = (t.PisCofinsMonofasico(regra.Tipo!, menor: true).Pis.Valor, t.PisCofinsMonofasico(regra.Tipo!, menor: false).Pis.Valor);
        if (op.Hoje.PisInformado < Math.Min(um, outro) || op.Hoje.PisInformado > Math.Max(um, outro))
        {
            return null;
        }
        var declarado = DaVenda(op, t);
        return declarado with
        {
            Pis = declarado.Pis with { Situacao = Situacao.Interpretacao, Regra = "Declarado na EFD", Fontes = regra.Fontes },
            Cofins = declarado.Cofins with { Situacao = Situacao.Interpretacao, Regra = "Declarado na EFD", Fontes = regra.Fontes },
        };
    }

    private static string Pergunta(RegraDoPisCofins regra) => regra.Tratamento == TratamentoDoPisCofins.Escolher
        ? $"Falta dizer o PIS e a Cofins deste produto. A {regra.Lei}, zera {regra.Nome}, e o código sozinho não responde. Escolha a alíquota em PIS e Cofins."
        : $"Falta dizer o PIS e a Cofins deste produto. O código sozinho não diz se é este o caso da {regra.Lei}: {regra.Nome}. Se é, escolha \"É o da lei\"; se não, escolha a alíquota em PIS e Cofins.";
}
