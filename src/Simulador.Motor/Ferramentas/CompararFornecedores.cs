using static Simulador.Motor.Operando;

namespace Simulador.Motor;

/// <param name="PrecoNaNota">Com todos os impostos dentro. O mesmo em todos os períodos.</param>
/// <param name="PorForaDoDas">Só para quem é do Simples: paga CBS e IBS pelo regime comum (LC 214, art. 41, § 3º).</param>
public sealed record Proposta(string Nome, RegimeVendedor Regime, decimal PrecoNaNota, decimal Icms, DadosDoSimples? Simples = null, bool PorForaDoDas = false);

/// <param name="PrecoQueEmpata">O preço na nota em que esta proposta custaria o mesmo que a mais barata.</param>
public sealed record CustoDaProposta(
    string Periodo,
    Proposta Proposta,
    decimal Credito,
    decimal Custo,
    decimal PrecoQueEmpata,
    Situacao Situacao,
    IReadOnlyList<LinhaDeMemoria> Memoria);

/// <summary>Períodos seguidos em que as mesmas propostas saem mais baratas.</summary>
/// <param name="Propostas">Mais de uma quando empatam.</param>
public sealed record TrechoDoMaisBarato(string De, string Ate, IReadOnlyList<string> Propostas);

/// <summary>De quem sai mais barato comprar, depois do crédito.</summary>
public static class CompararFornecedores
{
    public const int Minimo = 2;
    public const int Maximo = 4;

    /// <summary>Quem sai mais barato ao longo dos períodos. Cada trecho depois do primeiro é uma virada.</summary>
    public static IReadOnlyList<TrechoDoMaisBarato> MaisBaratas(IReadOnlyList<CustoDaProposta> custos)
    {
        List<TrechoDoMaisBarato> trechos = [];
        foreach (var periodo in custos.GroupBy(c => c.Periodo))
        {
            var menor = periodo.Min(c => c.Custo);
            string[] quais = [.. periodo.Where(c => c.Custo == menor).Select(c => c.Proposta.Nome)];
            if (trechos.Count > 0 && trechos[^1].Propostas.SequenceEqual(quais))
            {
                trechos[^1] = trechos[^1] with { Ate = periodo.Key };
            }
            else
            {
                trechos.Add(new(periodo.Key, periodo.Key, quais));
            }
        }
        return trechos;
    }

    /// <summary>A resposta que falta sobre o PIS e a Cofins numa das propostas. Sem ela não há número, nem o de hoje.</summary>
    public static string? Falta(Operacao modelo, IReadOnlyList<Proposta> propostas, Hipoteses h, ITabelas t)
    {
        var revendido = Revendido(modelo, t);
        return propostas.Select(p => Comparador.FaltaDoPisCofins(VendaDe(revendido, p), h, t)).FirstOrDefault(f => f is not null);
    }

    /// <summary>O crédito que a conta mostra como zero e que quem compra pode ter. Vazio quando não há.</summary>
    public static string CreditoQueFalta(Operacao modelo, IReadOnlyList<Proposta> propostas, Hipoteses h, ITabelas t)
    {
        var revendido = Revendido(modelo, t);
        return propostas.SelectMany(p => Comparador.AvisosDaEmpresa(VendaDe(revendido, p), h, t))
            .FirstOrDefault(a => a.Codigo == Comparador.CodigoDoCreditoDoAtacado)?.Texto ?? "";
    }

    // Quem fornece revende. Fora das bebidas, a revenda do monofásico é zero no atacado e no varejo: não há o que perguntar.
    private static Operacao Revendido(Operacao modelo, ITabelas t) => modelo with
    {
        Papel = PapelDoVendedor.Revende,
        Revenda = modelo.Revenda ?? (t.RegraDoPisCofins(modelo.Produto)?.Tipo is { } tipo && tipo != PisCofinsDeHoje.Bebidas ? TipoDeRevenda.Varejo : null),
    };

    private static Operacao VendaDe(Operacao revendido, Proposta p) => revendido with
    {
        Valor = p.PrecoNaNota,
        Frete = 0,
        Seguro = 0,
        Outras = 0,
        Desconto = 0,
        Vendedor = p.Regime,
        Hoje = revendido.Hoje with { Icms = p.Icms },
        Simples = p.Simples,
    };

    /// <summary>
    /// O modelo diz quem compra, o quê e para quê. Cada proposta é uma revenda por aquele preço: o IPI, o Seletivo e o frete
    /// que o fornecedor tenha pago já estão nele.
    /// </summary>
    /// <remarks>Vazio quando falta a resposta sobre o PIS e a Cofins: ver <see cref="Falta"/>.</remarks>
    public static IReadOnlyList<CustoDaProposta> Calcular(Operacao modelo, IReadOnlyList<Proposta> propostas, Hipoteses h, ITabelas t)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(propostas.Count, Minimo);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(propostas.Count, Maximo);

        if (Falta(modelo, propostas, h, t) is not null)
        {
            return [];
        }
        var revendido = Revendido(modelo, t);
        Operacao Venda(Proposta p) => VendaDe(revendido, p);

        var hoje = propostas.Select(p => (p, Conta: CalculoHoje.Calcular(Venda(p), h, t)));
        List<CustoDaProposta> custos = [.. DoPeriodo(hoje, true)];
        if (Comparador.MotivoSemConta(revendido, h, t) is null)
        {
            foreach (var periodo in t.Periodos(h.InicioDaCobranca))
            {
                custos.AddRange(DoPeriodo(propostas.Select(p => (p, Conta: p is { PorForaDoDas: true, Regime: RegimeVendedor.SimplesNacional } && !periodo.EhTeste
                    ? SimplesForaDoDas.Venda(p.PrecoNaNota, Venda(p), periodo, h, t)
                    : CalculoReforma.CalcularComPrecoFinal(p.PrecoNaNota, Venda(p), periodo, h with { Preco = HipoteseDePreco.SegurarPreco }, t))), periodo.EhTeste));
            }
        }
        return custos;

        IEnumerable<CustoDaProposta> DoPeriodo(IEnumerable<(Proposta Proposta, Apuracao Conta)> contas, bool sistemaDeHoje)
        {
            // O preço é o combinado, e não o que a conta de trás para a frente conseguiu fechar.
            var linhas = contas.Select(c => (c.Proposta, c.Conta, Custo: CreditosDoComprador.Calcular(c.Conta with { PrecoFinal = c.Proposta.PrecoNaNota }, sistemaDeHoje, Venda(c.Proposta), t))).ToList();
            var menor = linhas.Min(l => l.Custo.Custo);
            foreach (var (proposta, conta, custo) in linhas)
            {
                var m = new Memoria();
                if (custo.Memoria.Count == 0)
                {
                    m.Somar("creditos", "Créditos de quem compra", [], "quem compra não toma crédito", Situacao.Oficial, [t.Norma("metodo")]);
                    m.Registrar("custo", "Custo de quem compra", "{0}", [Reais("preço na nota", custo.PrecoPago)], custo.Custo, conta.Situacao, [t.Norma("metodo")]);
                }
                var empate = m.Registrar("empate", "Preço que empata", "{0} × {1} ÷ {2}",
                    [Reais("preço na nota", custo.PrecoPago), Reais("menor custo", menor), Reais("custo desta proposta", custo.Custo)],
                    custo.Custo == 0 ? custo.PrecoPago : Arredondamento.Dinheiro(custo.PrecoPago * menor / custo.Custo, h.Arredondamento), conta.Situacao, [t.Norma("metodo")]);
                yield return new(conta.Periodo, proposta, custo.Creditos, custo.Custo, empate, conta.Situacao, [.. conta.Memoria, .. custo.Memoria, .. m.Linhas]);
            }
        }
    }
}
