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
        // Quem só usa telefone e internet não aproveita o ICMS deles (LC 87, art. 33, IV).
        var telecomunicacao = op.Tipo == TipoOperacao.Servico && t.RegraDoServico(op.Produto) is { Telecomunicacao: true };
        var icms = op is { CompradorRevende: true, PagaIcms: true } && !telecomunicacao ? a.Valor(Tributo.Icms) : 0;
        if (!sistemaDeHoje)
        {
            return icms + (doSimples || t.Classificacao(op.Classificacao).DaCreditoAoComprador ? a.Valor(Tributo.Cbs) + a.Ibs : 0);
        }
        if (op is not { Comprador: TipoComprador.LucroReal, CompradorRevende: true } || op.Hoje.PisCofins is not (PisCofinsHoje.Normal or PisCofinsHoje.Cumulativo))
        {
            return icms;
        }
        // O ICMS da nota sai da base do crédito, dê ele crédito ou não. Só não sai na compra de quem está no Simples.
        var aliquota = t.Pis(RegimeVendedor.LucroReal, PisCofinsHoje.Normal).Valor + t.Cofins(RegimeVendedor.LucroReal, PisCofinsHoje.Normal).Valor;
        return icms + Arredondamento.Dinheiro((a.PrecoFinal - (doSimples ? 0 : a.Valor(Tributo.Icms))) * Arredondamento.Fracao(aliquota), MidpointRounding.ToEven);
    }
}
