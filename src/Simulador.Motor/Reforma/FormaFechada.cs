using static Simulador.Motor.Arredondamento;

namespace Simulador.Motor;

/// <summary>
/// A mesma conta por outro caminho: o preço final por real líquido, de uma vez e sem arredondar.
/// Serve de prova do passo a passo e de ponto de partida para segurar o preço.
/// </summary>
public static class FormaFechada
{
    public static decimal FatorHoje(Operacao op, Hipoteses h, ITabelas t)
    {
        var (pis, cofins) = CalculoHoje.AliquotasDePisCofins(op, t, h);
        var pc = Fracao(pis.Valor + cofins.Valor);
        if (!op.PagaIcms)
        {
            var iss = op.PagaIss ? Fracao(op.Hoje.Iss) : 0;
            return h.IssForaDoPisCofins ? 1 / ((1 - iss) * (1 - pc)) : 1 / (1 - iss - pc);
        }
        var q = Fracao(CalculoHoje.AliquotaDoIpi(op));
        var a = IcmsCheio(op, t, 100) * (CalculoHoje.IpiEntraNaBaseDoIcms(op) ? 1 + q : 1);
        return (1 + q) / ((1 - a) * (1 - pc));
    }

    public static decimal FatorReforma(Operacao op, Periodo p, Hipoteses h, ITabelas t)
    {
        var aliquotas = t.Aliquotas(p, h);
        var classe = t.Classificacao(op.Classificacao);
        var governo = op.Comprador == TipoComprador.Governo ? t.RedutorDoGoverno(p).Valor : 0;
        decimal Efetiva(decimal aliquota, decimal reducao) => AliquotaEfetiva.Calcular(aliquota, reducao, governo, h.Arredondamento);

        var novos = op.VendedorNaoContribuinte ? 0 : Fracao(Efetiva(aliquotas.Cbs.Valor, classe.ReducaoCbs)
            + Efetiva(aliquotas.IbsEstado.Valor, classe.ReducaoIbs)
            + Efetiva(aliquotas.IbsMunicipio.Valor, classe.ReducaoIbs));
        var seletivo = Fracao(CalculoReforma.SeletivoDaVenda(op, p, t)?.Valor ?? 0);
        var fator = aliquotas.FatorIcmsIss.Valor;
        var velho = op.PagaIss ? Fracao(op.Hoje.Iss) * Fracao(fator) : op.PagaIcms ? IcmsCheio(op, t, fator) : 0;
        var g = 1 / (1 - velho);
        return (1 + seletivo) * (h.NovosNaBaseDoIcmsEIss ? (1 + novos) * g : novos + g);
    }

    private static decimal IcmsCheio(Operacao op, ITabelas t, decimal fator)
    {
        var aliquota = !op.EntreEstados ? op.Hoje.Icms + op.Hoje.Fcp
            : op.TemDifal ? Math.Max(op.Hoje.Icms, CalculoHoje.Interestadual(op, t)) + op.Hoje.Fcp
            : CalculoHoje.Interestadual(op, t);
        return Fracao(aliquota) * Fracao(fator) * (1 - Fracao(op.Hoje.ReducaoDaBase));
    }
}
