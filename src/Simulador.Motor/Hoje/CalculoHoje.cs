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
        var servico = op.Tipo == TipoOperacao.Servico;
        if (servico)
        {
            conta.Cobrar(Tributo.Iss, "iss", "ISS", "{0} × {1}", vo, op.Hoje.Iss, Situacao.Informado, [t.Norma("lc116")]);
        }
        else
        {
            CobrarIcms(op, t, conta, vo);
        }

        var icms = conta[Tributo.Icms] + conta[Tributo.Difal] + conta[Tributo.Fcp];
        var iss = conta[Tributo.Iss];
        var basePisCofins = vo - icms - (h.IssForaDoPisCofins ? iss : 0);
        m.Registrar("basePisCofins", "Base de PIS e Cofins", servico && !h.IssForaDoPisCofins ? "{0}" : "{0} − {1}",
            [Reais("valor da operação", vo), Reais(servico ? "ISS" : "ICMS, DIFAL e FCP", icms + iss)], basePisCofins,
            servico ? Situacao.EmDisputa : Situacao.Oficial, servico ? [t.Norma("tema118")] : [t.Norma("tema69"), t.Norma("stj1372")]);

        var (pis, cofins) = AliquotasDePisCofins(op, t);
        conta.Cobrar(Tributo.Pis, "pis", "PIS", "{0} × {1}", basePisCofins, pis.Valor, pis.Situacao, pis.Fontes);
        conta.Cobrar(Tributo.Cofins, "cofins", "Cofins", "{0} × {1}", basePisCofins, cofins.Valor, cofins.Situacao, cofins.Fontes);

        var ipi = conta[Tributo.Ipi];
        var liquido = vo - icms - iss - conta[Tributo.Pis] - conta[Tributo.Cofins];
        m.Registrar("precoLiquido", "Preço líquido", "{0} − {1} − {2} − {3}",
            [
                Reais("valor da operação", vo),
                Reais(servico ? "ISS" : "ICMS, DIFAL e FCP", icms + iss),
                Reais("PIS", conta[Tributo.Pis]),
                Reais("Cofins", conta[Tributo.Cofins]),
            ],
            liquido, m.Situacao, [t.Norma("metodo")]);
        m.Registrar("precoFinal", "Preço final", ipi == 0 ? "{0}" : "{0} + {1}",
            [Reais("valor da operação", vo), Reais("IPI", ipi)], vo + ipi, m.Situacao, [t.Norma("metodo")]);
        return conta.Fechar(Id, liquido, vo + ipi);
    }

    /// <summary>O IPI fica fora da base do ICMS só na venda entre contribuintes, para revenda ou indústria.</summary>
    internal static bool IpiEntraNaBaseDoIcms(Operacao op) => !(op.CompradorEhEmpresa && op.CompradorRevende);

    internal static decimal AliquotaDoIpi(Operacao op) => op.Papel == PapelDoVendedor.Revende ? 0 : op.Hoje.Ipi;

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

    internal static decimal RegistrarOperacao(Operacao op, Memoria m, ITabelas t)
    {
        var extras = op.Frete + op.Seguro + op.Outras;
        var formula = "{0}" + (extras != 0 ? " + {1}" : "") + (op.Desconto != 0 ? " − {2}" : "");
        return m.Registrar("valorDaOperacao", "Valor da operação", formula,
            [Reais("valor", op.Valor), Reais("frete, seguro e outras", extras), Reais("desconto", op.Desconto)],
            op.ValorDaOperacao, Situacao.Oficial, [t.Norma(op.Tipo == TipoOperacao.Servico ? "lc116" : "lc87")]);
    }

    private static void CobrarIcms(Operacao op, ITabelas t, Conta conta, decimal vo)
    {
        IReadOnlyList<Fonte> lei = [t.Norma("lc87")];
        var ipi = 0m;
        if (AliquotaDoIpi(op) != 0)
        {
            ipi = conta.Cobrar(Tributo.Ipi, "ipi", "IPI", "{0} × {1}", vo, AliquotaDoIpi(op), Situacao.Informado, [t.Norma("ripi"), t.Norma("rsf1")]);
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
            conta.Cobrar(Tributo.Icms, "icms", "ICMS", "{0} × {1}", baseIcms, op.Hoje.Icms, Situacao.Informado, lei);
        }
        else
        {
            var inter = Interestadual(op, t);
            conta.Cobrar(Tributo.Icms, "icms", "ICMS da origem", "{0} × {1}", baseIcms, inter, Situacao.Oficial, [t.Norma("rsf22")]);
            if (op.TemDifal)
            {
                conta.Cobrar(Tributo.Difal, "difal", "DIFAL do destino", "{0} × ({2} − {3})", baseIcms, op.Hoje.Icms - inter,
                    Situacao.Informado, [t.Norma("cv236")], Porcento("interna do destino", op.Hoje.Icms), Porcento("interestadual", inter));
            }
        }
        if (op.Hoje.Fcp != 0 && (!op.EntreEstados || op.TemDifal))
        {
            conta.Cobrar(Tributo.Fcp, "fcp", "Fundo de combate à pobreza", "{0} × {1}", baseIcms, op.Hoje.Fcp, Situacao.Informado, lei);
        }
    }
}
