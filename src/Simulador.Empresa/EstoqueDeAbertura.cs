using Simulador.Motor;

namespace Simulador.Empresa;

/// <summary>O que a lei devolve do PIS e da Cofins que já estão no preço do estoque: 12 parcelas, só contra a CBS.</summary>
public static class EstoqueDeAbertura
{
    public const decimal Porcentagem = 9.25m;
    public const int Parcelas = 12;

    /// <summary>Quem está no Lucro Real já tomou esse crédito na compra, e quem está no Simples não tem.</summary>
    public static decimal? Calcular(decimal estoque, RegimeVendedor regime) =>
        regime == RegimeVendedor.LucroPresumido ? decimal.Round(estoque * Porcentagem / 100, 2, MidpointRounding.AwayFromZero) : null;

    /// <summary>O mesmo, item por item: o que já não paga PIS e Cofins fica de fora.</summary>
    public static decimal? Calcular(IReadOnlyList<ItemDoInventario> itens, RegimeVendedor regime) => Calcular(ComDireito(itens), regime);

    public static decimal ComDireito(IReadOnlyList<ItemDoInventario> itens) => itens.Where(i => !i.ForaDoCredito).Sum(i => i.Valor);

    public static decimal Parcela(decimal credito) => decimal.Round(credito / Parcelas, 2, MidpointRounding.AwayFromZero);
}
