using static Simulador.Motor.Operando;

namespace Simulador.Motor;

/// <summary>Quanto do preço o comprador recupera como crédito.</summary>
public static class CreditosDoComprador
{
    /// <summary>Nos períodos de teste, como hoje, o crédito é o do sistema antigo.</summary>
    public static CustoDoComprador Calcular(Apuracao a, bool sistemaDeHoje, Operacao op, ITabelas t)
    {
        if (op.Comprador is not (TipoComprador.LucroReal or TipoComprador.LucroPresumido))
        {
            return new(a.Periodo, a.PrecoFinal, 0, a.PrecoFinal, []);
        }
        var m = new Memoria();
        var creditos = Creditos(a, sistemaDeHoje, op, t, m);
        var custo = m.Registrar("custo", "Custo de quem compra", creditos == 0 ? "{0}" : "{0} − {1}",
            [Reais("preço final", a.PrecoFinal), Reais("créditos", creditos)], a.PrecoFinal - creditos, a.Situacao, [t.Norma("metodo")]);
        return new(a.Periodo, a.PrecoFinal, creditos, custo, m.Linhas);
    }

    private static decimal Creditos(Apuracao a, bool sistemaDeHoje, Operacao op, ITabelas t, Memoria m)
    {
        const string id = "creditos", titulo = "Créditos de quem compra", nenhum = "esta venda não dá crédito";
        var doSimples = op.Vendedor == RegimeVendedor.SimplesNacional;
        // Quem só usa telefone e internet não aproveita o ICMS deles (LC 87, art. 33, IV).
        var telecomunicacao = op.Tipo == TipoOperacao.Servico && t.RegraDoServico(op.Produto) is { Telecomunicacao: true };
        var daNota = a.Valor(Tributo.Icms);
        var icms = op is { CompradorRevende: true, PagaIcms: true } && !telecomunicacao ? daNota : 0;
        IReadOnlyList<Fonte> leiDoIcms = daNota == 0 ? [] : [t.Norma(doSimples ? "lc123" : "lc87.20")];

        decimal Somar(IEnumerable<Tributo> tributos, string semNenhum, IReadOnlyList<Fonte> fontes)
        {
            Tributo[] somados = [.. tributos.Where(x => a.Valor(x) != 0)];
            return m.Somar(id, titulo, somados.Select(x => Reais(x.ToString(), a.Valor(x))), semNenhum,
                somados.Select(x => a.Situacoes[x]).DefaultIfEmpty(Situacao.Oficial).Max(), fontes);
        }

        IEnumerable<Tributo> velho = icms == 0 ? [] : [Tributo.Icms];
        if (!sistemaDeHoje)
        {
            // Quem paga CBS e IBS dentro do DAS dá o crédito do que pagou. Por fora, vale a regra do produto.
            var dentroDoDas = doSimples && !a.Tributos.ContainsKey(Tributo.IbsEstado);
            IEnumerable<Tributo> novos = dentroDoDas || t.Classificacao(op.Classificacao).DaCreditoAoComprador
                ? [Tributo.Cbs, Tributo.IbsEstado, Tributo.IbsMunicipio, Tributo.IbsDoDas]
                : [];
            return Somar(velho.Concat(novos), nenhum, [.. leiDoIcms, t.Norma("lc214.47")]);
        }

        IReadOnlyList<Fonte> lei = [.. leiDoIcms, .. op.Comprador == TipoComprador.LucroReal ? [t.Norma("l10637"), t.Norma("l10833")] : new[] { t.Norma("l9718") }];
        if (op is not { Comprador: TipoComprador.LucroReal, CompradorRevende: true } || op.Hoje.PisCofins is not (PisCofinsHoje.Normal or PisCofinsHoje.Cumulativo))
        {
            return Somar(velho, op.CompradorRevende ? nenhum : "pelas regras de hoje, compra para uso próprio não dá crédito", lei);
        }
        // O ICMS da nota sai da base do crédito, dê ele crédito ou não. Só não sai na compra de quem está no Simples.
        var sai = doSimples ? 0 : daNota;
        var aliquota = t.Pis(RegimeVendedor.LucroReal, PisCofinsHoje.Normal).Valor + t.Cofins(RegimeVendedor.LucroReal, PisCofinsHoje.Normal).Valor;
        return m.Registrar(id, titulo, (icms == 0 ? "" : "{0} + ") + (sai == 0 ? "{1}" : "({1} − {2})") + " × {3}",
            [Reais("ICMS", icms), Reais("preço final", a.PrecoFinal), Reais("ICMS da nota", sai), Porcento("PIS e Cofins", aliquota)],
            icms + Arredondamento.Dinheiro((a.PrecoFinal - sai) * Arredondamento.Fracao(aliquota), MidpointRounding.ToEven),
            icms + sai == 0 ? Situacao.Oficial : a.Situacoes[Tributo.Icms], lei);
    }
}
