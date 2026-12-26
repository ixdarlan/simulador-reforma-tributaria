using Simulador.Motor;

namespace Simulador.Empresa;

/// <summary>Uma parcela do crédito: um doze avos do estoque e cada tributo sobre essa parte.</summary>
public sealed record ParcelaDoEstoque(decimal Base, decimal Pis, decimal Cofins)
{
    public decimal Parcela => Pis + Cofins;
}

/// <param name="Cbs">A CBS do mês depois da parcela: o débito que sobra, com o crédito das compras.</param>
public sealed record UsoDaParcela(decimal Abatido, decimal NaoAbatido, ImpostoDoMes Cbs);

/// <summary>O que a lei devolve do PIS e da Cofins que já estão no preço do estoque: 12 parcelas, só contra a CBS.</summary>
public static class EstoqueDeAbertura
{
    public const decimal Pis = 1.65m;
    public const decimal Cofins = 7.6m;
    public const int Parcelas = 12;
    public const string ForaDoPrazo = "O crédito precisa ser pedido entre janeiro e junho de 2027";

    /// <summary>Quem está no Lucro Real já tomou esse crédito na compra, e quem está no Simples não tem.</summary>
    public static decimal? Calcular(decimal estoque, RegimeVendedor regime) =>
        regime == RegimeVendedor.LucroPresumido ? Mensal(estoque).Parcela * Parcelas : null;

    /// <summary>O mesmo, item por item: o que já não paga PIS e Cofins fica de fora.</summary>
    public static decimal? Calcular(IReadOnlyList<ItemDoInventario> itens, RegimeVendedor regime) => Calcular(ComDireito(itens), regime);

    public static decimal ComDireito(IReadOnlyList<ItemDoInventario> itens) => itens.Where(i => !i.ForaDoCredito).Sum(i => i.Valor);

    /// <summary>A conta da Nota Técnica 13 da EFD-Contribuições. Arredondar os centavos em cada passo é convenção: a nota não diz como.</summary>
    public static ParcelaDoEstoque Mensal(decimal estoque)
    {
        var parte = Centavos(estoque / Parcelas);
        return new(parte, Centavos(parte * Pis / 100), Centavos(parte * Cofins / 100));
    }

    public static decimal Parcela(decimal credito) => Centavos(credito / Parcelas);

    public static bool NoPrazo(DateOnly pedido) => pedido is { Year: 2027, Month: <= 6, Day: 1 };

    /// <summary>Sem a escolha da pessoa, o pedido é no primeiro mês de cobrança da CBS.</summary>
    public static DateOnly PedidoPadrao(Hipoteses h) => h.InicioDaCobranca <= Hipoteses.Janeiro ? Hipoteses.Janeiro : Hipoteses.Marco;

    public static DateOnly Pedido(DadosDaEmpresa e, Hipoteses h) => e.ApropriacaoDoEstoque ?? PedidoPadrao(h);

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
