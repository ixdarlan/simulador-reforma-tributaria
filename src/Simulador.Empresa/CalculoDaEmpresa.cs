using Simulador.Motor;
using Simulador.Relatorio;
using static Simulador.Motor.Operando;

namespace Simulador.Empresa;

/// <summary>O mês da empresa: a soma das operações dela, com o crédito das compras confrontado com o débito das vendas.</summary>
public static class CalculoDaEmpresa
{
    /// <summary>Acima disto, a conta mostra os maiores e junta o resto em uma parcela só.</summary>
    private const int ParcelasNaConta = 12;

    public static ResultadoDaEmpresa Calcular(DadosDaEmpresa e, Hipoteses h, ITabelas t)
    {
        var comConta = new List<(Grupo Original, Grupo DaConta)>();
        var fora = new List<Grupo>();
        var avisos = new List<Aviso>();
        foreach (var original in e.Grupos.Where(g => g.Area is Area.Vendas or Area.Compras or Area.Despesas && g.Operacao.ValorDaOperacao != 0))
        {
            var g = ParaAConta(original, e, t);
            if (MotivoSemConta(g, h, t) is { } motivo)
            {
                fora.Add(g);
                avisos.Add(new("fora-da-conta", $"{g.Nome}: {FormatoBr.Reais(g.Operacao.ValorDaOperacao)} fora da conta. {motivo}"));
            }
            else
            {
                comConta.Add((original, g));
            }
        }

        Periodo?[] periodos = [null, .. t.Periodos(h.InicioDaCobranca)];
        var linhas = periodos.Select(_ => new List<Linha>(comConta.Count)).ToArray();
        var revendeMonofasico = false;
        var doMonofasico = new SortedDictionary<string, Aviso>(StringComparer.Ordinal);
        var contas = ContasGuardadas.De(comConta, e, h, t);
        for (var n = 0; n < contas.Length; n++)
        {
            for (var i = 0; i < contas[n].Linhas.Length; i++)
            {
                linhas[i].Add(contas[n].Linhas[i]);
            }
            var nome = comConta[n].DaConta.Nome;
            foreach (var aviso in contas[n].Avisos)
            {
                if (aviso.Codigo == "monofasico-revenda")
                {
                    revendeMonofasico = true;
                }
                else if (aviso.Codigo.StartsWith("simples-monofasico", StringComparison.Ordinal))
                {
                    // Um por texto: dois produtos podem pedir avisos diferentes com o mesmo código.
                    doMonofasico[$"{aviso.Codigo}\n{aviso.Texto}"] = aviso;
                }
                else
                {
                    avisos.Add(aviso with { Texto = $"{nome}: {aviso.Texto}", De = nome });
                }
            }
        }
        avisos.AddRange(doMonofasico.Values);
        if (e.ApropriacaoDoEstoque is { } escolhido && EstoqueDeAbertura.Pedido(e, h) is var usado && usado != escolhido && EstoqueDeAbertura.ComDireito(e, t) > 0)
        {
            avisos.Add(new("estoque-mes", $"O pedido do crédito do estoque é feito {EstoqueDeAbertura.Prazo(h)}: a conta usa {usado.Month:00}/2027 no lugar do mês escolhido."));
        }
        if (revendeMonofasico)
        {
            avisos.Add(new("monofasico-revenda", "Nos monofásicos que a empresa revende, o PIS e a Cofins de hoje vêm no preço do fornecedor e saem em março de 2027. A comparação usa o custo de compra de hoje: falta o novo preço do fornecedor."));
        }
        // Um período não depende do outro.
        var meses = new MesDaEmpresa[periodos.Length];
        ContasGuardadas.Dividir(Enumerable.Range(0, periodos.Length), i => meses[i] = Fechar(periodos[i], linhas[i], e, h, t), comConta.Count);

        if (comConta.Any(g => g.DaConta.FaltaResponder && g.DaConta.Area != Area.Vendas))
        {
            avisos.Add(new("falta-responder", "Compra com pergunta em aberto entrou sem crédito."));
        }
        if (meses.Any(m => m.SaldoCredor > 0))
        {
            avisos.Add(new("saldo-credor", "Em algum período o crédito passa do débito. O que sobra vira saldo credor, que fica fora da sobra do mês e abate os próximos meses; o de CBS e IBS pode ser pedido de volta."
                + (comConta.Any(g => g.DaConta.Area == Area.Vendas) ? " \"Vendas que empatam no caixa\" também não conta esse saldo, que volta depois." : "")));
            avisos.Add(new("saldo-credor-prazo", PrazoDeUso(e, [.. meses.SelectMany(m => m.Impostos.Where(i => i.Value.SaldoCredor > 0).Select(i => i.Key))])));
        }
        if (meses.Any(m => m.Valor("estoque.naoAbatido") > 0))
        {
            avisos.Add(new("estoque-nao-abatido", "Em algum período a CBS das vendas do mês não alcança a parcela do estoque. A diferença fica como não abatida no mês e não é devolvida em dinheiro."));
        }
        if (e.Simples is { } s && s.Receita12Meses > SimplesNacional.Sublimite)
        {
            avisos.Add(new("sublimite", "Nessa faixa, ICMS, ISS e IBS não entram no DAS. Esta conta mostra só a parte de dentro."));
        }
        return new(meses[0], meses[1..], [.. linhas.SelectMany((ls, i) => ls.Select(l => new GrupoNoPeriodo(meses[i].Periodo, l.Grupo.Id, l.Preco, l.Impostos.Sum(x => x.Valor), l.Situacao)))], fora, avisos);
    }

    internal sealed record Linha(Grupo Grupo, decimal Preco, IReadOnlyList<Parcela> Impostos, Situacao Situacao, IReadOnlyList<LinhaDeMemoria> Memoria)
    {
        public decimal CreditoDoCliente { get; init; }

        /// <summary>A conta do crédito e do custo de quem compra. Vazia quando ele não toma crédito.</summary>
        public IReadOnlyList<LinhaDeMemoria> MemoriaDoComprador { get; init; } = [];

        /// <summary>O da nota, dê ele crédito ou não.</summary>
        public decimal Icms { get; init; }

        public decimal Fica => Preco - Impostos.Sum(x => x.Valor);
    }

    internal readonly record struct Parcela(Imposto Imposto, decimal Valor, Situacao Situacao);

    /// <summary>O regime é o da empresa em todas as vendas e em todas as compras, diga a operação o que disser.</summary>
    public static Grupo DaEmpresa(Grupo g, DadosDaEmpresa e)
    {
        if (g.Area is Area.Vendas or Area.ContratosDeVenda)
        {
            // Venda importada da EFD antes de o arquivo dizer de onde vinha o PIS e a Cofins. Só na conta: nada é gravado.
            var hoje = g.Operacao.Hoje.RegraDoPisCofins is null && g.Id.StartsWith("efd:v:", StringComparison.Ordinal)
                ? g.Operacao.Hoje with { RegraDoPisCofins = "declarado.antigo" }
                : g.Operacao.Hoje;
            return g with { Operacao = g.Operacao with { Vendedor = e.Regime, Simples = e.Simples, Creditos = null, Hoje = hoje } };
        }
        var porFora = e is { Regime: RegimeVendedor.SimplesNacional, PorForaDoDas: true };
        var comprador = e.Regime switch
        {
            RegimeVendedor.LucroReal => TipoComprador.LucroReal,
            RegimeVendedor.LucroPresumido => TipoComprador.LucroPresumido,
            // Quem paga por fora toma crédito de CBS e IBS como os outros. O ICMS continua no DAS, sem crédito.
            _ => porFora ? TipoComprador.LucroPresumido : TipoComprador.SimplesNacional,
        };
        var creditos = g.FaltaResponder ? new(false, false, false)
            : porFora ? new(false, false, g.Operacao.Creditos?.CbsEIbs)
            : g.Operacao.Creditos;
        return g with { Operacao = g.Operacao with { Comprador = comprador, Creditos = creditos } };
    }

    /// <summary>
    /// Como o grupo entra na conta: o regime da empresa e o que ela é nos monofásicos.
    /// Não serve para carregar o formulário: gravaria no produto uma resposta que é da empresa.
    /// </summary>
    public static Grupo ParaAConta(Grupo g, DadosDaEmpresa e, ITabelas t)
    {
        g = DaEmpresa(g, e);
        var op = g.Operacao;
        if (op.Tipo != TipoOperacao.Mercadoria || t.RegraDoPisCofins(op.Produto)?.Tipo is not { } tipo)
        {
            return g;
        }
        var daEmpresa = e.PapeisNosMonofasicos?.FirstOrDefault(p => p.Tipo == tipo);
        if (g.Area is Area.Vendas or Area.ContratosDeVenda)
        {
            // A resposta do próprio produto vale mais.
            return daEmpresa is not null && op.Papel == PapelDoVendedor.Revende && op.Revenda is null
                ? g with { Operacao = op with { Papel = daEmpresa.Papel, Revenda = daEmpresa.Revenda } }
                : g;
        }
        // Na compra, Papel e Revenda são do fornecedor. O que a compra diz vale mais que a resposta do tipo.
        if (op.Papel == PapelDoVendedor.Revende && op.Revenda is null && e.PapeisDosFornecedores?.FirstOrDefault(p => p.Tipo == tipo) is { } fornecedor)
        {
            // Fora das bebidas, quem revende é zero no atacado e no varejo.
            var revenda = fornecedor.Revenda ?? (fornecedor.Papel == PapelDoVendedor.Revende && tipo != PapeisDaEmpresa.Bebidas ? TipoDeRevenda.Varejo : null);
            op = op with { Papel = fornecedor.Papel, Revenda = revenda };
        }
        // Como compradora, a empresa responde pelo que ela mesma é.
        AtividadeDoComprador? atividade = daEmpresa switch
        {
            null => null,
            { Papel: PapelDoVendedor.Fabrica } => AtividadeDoComprador.Fabricante,
            { Revenda: TipoDeRevenda.Varejo } => AtividadeDoComprador.Varejo,
            _ => AtividadeDoComprador.Atacado,
        };
        return g with { Operacao = op with { AtividadeDoComprador = op.AtividadeDoComprador ?? atividade } };
    }

    /// <summary>Por que o grupo fica fora da conta, com a página onde se responde o que falta. Nulo quando tem conta.</summary>
    /// <param name="daConta">O grupo como a conta o vê: ver <see cref="ParaAConta"/>.</param>
    public static string? MotivoSemConta(Grupo daConta, Hipoteses h, ITabelas t)
    {
        var op = daConta.Operacao;
        if (Comparador.MotivoSemConta(op, h, t) is not { } motivo)
        {
            return null;
        }
        if (motivo != Comparador.FaltaDoPisCofins(op, h, t) || OQueFalta(daConta, h, t) is not var (_, onde, porque))
        {
            return motivo;
        }
        // Na compra, a pergunta da venda ("você fabrica…") é sobre o fornecedor.
        return $"{(porque is null ? motivo : $"Falta dizer o que o fornecedor é: {porque}.")} {Textos.Maiusculo(onde)}.";
    }

    /// <summary>Para o aviso da página: cada resposta sobre monofásico que falta nos grupos fora da conta, uma vez.</summary>
    public static IReadOnlyList<string> OQueResponder(IReadOnlyList<Grupo> fora, Hipoteses h, ITabelas t) =>
        [.. fora.Select(g => OQueFalta(g, h, t) is var (falta, onde, _) ? $"Falta dizer {falta}: {onde}." : null).OfType<string>().Distinct()];

    private static (string Falta, string Onde, string? Porque)? OQueFalta(Grupo daConta, Hipoteses h, ITabelas t)
    {
        const string Voce = "responda na Visão geral, em \"Nos monofásicos, você\"";
        var op = daConta.Operacao;
        if (op.Tipo != TipoOperacao.Mercadoria || t.RegraDoPisCofins(op.Produto) is not { Tipo: { } tipo } regra
            || (regra.Confirmar && op.Hoje.RegraDoPisCofins is null) || Comparador.FaltaDoPisCofins(op, h, t) is null)
        {
            return null;
        }
        var venda = daConta.Area is Area.Vendas or Area.ContratosDeVenda;
        if (op.Papel == PapelDoVendedor.Revende && op.Revenda is null)
        {
            return venda
                ? ("o que a empresa é nos monofásicos que vende", Voce, null)
                : ("o que o fornecedor dos monofásicos é", "responda na Visão geral, em \"Nos monofásicos, o fornecedor\"", tipo == PapeisDaEmpresa.Bebidas
                    ? "em bebidas, fábrica, importador e atacado cobram PIS e Cofins, e o varejo não"
                    : "o preço de compra muda se ele revende ou se fabrica ou importa");
        }
        if (op.AtividadeDoComprador is not null || !op.CompradorEhEmpresa || !op.CompradorRevende)
        {
            return null;
        }
        return venda
            ? ("o que o cliente faz com o monofásico", daConta.Area == Area.Vendas
                ? "abra a venda, na página Vendas, e responda em \"Cliente é\""
                : "abra o contrato, na página Contratos, e responda em \"Cliente é\"", null)
            : ("o que a empresa é nos monofásicos que compra", Voce, null);
    }

    /// <summary>A conta de um grupo em um período: a venda ou, na compra, o preço e o crédito.</summary>
    public static IReadOnlyList<LinhaDeMemoria> ContaDoGrupo(Grupo g, string periodo, DadosDaEmpresa e, Hipoteses h, ITabelas t)
    {
        g = ParaAConta(g, e, t);
        var i = periodo == CalculoHoje.Id ? 0 : 1 + t.Periodos(h.InicioDaCobranca).ToList().FindIndex(p => p.Id == periodo);
        return (g.Area == Area.Vendas ? DaVenda(g, e, h, t) : DaCompra(g, e, h, t))[i].Memoria;
    }

    /// <summary>Hoje e depois cada período.</summary>
    internal static List<Linha> DaVenda(Grupo g, DadosDaEmpresa e, Hipoteses h, ITabelas t)
    {
        var hoje = CalculoHoje.Calcular(g.Operacao, h, t);
        List<Linha> linhas = [Vendida(g, hoje, true, t)];
        var periodos = t.Periodos(h.InicioDaCobranca);
        var contas = Comparador.Periodos(g.Operacao, h, t);
        for (var i = 0; i < periodos.Count; i++)
        {
            var conta = !EhPorFora(e) || periodos[i].EhTeste ? contas[i]
                : h.Preco == HipoteseDePreco.RepassarTudo ? SimplesForaDoDas.VendaQueSobra(hoje.PrecoLiquido, g.Operacao, periodos[i], h, t)
                : SimplesForaDoDas.Venda(contas[i].PrecoFinal, g.Operacao, periodos[i], h, t);
            // Segurando, o preço é o de hoje, e não o que a conta de trás para a frente conseguiu fechar.
            linhas.Add(Vendida(g, h.Preco == HipoteseDePreco.SegurarPreco ? NoPreco(conta, hoje.PrecoFinal) : conta, periodos[i].EhTeste, t));
        }
        return linhas;
    }

    /// <summary>Alguns preços nenhuma conta de trás para a frente fecha: falta ou sobra um centavo, e a memória diz isso.</summary>
    private static Apuracao NoPreco(Apuracao a, decimal preco)
    {
        var centavos = a.PrecoFinal - preco;
        return centavos == 0 ? a : a with
        {
            PrecoFinal = preco,
            Memoria = [.. a.Memoria.Select(l => l.Id != "precoFinal" ? l : l with
            {
                Formula = centavos > 0 ? "{0} − {1}" : "{0} + {1}",
                Operandos = [Reais("soma do que está acima", a.PrecoFinal), Reais("arredondamento", Math.Abs(centavos))],
                Valor = preco,
            })],
        };
    }

    private static Linha Vendida(Grupo g, Apuracao a, bool sistemaDeHoje, ITabelas t)
    {
        var comprador = CreditosDoComprador.Calcular(a, sistemaDeHoje, g.Operacao, t);
        var aParte = sistemaDeHoje && SimplesNacional.PagaPisCofinsAParte(g.Operacao, t);
        return new(g, a.PrecoFinal, Parcelas(a.Tributos, a, g.Operacao.Vendedor == RegimeVendedor.SimplesNacional, aParte), a.Situacao, a.Memoria)
        {
            CreditoDoCliente = comprador.Creditos,
            MemoriaDoComprador = comprador.Memoria,
        };
    }

    /// <summary>O preço de compra anda com o imposto do fornecedor, na medida do <see cref="DadosDaEmpresa.RepasseQueVale"/>, mesmo quando a empresa segura o dela.</summary>
    internal static List<Linha> DaCompra(Grupo g, DadosDaEmpresa e, Hipoteses h, ITabelas t)
    {
        h = h with { Preco = HipoteseDePreco.RepassarTudo };
        var hoje = CalculoHoje.Calcular(g.Operacao, h, t);
        List<Linha> linhas = [Comprada(g, hoje, true, t)];
        var periodos = t.Periodos(h.InicioDaCobranca);
        var contas = Comparador.Periodos(g.Operacao, h, t);
        var repasse = e.RepasseQueVale();
        for (var i = 0; i < periodos.Count; i++)
        {
            var conta = contas[i];
            if (repasse != 100 && !periodos[i].EhTeste)
            {
                var preco = Arredondamento.Dinheiro(hoje.PrecoFinal + Arredondamento.Fracao(repasse) * (conta.PrecoFinal - hoje.PrecoFinal), h.Arredondamento);
                conta = NoPreco(CalculoReforma.CalcularComPrecoFinal(preco, g.Operacao, periodos[i], h, t), preco);
            }
            linhas.Add(Comprada(g, conta, periodos[i].EhTeste, t));
        }
        return linhas;
    }

    private static Linha Comprada(Grupo g, Apuracao a, bool sistemaDeHoje, ITabelas t)
    {
        var custo = CreditosDoComprador.Calcular(a, sistemaDeHoje, g.Operacao, t);
        return new(g, a.PrecoFinal, Parcelas(custo.PorTributo, a, simples: false), a.Situacao, [.. a.Memoria, .. custo.Memoria]) { Icms = a.Valor(Tributo.Icms) };
    }

    /// <param name="aParte">No Simples, o PIS e a Cofins de quem fabrica ou importa monofásico são um imposto além do DAS.</param>
    private static Parcela[] Parcelas(IReadOnlyDictionary<Tributo, decimal> tributos, Apuracao a, bool simples, bool aParte = false) =>
        [.. tributos.Select(x => new Parcela(
            simples && !EhNovoPorFora(x.Key, a) && !(aParte && x.Key is Tributo.Pis or Tributo.Cofins) ? Imposto.Das : De(x.Key), x.Value, a.Situacoes.GetValueOrDefault(x.Key)))];

    /// <summary>Por fora, o IBS vem dividido entre estado e município; dentro do DAS, não.</summary>
    private static bool EhNovoPorFora(Tributo x, Apuracao a) =>
        x is Tributo.Cbs or Tributo.IbsEstado or Tributo.IbsMunicipio && a.Tributos.ContainsKey(Tributo.IbsEstado);

    private static bool EhPorFora(DadosDaEmpresa e) => e is { Regime: RegimeVendedor.SimplesNacional, PorForaDoDas: true };

    private static Imposto De(Tributo tributo) => tributo switch
    {
        Tributo.Ipi => Imposto.Ipi,
        Tributo.Icms => Imposto.Icms,
        Tributo.Difal or Tributo.Fcp => Imposto.DifalEFcp,
        Tributo.Iss => Imposto.Iss,
        Tributo.Pis or Tributo.Cofins => Imposto.PisCofins,
        Tributo.Seletivo => Imposto.Seletivo,
        Tributo.Cbs => Imposto.Cbs,
        Tributo.IbsEstado or Tributo.IbsMunicipio or Tributo.IbsDoDas => Imposto.Ibs,
        _ => Imposto.Das,
    };

    /// <summary>
    /// Como cada saldo credor volta, só para os tributos que têm saldo (LC 214, arts. 39, 41, 54 e 378; LC 87, art. 23;
    /// LC 227, arts. 132 a 137). O IPI não tem crédito nesta conta.
    /// </summary>
    private static string PrazoDeUso(DadosDaEmpresa e, HashSet<Imposto> comSaldo)
    {
        List<string> frases = [];
        if (comSaldo.Contains(Imposto.Cbs) || comSaldo.Contains(Imposto.Ibs))
        {
            frases.Add("CBS e IBS: o que sobra pode ser usado em até 5 anos. Abate os próximos meses ou pode ser pedido de volta. A análise do pedido leva até 180 dias, ou menos em alguns casos.");
            if (e is { Regime: RegimeVendedor.SimplesNacional, PorForaDoDas: true })
            {
                frases.Add("Quem recebe a devolução não pode voltar a pagar CBS e IBS no DAS no mesmo ano nem no seguinte.");
            }
        }
        if (comSaldo.Contains(Imposto.Icms))
        {
            frases.Add("ICMS: abate o dos próximos meses, para usar em até 5 anos. O que sobrar no fim de 2032 depende da homologação do estado e abate o IBS em 240 parcelas mensais.");
        }
        if (comSaldo.Contains(Imposto.PisCofins))
        {
            frases.Add("PIS e Cofins: abatem os próximos meses, e o que sobrar quando acabarem abate a CBS.");
        }
        return string.Join(' ', frases);
    }

    /// <summary>O DAS do mês é um só, sobre a receita somada: arredondar venda a venda daria outro número.</summary>
    private static ImpostoDoMes Das(Periodo? p, decimal vendas, decimal monofasicas, DadosDaEmpresa e, Hipoteses h, ITabelas t)
    {
        var periodo = p ?? t.Periodos(h.InicioDaCobranca)[0];
        var das = SimplesNacional.Calcular(e.Simples! with { ReceitaDoMes = vendas }, periodo, t, h.Arredondamento);
        var dentro = EhPorFora(e) && !periodo.EhTeste
            ? das.Valores.Where(v => v.Key is not (Tributo.Cbs or Tributo.IbsDoDas)).Sum(v => v.Value)
            : das.Total;
        // Sobre os monofásicos, o PIS e a Cofins não entram no DAS. Depois do monofásico, o valor chega zero.
        dentro -= new[] { Tributo.Pis, Tributo.Cofins }.Sum(x => Arredondamento.Dinheiro(monofasicas * Arredondamento.Fracao(das.Percentuais.GetValueOrDefault(x)), h.Arredondamento));
        return new(dentro, 0, Situacao.Oficial);
    }

    private static MesDaEmpresa Fechar(Periodo? p, List<Linha> linhas, DadosDaEmpresa e, Hipoteses h, ITabelas t)
    {
        List<Linha> vendidas = [.. linhas.Where(l => l.Grupo.Area == Area.Vendas)], compradas = [.. linhas.Where(l => l.Grupo.Area != Area.Vendas)];
        var pior = linhas.Select(l => l.Situacao).DefaultIfEmpty(Situacao.Oficial).Max();
        var m = new Memoria();
        IReadOnlyList<Fonte> metodo = [t.Norma("metodo")];
        IReadOnlyList<Fonte> LeiDe(Imposto i) => i switch
        {
            Imposto.Cbs or Imposto.Ibs => [t.Norma("lc214.47")],
            Imposto.Icms => [t.Norma("lc87.20")],
            Imposto.PisCofins when e.Regime == RegimeVendedor.LucroReal => [t.Norma("l10637"), t.Norma("l10833")],
            Imposto.PisCofins when e.Regime == RegimeVendedor.SimplesNacional => [t.Norma("lc123")],
            Imposto.Das => [t.Norma("lc123")],
            _ => metodo,
        };

        // O que se vende e se compra hoje é o que a pessoa digitou. Só o preço de depois depende de imposto.
        var (doPreco, deOnde) = p is null ? (Situacao.Informado, (IReadOnlyList<Fonte>)[t.Norma("usuario")]) : (pior, metodo);
        var vendas = m.Somar("vendas", "Vendas do mês", Parcelar(vendidas, n => vendidas[n].Preco), "nenhuma venda", doPreco, deOnde);
        var compras = m.Somar("compras", "Compras e despesas do mês", Parcelar(compradas, n => compradas[n].Preco), "nenhuma compra", doPreco, deOnde);

        var monofasicas = p?.EhTeste != false ? vendidas.Where(l => SimplesNacional.SemPisCofinsNoDas(l.Grupo.Operacao, t)).Sum(l => l.Preco) : 0;
        var (dasVendidas, dasCompradas) = (PorImposto(vendidas), PorImposto(compradas));
        var impostos = new SortedDictionary<Imposto, ImpostoDoMes>();
        foreach (var i in Enum.GetValues<Imposto>())
        {
            var (debitos, creditos) = (dasVendidas[(int)i], dasCompradas[(int)i]);
            if (debitos is null && creditos is null)
            {
                continue;
            }
            var situacao = (Situacao)Math.Max((int)(debitos?.Situacao ?? default), (int)(creditos?.Situacao ?? default));
            var mes = i == Imposto.Das ? Das(p, vendas, monofasicas, e, h, t) : new(debitos?.Soma ?? 0, creditos?.Soma ?? 0, situacao);
            impostos[i] = mes;

            var id = IdDe(i);
            if (i == Imposto.Das)
            {
                m.Registrar($"{id}.debito", "DAS do mês", monofasicas == 0 ? "o DAS de {0}" : "o DAS de {0}, sem o PIS e a Cofins sobre {1} de monofásicos",
                    monofasicas == 0 ? [Reais("vendas", vendas)] : [Reais("vendas", vendas), Reais("monofásicos", monofasicas)], mes.Debito, mes.Situacao, LeiDe(i));
            }
            else
            {
                m.Somar($"{id}.debito", $"{Nome(i)} das vendas", Parcelar(vendidas, n => debitos?.Valores[n] ?? 0), "nenhum", situacao, LeiDe(i));
                m.Somar($"{id}.credito", $"Crédito de {Nome(i)} das compras", Parcelar(compradas, n => creditos?.Valores[n] ?? 0), "nenhum", situacao, LeiDe(i));
            }
            m.Registrar($"{id}.aRecolher", $"{Nome(i)} a recolher", mes.SaldoCredor > 0 ? "{0} − {1}, e o que passa vira saldo credor" : mes.Credito == 0 ? "{0}" : "{0} − {1}",
                [Reais("débito", mes.Debito), Reais("crédito", mes.Credito)], mes.ARecolher, mes.Situacao, LeiDe(i));
        }

        var aRecolher = m.Somar("aRecolher", "Impostos a recolher", impostos.Select(x => Reais(Nome(x.Key), x.Value.ARecolher)), "nenhum imposto", pior, metodo);
        var creditosDoMes = m.Somar("creditos", "Créditos das compras", impostos.Select(x => Reais(Nome(x.Key), x.Value.Credito)), "nenhum crédito", pior, metodo);
        var saldo = m.Somar("saldoCredor", "Saldo credor", impostos.Select(x => Reais(Nome(x.Key), x.Value.SaldoCredor)), "nenhum", pior, metodo);
        var custo = m.Registrar("custo", "Compras depois do crédito", "{0} − {1}", [Reais("compras", compras), Reais("créditos", creditosDoMes)], compras - creditosDoMes, pior, metodo);
        void Custo(string id, string titulo, Area area)
        {
            List<Linha> destas = [.. compradas.Where(l => l.Grupo.Area == area)];
            var (nota, credito) = (destas.Sum(l => l.Preco), destas.Sum(l => l.Impostos.Sum(x => x.Valor)));
            m.Registrar(id, titulo, "{0} − {1}", [Reais("na nota", nota), Reais("créditos", credito)], nota - credito, pior, metodo);
        }
        Custo("compras.custo", "Mercadorias e insumos, depois do crédito", Area.Compras);
        Custo("despesas.custo", "Despesas, depois do crédito", Area.Despesas);
        ImpostoDoMes[] novos = [.. impostos.Where(i => i.Key is Imposto.Cbs or Imposto.Ibs).Select(i => i.Value)];
        if (p is { EhTeste: false } && novos.Length > 0)
        {
            // Só estes dois o banco vai separar no pagamento.
            var (cbs, ibs) = (impostos.GetValueOrDefault(Imposto.Cbs, new(0, 0, pior)), impostos.GetValueOrDefault(Imposto.Ibs, new(0, 0, pior)));
            IReadOnlyList<Fonte> split = [t.Norma("lc214.32")];
            m.Somar("split.maximo", "CBS e IBS das vendas", [Reais("CBS", cbs.Debito), Reais("IBS", ibs.Debito)], "nenhum", novos.Max(i => i.Situacao), split);
            m.Somar("split.minimo", "CBS e IBS depois do crédito", [Reais("CBS", cbs.ARecolher), Reais("IBS", ibs.ARecolher)], "nenhum", novos.Max(i => i.Situacao), split);
            m.Registrar("split.giro", "O que deixa de girar no caixa, uma vez", $"−{{0}} × ({GiroDoSplit.DiasAteOVencimento} − {e.DiasParaReceber} dias) ÷ 30", [Reais("CBS e IBS das vendas", cbs.Debito + ibs.Debito)],
                GiroDoSplit.Estimar(cbs.Debito + ibs.Debito, e.DiasParaReceber), Situacao.Interpretacao, metodo);
        }
        if (p is not null && EstoqueDeAbertura.ComDireito(e, t) is > 0 and var estoque && EstoqueDeAbertura.CaiNo(EstoqueDeAbertura.Pedido(e, h), p))
        {
            DoEstoque(m, p, impostos.GetValueOrDefault(Imposto.Cbs), estoque, e, t);
        }
        // O saldo credor não é dinheiro no mês: fica fora da sobra, com linha própria.
        var sobra = m.Registrar("sobra", "Sobra do mês", "{0} − {1} − {2}",
            [Reais("vendas", vendas), Reais("compras", compras), Reais("impostos a recolher", aRecolher)],
            vendas - compras - aRecolher, pior, metodo);
        var dasVendas = m.Somar("debitos", "Impostos das vendas", impostos.Select(x => Reais(Nome(x.Key), x.Value.Debito)), "nenhum imposto", pior, metodo);
        m.Registrar("vendaSemImpostos", "Venda sem impostos", "{0} − {1}", [Reais("vendas", vendas), Reais("impostos das vendas", dasVendas)], vendas - dasVendas, pior, metodo);
        List<Linha> semCredito = [.. compradas.Where(l => l.Impostos.Sum(x => x.Valor) == 0)];
        m.Somar("semCredito", "Compras que não dão crédito", Parcelar(semCredito, n => semCredito[n].Preco), "nenhuma", pior, metodo);
        m.Somar("clientes.credito", "Crédito que as vendas dão aos clientes", Parcelar(vendidas, n => vendidas[n].CreditoDoCliente), "nenhum cliente toma crédito", pior, metodo);
        if (e.OutrasDespesas > 0)
        {
            m.Registrar("outrasDespesas", "Pessoal, juros e outras despesas", "{0}", [Reais("outras despesas", e.OutrasDespesas)], e.OutrasDespesas, Situacao.Informado, [t.Norma("usuario")]);
            m.Registrar("antesDoIrpj", "Antes de IRPJ e CSLL", "{0} − {1}", [Reais("sobra do mês", sobra), Reais("outras despesas", e.OutrasDespesas)], sobra - e.OutrasDespesas, pior, metodo);
        }
        return new(p?.Id ?? CalculoHoje.Id, vendas, compras, impostos, custo, sobra, pior, m.Linhas);
    }

    /// <summary>São doze parcelas, e acaba: não entra na sobra nem no que se recolhe. A conta mostra o que a parcela faz com a CBS do mês.</summary>
    private static void DoEstoque(Memoria m, Periodo p, ImpostoDoMes? cbs, decimal estoque, DadosDaEmpresa e, ITabelas t)
    {
        var x = EstoqueDeAbertura.Mensal(estoque);
        // O mês do pedido é suposição até a pessoa escolher.
        var doMes = e.ApropriacaoDoEstoque is null ? Situacao.Interpretacao : Situacao.Informado;
        IReadOnlyList<Fonte> conta = [t.Norma("dec12955.estoque"), t.Norma("nt013")], uso = [t.Norma("lc214.381"), t.Norma("dec12955.estoque")];
        m.Registrar("estoque.base", "Estoque com direito, em 12 partes", "{0} ÷ 12", [Reais("estoque", estoque)], x.Base, Situacao.Oficial, conta);
        m.Registrar("estoque.pis", "PIS sobre uma parte", "{0} × {1}", [Reais("parte do estoque", x.Base), Porcento("PIS", EstoqueDeAbertura.Pis)], x.Pis, Situacao.Oficial, conta);
        m.Registrar("estoque.cofins", "Cofins sobre uma parte", "{0} × {1}", [Reais("parte do estoque", x.Base), Porcento("Cofins", EstoqueDeAbertura.Cofins)], x.Cofins, Situacao.Oficial, conta);
        m.Registrar("estoque.parcela", "Crédito do estoque de abertura, por mês", "{0} + {1}", [Reais("PIS", x.Pis), Reais("Cofins", x.Cofins)], x.Parcela, doMes, conta);

        // Antes da cobrança, a CBS é só de teste: não há o que abater.
        var antes = cbs is null || p.EhTeste ? new ImpostoDoMes(0, 0, doMes) : cbs;
        var depois = EstoqueDeAbertura.Usar(x.Parcela, antes);
        var situacao = antes.Situacao > doMes ? antes.Situacao : doMes;
        m.Registrar("estoque.abatido", "Parcela que abate a CBS das vendas", "o menor entre {0} e {1}", [Reais("parcela", x.Parcela), Reais("débito de CBS", antes.Debito)], depois.Abatido, situacao, uso);
        if (depois.NaoAbatido > 0)
        {
            m.Registrar("estoque.naoAbatido", "Não abatido neste mês", "{0} − {1}", [Reais("parcela", x.Parcela), Reais("abatido", depois.Abatido)], depois.NaoAbatido, situacao, uso);
        }
        if (depois.Abatido == 0)
        {
            return;
        }
        var (debito, credito, sobra) = (depois.Cbs.Debito, depois.Cbs.Credito, depois.Cbs.SaldoCredor);
        m.Registrar("estoque.debito", "Débito de CBS depois da parcela", "{0} − {1}", [Reais("débito de CBS", antes.Debito), Reais("parcela abatida", depois.Abatido)], debito, situacao, uso);
        m.Registrar("estoque.aRecolher", "CBS a recolher, com a parcela", sobra > 0 ? "{0} − {1}, e o que passa vira saldo credor" : "{0} − {1}",
            [Reais("débito depois da parcela", debito), Reais("crédito das compras", credito)], depois.Cbs.ARecolher, situacao, uso);
        if (sobra > 0)
        {
            m.Registrar("estoque.saldoCredor", "Saldo credor de CBS, com a parcela", "{0} − {1}", [Reais("crédito das compras", credito), Reais("débito depois da parcela", debito)], sobra, situacao, uso);
        }
    }

    /// <summary>Um imposto em uma lista de linhas: o valor de cada uma, a soma e a situação mais fraca.</summary>
    private sealed class DoImposto(int linhas)
    {
        public decimal[] Valores { get; } = new decimal[linhas];

        public decimal Soma { get; set; }

        public Situacao Situacao { get; set; }
    }

    /// <summary>Todos os impostos em uma passada só. Nulo no que nenhuma linha tem.</summary>
    private static DoImposto?[] PorImposto(List<Linha> linhas)
    {
        var impostos = new DoImposto?[Enum.GetValues<Imposto>().Length];
        for (var n = 0; n < linhas.Count; n++)
        {
            foreach (var x in linhas[n].Impostos)
            {
                var dele = impostos[(int)x.Imposto] ??= new(linhas.Count);
                dele.Valores[n] += x.Valor;
                dele.Soma += x.Valor;
                dele.Situacao = x.Situacao > dele.Situacao ? x.Situacao : dele.Situacao;
            }
        }
        return impostos;
    }

    /// <summary>
    /// Uma parcela por linha que tem valor. Passando do limite, ficam os maiores, com o empate na ordem da lista, e o resto junto.
    /// Com milhares de linhas, só as que aparecem viram parcela.
    /// </summary>
    private static Operando[] Parcelar(List<Linha> linhas, Func<int, decimal> valor)
    {
        var maiores = new List<(int Linha, decimal Valor)>(ParcelasNaConta + 1);
        var (quantas, total) = (0, 0m);
        for (var n = 0; n < linhas.Count; n++)
        {
            var v = valor(n);
            if (v == 0)
            {
                continue;
            }
            quantas++;
            total += v;
            var lugar = maiores.Count;
            while (lugar > 0 && Math.Abs(maiores[lugar - 1].Valor) < Math.Abs(v))
            {
                lugar--;
            }
            if (lugar < ParcelasNaConta)
            {
                maiores.Insert(lugar, (n, v));
                if (maiores.Count > ParcelasNaConta)
                {
                    maiores.RemoveAt(ParcelasNaConta);
                }
            }
        }
        if (quantas <= ParcelasNaConta)
        {
            return [.. maiores.OrderBy(x => x.Linha).Select(x => Reais(linhas[x.Linha].Grupo.Nome, x.Valor))];
        }
        maiores.RemoveAt(ParcelasNaConta - 1);
        return [.. maiores.Select(x => Reais(linhas[x.Linha].Grupo.Nome, x.Valor)), Reais($"outros {quantas - maiores.Count}", total - maiores.Sum(x => x.Valor))];
    }

    internal static string IdDe(Imposto i) => i.ToString() is var nome ? char.ToLowerInvariant(nome[0]) + nome[1..] : "";

    public static string Nome(Imposto i) => i switch
    {
        Imposto.DifalEFcp => "DIFAL e FCP",
        Imposto.PisCofins => "PIS e Cofins",
        Imposto.Seletivo => "Imposto Seletivo",
        _ => i.ToString().ToUpperInvariant(),
    };
}
