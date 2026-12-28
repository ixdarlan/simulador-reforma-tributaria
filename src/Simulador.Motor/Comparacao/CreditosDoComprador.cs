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
        var porTributo = new Dictionary<Tributo, decimal>();
        var creditos = Creditos(a, sistemaDeHoje, op, t, m, porTributo);
        var custo = m.Registrar("custo", "Custo de quem compra", creditos == 0 ? "{0}" : "{0} − {1}",
            [Reais("preço final", a.PrecoFinal), Reais("créditos", creditos)], a.PrecoFinal - creditos, a.Situacao, [t.Norma("metodo")]);
        return new(a.Periodo, a.PrecoFinal, creditos, custo, m.Linhas) { PorTributo = porTributo };
    }

    private static decimal Creditos(Apuracao a, bool sistemaDeHoje, Operacao op, ITabelas t, Memoria m, Dictionary<Tributo, decimal> porTributo)
    {
        const string id = "creditos", titulo = "Créditos de quem compra", nenhum = "esta venda não dá crédito";
        var doSimples = op.Vendedor == RegimeVendedor.SimplesNacional;
        // Quem só usa telefone e internet não aproveita o ICMS deles (LC 87, art. 33, IV).
        var telecomunicacao = op.Tipo == TipoOperacao.Servico && t.RegraDoServico(op.Produto) is { Telecomunicacao: true };
        var daNota = a.Valor(Tributo.Icms);
        var icms = op.PagaIcms && (op.Creditos?.Icms ?? (op.CompradorRevende && !telecomunicacao)) ? daNota : 0;
        IReadOnlyList<Fonte> leiDoIcms = daNota == 0 ? [] : [t.Norma(doSimples ? "lc123" : "lc87.20")];

        decimal Somar(IEnumerable<Tributo> tributos, string semNenhum, IReadOnlyList<Fonte> fontes)
        {
            Tributo[] somados = [.. tributos.Where(x => a.Valor(x) != 0)];
            foreach (var x in somados)
            {
                porTributo[x] = a.Valor(x);
            }
            return m.Somar(id, titulo, somados.Select(x => Reais(x.ToString(), a.Valor(x))), semNenhum,
                somados.Select(x => a.Situacoes[x]).DefaultIfEmpty(Situacao.Oficial).Max(), fontes);
        }

        IEnumerable<Tributo> velho = icms == 0 ? [] : [Tributo.Icms];
        if (!sistemaDeHoje)
        {
            // Quem paga CBS e IBS dentro do DAS dá o crédito do que pagou. Por fora, vale a regra do produto.
            var dentroDoDas = doSimples && !a.Tributos.ContainsKey(Tributo.IbsEstado);
            IEnumerable<Tributo> novos = op.Creditos?.CbsEIbs ?? (dentroDoDas || t.Classificacao(op.Classificacao).DaCreditoAoComprador)
                ? [Tributo.Cbs, Tributo.IbsEstado, Tributo.IbsMunicipio, Tributo.IbsDoDas]
                : [];
            return Somar(velho.Concat(novos), nenhum, [.. leiDoIcms, t.Norma("lc214.47")]);
        }

        IReadOnlyList<Fonte> lei = [.. leiDoIcms, .. op.Comprador == TipoComprador.LucroReal ? [t.Norma("l10637"), t.Norma("l10833")] : new[] { t.Norma("l9718") }];
        var vendido = PisCofinsDeHoje.Da(op, t);
        // No monofásico cobrado, quem usa na produção credita como em qualquer insumo.
        var monofasico = vendido.Modo == PisCofinsHoje.Informado ? vendido.Regra?.Tipo : null;
        // Para o Simples o produto não muda a alíquota da venda, mas quem revende monofásico não credita (art. 3º, I, "b").
        // Quem usa na produção também não, se o PIS e a Cofins saem do DAS do fornecedor e ninguém os paga à parte: a compra não os paga (art. 3º, § 2º, II).
        var semPisCofinsDoSimples = doSimples && SimplesNacional.Monofasico(op, t) is not null
            && (op.AtividadeDoComprador != AtividadeDoComprador.Fabricante || (SimplesNacional.SemPisCofinsNoDas(op, t) && !SimplesNacional.PagaPisCofinsAParte(op, t)));
        var daPisCofins = op.Creditos?.PisCofins ?? (op.CompradorRevende && !semPisCofinsDoSimples
            && (vendido.Modo is PisCofinsHoje.Normal or PisCofinsHoje.Cumulativo || (monofasico is not null && op.AtividadeDoComprador == AtividadeDoComprador.Fabricante)));
        // Bebida fria tem crédito próprio, no Lucro Real e no Presumido, e o varejista não tem (Lei 13.097, arts. 29 a 31).
        var doRegimeGeral = op.Comprador is TipoComprador.LucroReal or TipoComprador.LucroPresumido;
        // Do regime normal, atacadista e fabricante creditam o que veio destacado na nota, mesmo com o "Sim" da pessoa;
        // no Presumido, como crédito presumido. O varejista não credita.
        if (doRegimeGeral && monofasico == PisCofinsDeHoje.Bebidas && op.Creditos?.PisCofins != false && op.AtividadeDoComprador is { } atividade)
        {
            if (atividade == AtividadeDoComprador.Varejo)
            {
                return Somar(velho, nenhum, [.. lei, t.Norma("l13097")]);
            }
            // O atacadista do Lucro Real já creditava sem dizer se revende.
            if (op.CompradorRevende || op.Creditos?.PisCofins == true || (atividade == AtividadeDoComprador.Atacado && op.Comprador == TipoComprador.LucroReal))
            {
                return Somar(velho.Concat([Tributo.Pis, Tributo.Cofins]), nenhum, [.. lei, t.Norma("l13097")]);
            }
        }
        // Do Simples, o atacadista e o fabricante creditam percentuais próprios sobre o valor da nota (arts. 30, § 2º, e 31, § 2º).
        if (op.Creditos?.PisCofins is null && doSimples && doRegimeGeral && op.CompradorRevende
            && op.AtividadeDoComprador is AtividadeDoComprador.Atacado or AtividadeDoComprador.Fabricante
            && SimplesNacional.Monofasico(op, t) == PisCofinsDeHoje.Bebidas)
        {
            var (doPis, daCofins) = t.PisCofinsDaBebidaDoSimples();
            if (icms != 0)
            {
                porTributo[Tributo.Icms] = icms;
            }
            porTributo[Tributo.Pis] = Arredondamento.Dinheiro(a.PrecoFinal * Arredondamento.Fracao(doPis.Valor), MidpointRounding.ToEven);
            porTributo[Tributo.Cofins] = Arredondamento.Dinheiro(a.PrecoFinal * Arredondamento.Fracao(daCofins.Valor), MidpointRounding.ToEven);
            var situacao = doPis.Situacao > daCofins.Situacao ? doPis.Situacao : daCofins.Situacao;
            return m.Registrar(id, titulo, (icms == 0 ? "" : "{0} + ") + "{1} × {2} + {1} × {3}",
                [Reais("ICMS", icms), Reais("preço final", a.PrecoFinal), Porcento("PIS", doPis.Valor), Porcento("Cofins", daCofins.Valor)],
                icms + porTributo[Tributo.Pis] + porTributo[Tributo.Cofins],
                icms == 0 || situacao > a.Situacoes[Tributo.Icms] ? situacao : a.Situacoes[Tributo.Icms],
                [.. lei, .. doPis.Fontes, .. daCofins.Fontes]);
        }
        if (op.Comprador != TipoComprador.LucroReal || !daPisCofins)
        {
            return Somar(velho, op.CompradorRevende ? nenhum : "pelas regras de hoje, compra para uso próprio não dá crédito", lei);
        }
        // O ICMS da nota sai da base do crédito, dê ele crédito ou não. Só não sai na compra de quem está no Simples.
        var sai = doSimples ? 0 : daNota;
        var pis = t.Pis(RegimeVendedor.LucroReal, PisCofinsHoje.Normal).Valor;
        var aliquota = pis + t.Cofins(RegimeVendedor.LucroReal, PisCofinsHoje.Normal).Valor;
        var pisCofins = Arredondamento.Dinheiro((a.PrecoFinal - sai) * Arredondamento.Fracao(aliquota), MidpointRounding.ToEven);
        if (icms != 0)
        {
            porTributo[Tributo.Icms] = icms;
        }
        porTributo[Tributo.Pis] = Arredondamento.Dinheiro((a.PrecoFinal - sai) * Arredondamento.Fracao(pis), MidpointRounding.ToEven);
        porTributo[Tributo.Cofins] = pisCofins - porTributo[Tributo.Pis];
        return m.Registrar(id, titulo, (icms == 0 ? "" : "{0} + ") + (sai == 0 ? "{1}" : "({1} − {2})") + " × {3}",
            [Reais("ICMS", icms), Reais("preço final", a.PrecoFinal), Reais("ICMS da nota", sai), Porcento("PIS e Cofins", aliquota)],
            icms + pisCofins,
            icms + sai == 0 ? Situacao.Oficial : a.Situacoes[Tributo.Icms], lei);
    }
}
