using static Simulador.Motor.Arredondamento;
using static Simulador.Motor.Operando;

namespace Simulador.Motor;

/// <summary>A venda em um período da transição: Seletivo, CBS, IBS e o ICMS ou ISS que ainda restou.</summary>
public static class CalculoReforma
{
    /// <summary>Parte do preço líquido e chega ao preço final.</summary>
    public static Apuracao Calcular(decimal precoLiquido, Operacao op, Periodo p, Hipoteses h, ITabelas t)
    {
        if (op.Vendedor == RegimeVendedor.SimplesNacional)
        {
            return SimplesNacional.Venda(precoLiquido, op, p, h, t);
        }
        // Quem não é contribuinte não põe CBS e IBS no preço: ele continua o de hoje.
        if (op.VendedorNaoContribuinte && !p.EhTeste)
        {
            return CalcularComPrecoFinal(CalculoHoje.Calcular(op, h, t).PrecoFinal, op, p, h, t);
        }
        return p.EhTeste ? CalcularTeste(op, p, h, t) : Montar(precoLiquido, op, p, h, t, 0);
    }

    /// <summary>Acha o preço líquido que leva ao preço final informado.</summary>
    public static Apuracao CalcularComPrecoFinal(decimal precoFinal, Operacao op, Periodo p, Hipoteses h, ITabelas t)
    {
        if (op.Vendedor == RegimeVendedor.SimplesNacional)
        {
            return SimplesNacional.VendaComPrecoFinal(precoFinal, op, p, h, t);
        }
        if (p.EhTeste)
        {
            return CalcularTeste(op, p, h, t);
        }

        var chute = Dinheiro(precoFinal / FormaFechada.FatorReforma(op, p, h, t), h.Arredondamento);
        decimal melhor = chute, menorDiferenca = decimal.MaxValue, sobra = 0;
        for (var centavos = -6; centavos <= 6; centavos++)
        {
            var liquido = chute + centavos / 100m;
            var diferenca = precoFinal - Montar(liquido, op, p, h, t, 0).PrecoFinal;
            // Em empate, fica o maior preço líquido.
            if (Math.Abs(diferenca) <= menorDiferenca)
            {
                (melhor, menorDiferenca, sobra) = (liquido, Math.Abs(diferenca), diferenca);
            }
        }
        return Montar(melhor, op, p, h, t, sobra);
    }

    /// <summary>Em 2026 e no começo de 2027, CBS e IBS vão na nota, mas o preço é o de hoje.</summary>
    private static Apuracao CalcularTeste(Operacao op, Periodo p, Hipoteses h, ITabelas t)
    {
        var hoje = CalculoHoje.Calcular(op, h, t);
        var aliquotas = t.Aliquotas(p, h);
        var classe = t.Classificacao(op.Classificacao);
        if (op.VendedorNaoContribuinte)
        {
            return hoje with { Periodo = p.Id };
        }
        var teste = new Memoria();
        void Linha(string id, string titulo, Parametro<decimal> aliquota, decimal reducao)
        {
            var efetiva = AliquotaEfetiva.Calcular(aliquota.Valor, reducao, 0, h.Arredondamento);
            teste.Registrar(id, titulo, "{0} × {1}", [Reais("preço líquido", hoje.PrecoLiquido), Porcento("alíquota", efetiva)],
                Dinheiro(hoje.PrecoLiquido * Fracao(efetiva), h.Arredondamento), MaisFraca(aliquota.Situacao, DoEnquadramento(op, t)), aliquota.Fontes);
        }
        Linha("cbsTeste", "CBS de teste", aliquotas.Cbs, classe.ReducaoCbs);
        Linha("ibsTeste", "IBS de teste", aliquotas.IbsEstado, classe.ReducaoIbs);
        return hoje with { Periodo = p.Id, Memoria = [.. hoje.Memoria, .. teste.Linhas] };
    }

    private static Apuracao Montar(decimal liquido, Operacao op, Periodo p, Hipoteses h, ITabelas t, decimal sobra)
    {
        var conta = new Conta(h.Arredondamento);
        var m = conta.Memoria;
        var aliquotas = t.Aliquotas(p, h);
        var classe = t.Classificacao(op.Classificacao);
        var governo = op.Comprador == TipoComprador.Governo ? t.RedutorDoGoverno(p) : null;

        m.Registrar("precoLiquido", "Preço líquido", op.VendedorNaoContribuinte ? "o que leva ao preço de hoje, sem CBS e IBS" : h.Preco == HipoteseDePreco.SegurarPreco ? "o que leva ao preço final mantido" : "o mesmo de hoje",
            [], liquido, Situacao.Oficial, [t.Norma("metodo")]);

        var seletivo = SeletivoDaVenda(op, p, t);
        if (seletivo is not null)
        {
            conta.Cobrar(Tributo.Seletivo, "Imposto Seletivo", "{0} × {1}", liquido, seletivo.Valor, seletivo.Situacao, seletivo.Fontes);
            m.Registrar("baseNova", "Base de CBS e IBS", "{0} + {1}",
                [Reais("preço líquido", liquido), Reais("Seletivo", conta[Tributo.Seletivo])], liquido + conta[Tributo.Seletivo],
                seletivo.Situacao, [t.Norma("lc214.12")]);
        }
        var nova = liquido + conta[Tributo.Seletivo];

        void CobrarNovo(Tributo tributo, string titulo, Parametro<decimal> aliquota, decimal reducao)
        {
            var efetiva = AliquotaEfetiva.Calcular(aliquota.Valor, reducao, governo?.Valor ?? 0, h.Arredondamento);
            var formula = "{0} × {1}";
            var extras = new List<Operando>();
            if (reducao != 0 || governo is not null)
            {
                formula += ", que é {2}";
                extras.Add(Porcento("alíquota cheia", aliquota.Valor));
            }
            if (reducao != 0)
            {
                formula += " × (1 − {3})";
                extras.Add(Porcento("redução", reducao));
            }
            if (governo is not null)
            {
                formula += $" × (1 − {{{extras.Count + 2}}})";
                extras.Add(Porcento("redutor do governo", governo.Valor));
            }
            var situacao = MaisFraca(aliquota.Situacao, MaisFraca(governo?.Situacao ?? Situacao.Oficial, DoEnquadramento(op, t)));
            IReadOnlyList<Fonte> fontes = [.. aliquota.Fontes, .. reducao != 0 ? classe.Fontes : [], .. governo?.Fontes ?? []];
            conta.Cobrar(tributo, titulo, formula, nova, efetiva, situacao, fontes, [.. extras]);
        }
        if (!op.VendedorNaoContribuinte)
        {
            CobrarNovo(Tributo.Cbs, "CBS", aliquotas.Cbs, classe.ReducaoCbs);
            CobrarNovo(Tributo.IbsEstado, "IBS do estado", aliquotas.IbsEstado, classe.ReducaoIbs);
            CobrarNovo(Tributo.IbsMunicipio, "IBS do município", aliquotas.IbsMunicipio, classe.ReducaoIbs);
        }

        var novos = conta[Tributo.Cbs] + conta[Tributo.IbsEstado] + conta[Tributo.IbsMunicipio];
        if (aliquotas.FatorIcmsIss.Valor != 0)
        {
            if (op.PagaIss || op.PagaIcms)
            {
                CobrarVelho(op, h, t, conta, aliquotas.FatorIcmsIss, nova, novos);
            }
            else
            {
                CalculoHoje.RegistrarSemImposto(op, m, t);
            }
        }
        var velhos = conta[Tributo.Icms] + conta[Tributo.Difal] + conta[Tributo.Fcp] + conta[Tributo.Iss];
        var final = nova + novos + velhos;
        m.Registrar("precoFinal", "Preço final", velhos == 0 ? "{0} + {1}" : "{0} + {1} + {2}",
            [Reais("base de CBS e IBS", nova), Reais("CBS e IBS", novos), Reais("ICMS ou ISS", velhos)], final, m.Situacao, [t.Norma("metodo")]);
        return conta.Fechar(p.Id, liquido, final, t.Norma("metodo"), sobra);
    }

    private static Situacao MaisFraca(Situacao a, Situacao b) => a > b ? a : b;

    /// <summary>Quando a lei e a base oficial não batem, a classificação do produto é uma leitura da lei.</summary>
    private static Situacao DoEnquadramento(Operacao op, ITabelas t) => t.DuvidaDoProduto(op.Produto) is null ? Situacao.Oficial : Situacao.Interpretacao;

    /// <summary>O ICMS e o ISS são cobrados "por dentro": a alíquota incide sobre o preço que já os contém.</summary>
    private static void CobrarVelho(Operacao op, Hipoteses h, ITabelas t, Conta conta, Parametro<decimal> fator, decimal nova, decimal novos)
    {
        decimal NoAno(decimal aliquota) => Aliquota(aliquota * Fracao(fator.Valor), h.Arredondamento);

        var dentro = nova + (h.NovosNaBaseDoIcmsEIss ? novos : 0);
        var reducao = op.PagaIss ? 0 : op.Hoje.ReducaoDaBase;
        var interna = NoAno(op.Hoje.Icms);
        var inter = op.EntreEstados ? NoAno(CalculoHoje.Interestadual(op, t)) : 0;
        var soInterestadual = op.EntreEstados && !op.TemDifal;
        var fcp = soInterestadual ? 0 : NoAno(op.Hoje.Fcp);
        var iss = NoAno(op.Hoje.Iss);
        // A dúvida é se CBS e IBS entram nesta base. Sem eles, cada alíquota tem a situação de hoje.
        Situacao Com(Situacao deHoje) => novos == 0 ? MaisFraca(fator.Situacao, deHoje) : Situacao.EmDisputa;
        var cheia = op.PagaIss ? iss : (soInterestadual ? inter : Math.Max(interna, inter)) + fcp;

        var fica = 1 - Fracao(reducao);
        var velha = conta.Dinheiro(dentro / (1 - Fracao(cheia) * fica) * fica);
        var formula = (h.NovosNaBaseDoIcmsEIss ? "({0} + {1})" : "{0}") + (reducao == 0 ? " ÷ (1 − {2})" : " ÷ (1 − {2} × (1 − {3})) × (1 − {3})");
        conta.Memoria.Registrar("baseVelha", op.PagaIss ? "Base do ISS" : "Base do ICMS", formula,
            [Reais("preço sem ICMS e ISS", nova), Reais("CBS e IBS", novos), Porcento("alíquota do ano", cheia), Porcento("redução da base", reducao)],
            velha, Com(Situacao.Oficial), [t.Norma(op.PagaIss ? "lc116" : "lc87"), t.Norma("baseIcms")]);

        var lei = CalculoHoje.LeiDoImposto(op, t);
        IReadOnlyList<Fonte> fontes = [.. op.PagaIss ? [t.Norma("lc116")] : lei.Fontes, .. fator.Fontes];
        if (op.PagaIss)
        {
            conta.Cobrar(Tributo.Iss, "ISS", "{0} × {1}", velha, iss, Com(Situacao.Informado), fontes);
            return;
        }
        conta.Cobrar(Tributo.Icms, op.EntreEstados ? "ICMS da origem" : "ICMS", "{0} × {1}", velha,
            op.EntreEstados ? inter : interna, Com(op.EntreEstados ? Situacao.Oficial : MaisFraca(Situacao.Informado, lei.Situacao)), fontes);
        if (op.TemDifal && interna >= inter)
        {
            conta.Cobrar(Tributo.Difal, "DIFAL do destino", "{0} × ({2} − {3})", velha, interna - inter, Com(Situacao.Informado),
                [t.Norma("cv236"), .. fator.Fontes], Porcento("interna do destino", interna), Porcento("interestadual", inter));
        }
        if (fcp != 0)
        {
            conta.Cobrar(Tributo.Fcp, "Fundo de combate à pobreza", "{0} × {1}", velha, fcp, Com(Situacao.Informado), fontes);
        }
    }

    /// <summary>Só o fabricante paga na venda. O importador já pagou na entrada no país.</summary>
    internal static Parametro<decimal>? SeletivoDaVenda(Operacao op, Periodo p, ITabelas t) =>
        !op.VendedorNaoContribuinte && op.Tipo == TipoOperacao.Mercadoria && op.Papel == PapelDoVendedor.Fabrica && !p.EhTeste
            ? t.Seletivo(op.Produto, op.CategoriaDoSeletivo, p)?.Aliquota
            : null;
}
