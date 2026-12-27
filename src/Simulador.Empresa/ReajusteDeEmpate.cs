using Simulador.Motor;

namespace Simulador.Empresa;

/// <param name="Vendas">As vendas do mês que deixam a sobra igual à de hoje.</param>
/// <param name="Porcentagem">Contra as vendas de hoje, com duas casas.</param>
public sealed record ReajusteDeEmpate(string Periodo, decimal Vendas, decimal Porcentagem)
{
    /// <summary>Nesse volume de vendas, algum tributo fica com crédito sobrando.</summary>
    public bool ComSaldo { get; init; }
}

public static class Reajuste
{
    /// <summary>O que a importação põe depois do nome quando divide um produto em dois. O produto continua o mesmo.</summary>
    public const string ParaEmpresas = ", para empresas", DoSimples = ", do Simples";

    /// <summary>Um reajuste só para a empresa inteira. Vazio sem venda, ou quando não há hoje venda sem impostos de onde partir.</summary>
    public static IReadOnlyList<ReajusteDeEmpate> Empate(DadosDaEmpresa e, Hipoteses h, ITabelas t) =>
        Empate(e, CalculoDaEmpresa.Calcular(e, h with { Preco = HipoteseDePreco.RepassarTudo }, t), h);

    /// <param name="r">A conta já feita, repassando tudo.</param>
    internal static IReadOnlyList<ReajusteDeEmpate> Empate(DadosDaEmpresa e, ResultadoDaEmpresa r, Hipoteses h)
    {
        var idsDasVendas = e.Grupos.Where(g => g.Area == Area.Vendas).Select(g => g.Id).ToHashSet();
        var vendas = r.Grupos.Where(g => idsDasVendas.Contains(g.Grupo)).ToLookup(g => g.Periodo);
        if (vendas[CalculoHoje.Id].Sum(g => g.Fica) <= 0)
        {
            return [];
        }
        // O imposto é proporcional ao preço: multiplicar todas as vendas pelo mesmo tanto multiplica o débito delas.
        return [.. r.Periodos.Select(m =>
        {
            var fator = Fator(m.Vendas, m.Compras, m.Impostos.Values, r.Hoje.Sobra);
            var total = Arredondamento.Dinheiro(m.Vendas * fator, h.Arredondamento);
            return new ReajusteDeEmpate(m.Periodo, total, decimal.Round((total / r.Hoje.Vendas - 1) * 100, 2))
            {
                // Menos de um centavo é arredondamento, e não saldo.
                ComSaldo = m.Impostos.Values.Any(i => i.Credito - fator * i.Debito >= 0.01m),
            };
        })];
    }

    /// <summary>
    /// Por quanto multiplicar as vendas para o dinheiro do mês ser o alvo: fator × vendas − compras − o que se recolhe.
    /// Cada tributo abate só o seu, e o que ainda tem crédito sobrando não se recolhe: o saldo credor não é dinheiro.
    /// É método do programa, não regra da lei.
    /// </summary>
    public static decimal Fator(decimal vendas, decimal compras, IEnumerable<ImpostoDoMes> impostos, decimal alvo)
    {
        var (entra, sai) = (vendas, alvo + compras);
        var fator = sai / entra;
        // Na ordem em que o débito passa do crédito: daí em diante, o tributo é recolhido e o fator sobe.
        foreach (var i in impostos.Where(x => x.Debito > 0).OrderBy(x => x.Credito / x.Debito))
        {
            if (fator * i.Debito <= i.Credito)
            {
                break;
            }
            (entra, sai) = (entra - i.Debito, sai - i.Credito);
            fator = sai / entra;
        }
        return fator;
    }

    /// <summary>
    /// O preço de um produto que deixa sobrar dele o mesmo que hoje, com o custo novo. O mesmo nome liga a venda à compra.
    /// Se o produto é vendido em mais de uma linha, cada uma leva a parte dela no custo.
    /// Nulo quando o produto não está nas duas listas.
    /// </summary>
    public static IReadOnlyList<PrecoDoPeriodo>? PrecoQueMantemASobra(DadosDaEmpresa e, string grupo, Hipoteses h, ITabelas t)
    {
        var venda = e.Grupos.SingleOrDefault(g => g.Id == grupo && g.Area == Area.Vendas);
        if (venda is null)
        {
            return null;
        }
        Grupo[] compras = [.. e.Grupos.Where(g => g.Area == Area.Compras && MesmoProduto(g, venda))];
        if (compras.Length == 0)
        {
            return null;
        }
        h = h with { Preco = HipoteseDePreco.RepassarTudo };
        var r = CalculoDaEmpresa.Calcular(e with { Grupos = [venda, .. compras] }, h, t);
        if (r.ForaDaConta.Count > 0)
        {
            return null;
        }
        var fica = r.Grupos.Where(g => g.Grupo == venda.Id).ToDictionary(g => g.Periodo, g => g.Fica);
        var custo = r.Grupos.Where(g => g.Grupo != venda.Id).ToLookup(g => g.Periodo, g => g.Fica);
        var parte = venda.Operacao.Valor / e.Grupos.Where(g => g.Area == Area.Vendas && MesmoProduto(g, venda)).Sum(g => g.Operacao.Valor);
        var sobraDeHoje = fica[CalculoHoje.Id] - custo[CalculoHoje.Id].Sum() * parte;
        var operacao = venda.Operacao with { Vendedor = e.Regime, Simples = e.Simples };
        List<PrecoDoPeriodo> precos = [];
        foreach (var p in t.Periodos(h.InicioDaCobranca))
        {
            var alvo = sobraDeHoje + custo[p.Id].Sum() * parte;
            var conta = CalculoReforma.Calcular(alvo, operacao, p, h, t);
            precos.Add(new(conta.PrecoFinal - (operacao.ValorDaOperacao - operacao.Valor), conta));
        }
        return precos;
    }

    /// <summary>O mesmo, de todos os produtos de uma vez e em um período só. Fica de fora quem não está nas duas listas.</summary>
    /// <param name="r">A conta já feita, repassando tudo.</param>
    internal static IReadOnlyDictionary<string, decimal> PrecosQueMantemASobra(DadosDaEmpresa e, ResultadoDaEmpresa r, string periodo, Hipoteses h, ITabelas t)
    {
        var precos = new Dictionary<string, decimal>();
        if (e is { Regime: RegimeVendedor.SimplesNacional, PorForaDoDas: true })
        {
            // Por fora, o preço sai de outra conta.
            return precos;
        }
        h = h with { Preco = HipoteseDePreco.RepassarTudo };
        var p = t.Periodos(h.InicioDaCobranca).First(x => x.Id == periodo);
        var hoje = r.Grupos.Where(g => g.Periodo == CalculoHoje.Id).ToDictionary(g => g.Grupo, g => g.Fica);
        var agora = r.Grupos.Where(g => g.Periodo == periodo).ToDictionary(g => g.Grupo, g => g.Fica);
        var comConta = e.Grupos.Where(g => hoje.ContainsKey(g.Id)).ToList();
        var compras = comConta.Where(g => g.Area == Area.Compras).ToLookup(NomeDoProduto);
        var vendido = comConta.Where(g => g.Area == Area.Vendas).GroupBy(NomeDoProduto).ToDictionary(g => g.Key, g => g.Sum(x => x.Operacao.Valor));
        foreach (var venda in comConta.Where(g => g.Area == Area.Vendas))
        {
            var dele = compras[NomeDoProduto(venda)].ToList();
            if (dele.Count > 0)
            {
                var parte = venda.Operacao.Valor / vendido[NomeDoProduto(venda)];
                var alvo = hoje[venda.Id] + dele.Sum(c => agora[c.Id] - hoje[c.Id]) * parte;
                precos[venda.Id] = CalculoReforma.Calcular(alvo, venda.Operacao with { Vendedor = e.Regime, Simples = e.Simples }, p, h, t).PrecoFinal;
            }
        }
        return precos;
    }

    private static string NomeDoProduto(Grupo g)
    {
        var nome = g.Nome.Trim();
        foreach (var fim in (string[])[ParaEmpresas, DoSimples])
        {
            nome = nome.EndsWith(fim, StringComparison.OrdinalIgnoreCase) ? nome[..^fim.Length] : nome;
        }
        return nome.ToUpperInvariant();
    }

    private static bool MesmoProduto(Grupo a, Grupo b) =>
        NomeDoProduto(a) == NomeDoProduto(b);
}
