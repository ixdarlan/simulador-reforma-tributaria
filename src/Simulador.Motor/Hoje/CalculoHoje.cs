using static Simulador.Motor.Arredondamento;
using static Simulador.Motor.Operando;

namespace Simulador.Motor;

/// <summary>Os impostos do sistema que está acabando: ICMS, ISS, PIS, Cofins e IPI.</summary>
public static class CalculoHoje
{
    public const string Id = "hoje";

    public static Apuracao Calcular(Operacao op, Hipoteses h, ITabelas t)
    {
        if (op.Vendedor == RegimeVendedor.SimplesNacional)
        {
            return SimplesNacional.VendaHoje(op, h, t);
        }

        var conta = new Conta(h.Arredondamento);
        var m = conta.Memoria;
        var vo = RegistrarOperacao(op, m, t);
        if (op.PagaIss)
        {
            conta.Cobrar(Tributo.Iss, "ISS", "{0} × {1}", vo, op.Hoje.Iss, Situacao.Informado, [t.Norma("lc116")]);
        }
        else if (op.PagaIcms)
        {
            CobrarIcms(op, t, conta, vo);
        }
        else
        {
            RegistrarSemImposto(op, m, t);
        }

        var icms = conta[Tributo.Icms] + conta[Tributo.Difal] + conta[Tributo.Fcp];
        var iss = conta[Tributo.Iss];
        var basePisCofins = vo - icms - (h.IssForaDoPisCofins ? iss : 0);
        var imposto = op.PagaIss ? "ISS" : "ICMS, DIFAL e FCP";
        IReadOnlyList<Fonte> leiDaBase = op switch
        {
            { PagaIss: true } => [t.Norma("tema118")],
            { PagaIcms: false } => ReceitaBruta(t),
            { Tipo: TipoOperacao.Servico } => [t.Norma("tema69")],
            _ => [t.Norma("tema69"), t.Norma("stj1372")],
        };
        m.Registrar("basePisCofins", "Base de PIS e Cofins", op.PagaIcms || (op.PagaIss && h.IssForaDoPisCofins) ? "{0} − {1}" : "{0}",
            [Reais("valor da operação", vo), Reais(imposto, icms + iss)], basePisCofins, op.PagaIss ? Situacao.EmDisputa : Situacao.Oficial, leiDaBase);

        var (pis, cofins) = AliquotasDePisCofins(op, t);
        conta.Cobrar(Tributo.Pis, "PIS", "{0} × {1}", basePisCofins, pis.Valor, pis.Situacao, pis.Fontes);
        conta.Cobrar(Tributo.Cofins, "Cofins", "{0} × {1}", basePisCofins, cofins.Valor, cofins.Situacao, cofins.Fontes);

        var ipi = conta[Tributo.Ipi];
        var liquido = vo - icms - iss - conta[Tributo.Pis] - conta[Tributo.Cofins];
        m.Registrar("precoLiquido", "Preço líquido", op.PagaIss || op.PagaIcms ? "{0} − {1} − {2} − {3}" : "{0} − {2} − {3}",
            [
                Reais("valor da operação", vo),
                Reais(imposto, icms + iss),
                Reais("PIS", conta[Tributo.Pis]),
                Reais("Cofins", conta[Tributo.Cofins]),
            ],
            liquido, m.Situacao, [t.Norma("metodo")]);
        m.Registrar("precoFinal", "Preço final", ipi == 0 ? "{0}" : "{0} + {1}",
            [Reais("valor da operação", vo), Reais("IPI", ipi)], vo + ipi, m.Situacao, [t.Norma("metodo")]);
        return conta.Fechar(Id, liquido, vo + ipi, t.Norma("metodo"));
    }

    /// <summary>O IPI fica fora da base do ICMS só na venda entre contribuintes, para revenda ou indústria.</summary>
    internal static bool IpiEntraNaBaseDoIcms(Operacao op) => !(op.CompradorEhEmpresa && op.CompradorRevende);

    internal static decimal AliquotaDoIpi(Operacao op) => op.Tipo == TipoOperacao.Servico || op.Papel == PapelDoVendedor.Revende ? 0 : op.Hoje.Ipi;

    internal static decimal Interestadual(Operacao op, ITabelas t) =>
        op.Hoje.IcmsInterestadual ?? t.IcmsInterestadual(op.Origem, op.Destino, op.ProdutoImportado);

    internal static (Parametro<decimal> Pis, Parametro<decimal> Cofins) AliquotasDePisCofins(Operacao op, ITabelas t)
    {
        if (op.Hoje.PisCofins != PisCofinsHoje.Informado)
        {
            return (t.Pis(op.Vendedor, op.Hoje.PisCofins), t.Cofins(op.Vendedor, op.Hoje.PisCofins));
        }
        const string regra = "Informado por você";
        IReadOnlyList<Fonte> fontes = [t.Norma("usuario")];
        return (new("pis.informado", op.Hoje.PisInformado, Situacao.Informado, regra, fontes),
            new("cofins.informado", op.Hoje.CofinsInformado, Situacao.Informado, regra, fontes));
    }

    /// <summary>
    /// A lei por trás do ICMS de hoje ou, no serviço que não paga nada, da falta dele.
    /// Quem troca o que a tabela sugere vira a fonte, menos no que está em disputa.
    /// </summary>
    internal static (Situacao Situacao, IReadOnlyList<Fonte> Fontes) LeiDoImposto(Operacao op, ITabelas t)
    {
        if (op.Tipo == TipoOperacao.Mercadoria)
        {
            return (Situacao.Informado, [t.Norma("lc87")]);
        }
        return t.RegraDoServico(op.Produto) is { } regra && (regra.SemIss == op.SemIss || regra.Situacao == Situacao.EmDisputa)
            ? (regra.Situacao, regra.Fontes)
            : (Situacao.Informado, [t.Norma(op.PagaIcms ? "lc87.2" : "usuario")]);
    }

    internal static void RegistrarSemImposto(Operacao op, Memoria m, ITabelas t)
    {
        var (situacao, fontes) = LeiDoImposto(op, t);
        m.Registrar("semImposto", "ISS e ICMS", "este serviço não paga nenhum dos dois", [], 0, situacao, fontes);
    }

    internal static decimal RegistrarOperacao(Operacao op, Memoria m, ITabelas t)
    {
        var extras = op.Frete + op.Seguro + op.Outras;
        var formula = "{0}" + (extras != 0 ? " + {1}" : "") + (op.Desconto != 0 ? " − {2}" : "");
        return m.Registrar("valorDaOperacao", "Valor da operação", formula,
            [Reais("valor", op.Valor), Reais("frete, seguro e outras", extras), Reais("desconto", op.Desconto)],
            op.ValorDaOperacao, Situacao.Oficial, op.PagaIss ? [t.Norma("lc116")] : op.PagaIcms ? [t.Norma("lc87")] : ReceitaBruta(t));
    }

    private static IReadOnlyList<Fonte> ReceitaBruta(ITabelas t) => [t.Norma("l9718"), t.Norma("l10833")];

    private static void CobrarIcms(Operacao op, ITabelas t, Conta conta, decimal vo)
    {
        IReadOnlyList<Fonte> lei = [t.Norma("lc87")];
        var ipi = 0m;
        if (AliquotaDoIpi(op) != 0)
        {
            ipi = conta.Cobrar(Tributo.Ipi, "IPI", "{0} × {1}", vo, AliquotaDoIpi(op), Situacao.Informado, [t.Norma("ripi"), t.Norma("rsf1")]);
        }
        var ipiNaBase = IpiEntraNaBaseDoIcms(op) ? ipi : 0;
        var reducao = op.Hoje.ReducaoDaBase;
        var baseIcms = conta.Dinheiro((vo + ipiNaBase) * (1 - Fracao(reducao)));
        var formula = (ipiNaBase, reducao) switch
        {
            (0, 0) => "{0}",
            (_, 0) => "{0} + {1}",
            (0, _) => "{0} × (1 − {2})",
            _ => "({0} + {1}) × (1 − {2})",
        };
        conta.Memoria.Registrar("baseIcms", "Base do ICMS", formula,
            [Reais("valor da operação", vo), Reais("IPI", ipiNaBase), Porcento("redução da base", reducao)], baseIcms, Situacao.Oficial, lei);

        if (!op.EntreEstados)
        {
            var (situacao, fontes) = LeiDoImposto(op, t);
            conta.Cobrar(Tributo.Icms, "ICMS", "{0} × {1}", baseIcms, op.Hoje.Icms, situacao > Situacao.Informado ? situacao : Situacao.Informado, fontes);
        }
        else
        {
            var inter = Interestadual(op, t);
            conta.Cobrar(Tributo.Icms, "ICMS da origem", "{0} × {1}", baseIcms, inter, Situacao.Oficial, [t.Norma("rsf22")]);
            // Alíquota menor no destino: a origem já cobrou tudo, e o destino não devolve.
            if (op.TemDifal && op.Hoje.Icms >= inter)
            {
                conta.Cobrar(Tributo.Difal, "DIFAL do destino", "{0} × ({2} − {3})", baseIcms, op.Hoje.Icms - inter,
                    Situacao.Informado, [t.Norma("cv236")], Porcento("interna do destino", op.Hoje.Icms), Porcento("interestadual", inter));
            }
        }
        if (op.Hoje.Fcp != 0 && (!op.EntreEstados || op.TemDifal))
        {
            conta.Cobrar(Tributo.Fcp, "Fundo de combate à pobreza", "{0} × {1}", baseIcms, op.Hoje.Fcp, Situacao.Informado, lei);
        }
    }
}
