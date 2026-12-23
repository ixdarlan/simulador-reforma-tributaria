namespace Simulador.Motor;

/// <summary>Quanto do preço o comprador recupera como crédito.</summary>
public static class CreditosDoComprador
{
    /// <summary>Nos períodos de teste, como hoje, o crédito é o do sistema antigo.</summary>
    public static CustoDoComprador Calcular(Apuracao a, bool sistemaDeHoje, Operacao op, ITabelas t)
    {
        var creditos = Creditos(a, sistemaDeHoje, op, t);
        return new CustoDoComprador(a.Periodo, a.PrecoFinal, creditos, a.PrecoFinal - creditos);
    }

    private static decimal Creditos(Apuracao a, bool sistemaDeHoje, Operacao op, ITabelas t)
    {
        if (op.Comprador is not (TipoComprador.LucroReal or TipoComprador.LucroPresumido))
        {
            return 0;
        }
        var doSimples = op.Vendedor == RegimeVendedor.SimplesNacional;
        var icms = op is { CompradorRevende: true, Tipo: TipoOperacao.Mercadoria } ? a.Valor(Tributo.Icms) : 0;
        if (!sistemaDeHoje)
        {
            return icms + (doSimples || t.Classificacao(op.Classificacao).DaCreditoAoComprador ? a.Valor(Tributo.Cbs) + a.Ibs : 0);
        }
        if (op is not { Comprador: TipoComprador.LucroReal, CompradorRevende: true } || op.Hoje.PisCofins != PisCofinsHoje.Normal)
        {
            return icms;
        }
        // O ICMS sai da base do crédito, menos na compra de quem está no Simples.
        var aliquota = t.Pis(RegimeVendedor.LucroReal, PisCofinsHoje.Normal).Valor + t.Cofins(RegimeVendedor.LucroReal, PisCofinsHoje.Normal).Valor;
        return icms + Arredondamento.Dinheiro((a.PrecoFinal - (doSimples ? 0 : icms)) * Arredondamento.Fracao(aliquota), MidpointRounding.ToEven);
    }
}
