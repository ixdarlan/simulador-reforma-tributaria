using Simulador.Motor;

namespace Simulador.Empresa;

/// <summary>Uma parcela do crédito: um doze avos do estoque e cada tributo sobre essa parte.</summary>
public sealed record ParcelaDoEstoque(decimal Base, decimal Pis, decimal Cofins)
{
    public decimal Parcela => Pis + Cofins;
}

/// <param name="Cbs">A CBS do mês depois da parcela: o débito que sobra, com o crédito das compras.</param>
public sealed record UsoDaParcela(decimal Abatido, decimal NaoAbatido, ImpostoDoMes Cbs);

/// <summary>Como o item foi comprado, pelo NCM: é o que decide o crédito (LC 214, art. 381).</summary>
public enum CompraDoItem
{
    /// <summary>Com o imposto normal, ou o código não basta para dizer outra coisa.</summary>
    Comum,
    /// <summary>Alíquota zero, com ou sem o corte da LC 224: não dá crédito.</summary>
    SemImposto,
    /// <summary>PIS e Cofins cobrados na indústria ou na importação: dá crédito também no Lucro Real.</summary>
    Monofasica,
    /// <summary>Fora das 12 parcelas: o crédito é o PIS e a Cofins da nota (Lei 15.588/2026, art. 39), que o programa não calcula.</summary>
    BebidaFria,
    /// <summary>O código cobre bebida fria e outras coisas: começa fora, e a pessoa marca se não for.</summary>
    TalvezBebidaFria,
}

/// <summary>O que a lei devolve do PIS e da Cofins que já estão no preço do estoque: 12 parcelas, só contra a CBS.</summary>
public static class EstoqueDeAbertura
{
    public const decimal Pis = 1.65m;
    public const decimal Cofins = 7.6m;
    public const int Parcelas = 12;
    public const string ForaDoPrazo = "O crédito precisa ser pedido entre janeiro e agosto de 2027";

    // O que o art. 381, II, traz e a tabela de PIS e Cofins da venda não tem: veículos e máquinas (Lei 10.485, art. 1º;
    // MP 2.158-35, art. 43) e cigarros (Lei 9.532, art. 53). A cigarrilha (Lei 12.402) divide o código com o charuto, que não está na lista.
    private static readonly string[] VeiculosECigarros =
    [
        "7309", "731029", "76129012", "842482", "8429", "84306990", "8432", "8433", "8434", "8435", "8436", "8437",
        "8701", "8702", "8703", "8704", "8705", "8706", "87162000", "8711", "240220",
    ];

    /// <summary>Só o NCM inteiro, de 8 dígitos, diz alguma coisa: código interno da loja não.</summary>
    public static CompraDoItem Compra(string? codigo, ITabelas t)
    {
        if (codigo?.Replace(".", "", StringComparison.Ordinal).Trim() is not { Length: 8 } ncm || !ncm.All(char.IsAsciiDigit))
        {
            return CompraDoItem.Comum;
        }
        if (VeiculosECigarros.Any(c => ncm.StartsWith(c, StringComparison.Ordinal)))
        {
            return CompraDoItem.Monofasica;
        }
        return t.RegraDoPisCofins(ncm) switch
        {
            { Tipo: "bebidasFrias", Confirmar: true } => CompraDoItem.TalvezBebidaFria,
            // A lei cobre só parte do código: quem decide é a pessoa.
            null or { Confirmar: true } => CompraDoItem.Comum,
            { Tipo: "bebidasFrias" } => CompraDoItem.BebidaFria,
            { Tipo: "remedios" or "perfumaria" or "autopecas" or "pneus" } => CompraDoItem.Monofasica,
            { Tratamento: TratamentoDoPisCofins.Zero or TratamentoDoPisCofins.ZeroComCorte } => CompraDoItem.SemImposto,
            _ => CompraDoItem.Comum,
        };
    }

    /// <summary>Alíquota zero e bebida fria: fora das 12 parcelas, sem escolha.</summary>
    public static bool NuncaEntra(CompraDoItem compra) => compra is CompraDoItem.SemImposto or CompraDoItem.BebidaFria;

    /// <summary>O estoque que dá crédito. No Lucro Real, só o monofásico: o resto já deu crédito na compra. No Simples, nada.</summary>
    public static decimal ComDireito(DadosDaEmpresa e, ITabelas t) => e.Regime switch
    {
        RegimeVendedor.LucroPresumido when e.Inventario.Count == 0 => e.Estoque,
        _ => ComDireito(e.Inventario, e.Regime, t, e.PapeisNosMonofasicos),
    };

    /// <summary>O mesmo sobre uma lista de itens, sem os que a pessoa ou a importação tiraram. O que o NCM exclui não entra nem marcado.</summary>
    public static decimal ComDireito(IReadOnlyList<ItemDoInventario> itens, RegimeVendedor regime, ITabelas t, IReadOnlyList<PapelNoMonofasico>? papeis = null) =>
        regime == RegimeVendedor.SimplesNacional ? 0
        : itens.Where(i => !i.ForaDoCredito && Compra(i.Codigo, t) is var compra && !NuncaEntra(compra)
            && (regime != RegimeVendedor.LucroReal || compra == CompraDoItem.Monofasica && !EDaPropriaIndustria(i, t, papeis))).Sum(i => i.Valor);

    // Quem fabrica ou importa não comprou o produto com o imposto cobrado na indústria: o dele é cobrado na venda.
    private static bool EDaPropriaIndustria(ItemDoInventario i, ITabelas t, IReadOnlyList<PapelNoMonofasico>? papeis) =>
        t.RegraDoPisCofins(i.Codigo?.Replace(".", "", StringComparison.Ordinal).Trim())?.Tipo is { } tipo
        && papeis?.Any(p => p.Tipo == tipo && p.Papel is PapelDoVendedor.Fabrica or PapelDoVendedor.Importa) == true;

    public static decimal ComDireito(IReadOnlyList<ItemDoInventario> itens) => itens.Where(i => !i.ForaDoCredito).Sum(i => i.Valor);

    /// <summary>As 12 parcelas somadas.</summary>
    public static decimal Total(decimal estoque) => Mensal(estoque).Parcela * Parcelas;

    /// <summary>A conta da Nota Técnica 13 da EFD-Contribuições. Arredondar os centavos em cada passo é convenção: a nota não diz como.</summary>
    public static ParcelaDoEstoque Mensal(decimal estoque)
    {
        var parte = Centavos(estoque / Parcelas);
        return new(parte, Centavos(parte * Pis / 100), Centavos(parte * Cofins / 100));
    }

    public static decimal Parcela(decimal credito) => Centavos(credito / Parcelas);

    /// <summary>Um mês que o arquivo pode guardar: de qualquer um dos dois prazos.</summary>
    public static bool NoPrazo(DateOnly pedido) => pedido is { Year: 2027, Month: <= 8, Day: 1 };

    // Com a CBS em março, o estoque é o de 28/02 e o pedido vai até 31/08 (Perguntas e Respostas da Receita de 30/12/2026).
    // O art. 381 da LC 214 ainda fala em 1º/01 e fim de junho, que valem se a cobrança começar em janeiro.
    private static bool EmJaneiro(Hipoteses h) => h.InicioDaCobranca <= Hipoteses.Janeiro;

    public static string DataDoEstoque(Hipoteses h) => EmJaneiro(h) ? "31/12/2026" : "28/02/2027";

    public static string Prazo(Hipoteses h) => EmJaneiro(h) ? "de janeiro a junho de 2027" : "de março a agosto de 2027";

    public static string FimDoPrazo(Hipoteses h) => EmJaneiro(h) ? "até o fim de junho de 2027" : "até o fim de agosto de 2027";

    /// <summary>Sem a escolha da pessoa, o pedido é no primeiro mês de cobrança da CBS.</summary>
    public static DateOnly PedidoPadrao(Hipoteses h) => h.InicioDaCobranca <= Hipoteses.Janeiro ? Hipoteses.Janeiro : Hipoteses.Marco;

    /// <summary>O mês que a conta usa: o escolhido, trazido para dentro do prazo.</summary>
    public static DateOnly Pedido(DadosDaEmpresa e, Hipoteses h)
    {
        var (primeiro, ultimo) = EmJaneiro(h) ? (Hipoteses.Janeiro, new DateOnly(2027, 6, 1)) : (Hipoteses.Marco, new DateOnly(2027, 8, 1));
        var pedido = e.ApropriacaoDoEstoque ?? PedidoPadrao(h);
        return pedido < primeiro ? primeiro : pedido > ultimo ? ultimo : pedido;
    }

    /// <summary>Os meses das parcelas: do seguinte ao do pedido em diante, sem pular nenhum.</summary>
    public static IReadOnlyList<DateOnly> Meses(DateOnly pedido) => NoPrazo(pedido)
        ? [.. Enumerable.Range(1, Parcelas).Select(pedido.AddMonths)]
        : throw new ArgumentException(ForaDoPrazo, nameof(pedido));

    public static IReadOnlyList<(int Ano, int Parcelas)> PorAno(DateOnly pedido) => [.. Meses(pedido).GroupBy(m => m.Year).Select(a => (a.Key, a.Count()))];

    public static bool CaiNo(DateOnly pedido, Periodo p) => Meses(pedido).Any(m => m >= p.Inicio && m <= p.Fim);

    /// <summary>A parcela vem antes dos créditos das compras (LC 214, art. 382): o limite é o débito das vendas, e não o que se recolhe.</summary>
    public static UsoDaParcela Usar(decimal parcela, ImpostoDoMes cbs)
    {
        var abatido = Math.Max(0, Math.Min(parcela, cbs.Debito));
        return new(abatido, parcela - abatido, cbs with { Debito = cbs.Debito - abatido });
    }

    private static decimal Centavos(decimal valor) => decimal.Round(valor, 2, MidpointRounding.AwayFromZero);
}
