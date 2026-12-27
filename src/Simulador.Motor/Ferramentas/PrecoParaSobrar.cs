using static Simulador.Motor.Arredondamento;

namespace Simulador.Motor;

/// <param name="Valor">O preço da mercadoria ou do serviço: sem o IPI, o frete e o que mais a venda cobra à parte.</param>
/// <param name="Conta">A venda por esse preço, com a memória.</param>
public sealed record PrecoDoPeriodo(decimal Valor, Apuracao Conta)
{
    public string Periodo => Conta.Periodo;

    /// <summary>O que o comprador paga.</summary>
    public decimal PrecoFinal => Conta.PrecoFinal;

    public decimal Sobra => Conta.PrecoLiquido;

    public Situacao Situacao => Conta.Situacao;
}

/// <summary>Por quanto vender para sobrar o que a pessoa pediu.</summary>
public static class PrecoParaSobrar
{
    /// <summary>Vazio quando falta a resposta sobre o PIS e a Cofins, ou quando nenhum preço deixa sobrar: o imposto leva tudo. Só hoje, quando a venda não tem conta na reforma.</summary>
    public static IReadOnlyList<PrecoDoPeriodo> Calcular(decimal sobra, Operacao op, Hipoteses h, ITabelas t)
    {
        if (Comparador.FaltaDoPisCofins(op, h, t) is not null)
        {
            return [];
        }
        var aParte = op.ValorDaOperacao - op.Valor;
        var periodos = t.Periodos(h.InicioDaCobranca);
        var simples = op.Vendedor == RegimeVendedor.SimplesNacional;

        Apuracao Hoje(decimal valorDaOperacao) => CalculoHoje.Calcular(op with { Valor = valorDaOperacao - aParte }, h, t);

        var fator = simples ? DoSimples(op, periodos[0], t) : FormaFechada.FatorHoje(op, h, t) / (1 + Fracao(CalculoHoje.AliquotaDoIpi(op)));
        if (fator <= 0)
        {
            return [];
        }
        var hoje = Menor(sobra, fator, Hoje);
        List<PrecoDoPeriodo> precos = [new(hoje.Preco - aParte, hoje.Conta)];
        if (Comparador.MotivoSemConta(op, h, t) is not null)
        {
            return precos;
        }
        foreach (var p in periodos)
        {
            if (p.EhTeste)
            {
                precos.Add(precos[0] with { Conta = CalculoReforma.Calcular(sobra, op with { Valor = precos[0].Valor }, p, h, t) });
                continue;
            }
            var conta = simples
                ? Menor(sobra, DoSimples(op, p, t), preco => SimplesNacional.VendaComPrecoFinal(preco, op, p, h, t)).Conta
                : Pedida(CalculoReforma.Calcular(sobra, op, p, h with { Preco = HipoteseDePreco.RepassarTudo }, t));
            precos.Add(new(conta.PrecoFinal - aParte, conta));
        }
        return precos;
    }

    // A soma da repartição, e não a alíquota efetiva: na faixa do teto do ISS, os percentuais da lei não fecham 100%.
    private static decimal DoSimples(Operacao op, Periodo p, ITabelas t) =>
        1 / (1 - Fracao(SimplesNacional.Calcular(op.Simples!, p, t).Percentuais.Values.Sum()));

    /// <summary>
    /// A fórmula de uma vez só erra por centavos, porque cada imposto arredonda sozinho. Ela dá o ponto de partida:
    /// daí para baixo, o bastante para nenhum arredondamento alcançar, e depois de um em um centavo.
    /// </summary>
    private static (decimal Preco, Apuracao Conta) Menor(decimal sobra, decimal fator, Func<decimal, Apuracao> vender)
    {
        const decimal folga = 0.05m;
        var preco = Math.Max(0.01m, decimal.Round((sobra - folga) * fator, 2) - 0.01m);
        while (true)
        {
            var conta = vender(preco);
            if (conta.PrecoLiquido >= sobra)
            {
                return (preco, conta);
            }
            preco += 0.01m;
        }
    }

    private static Apuracao Pedida(Apuracao a) =>
        a with { Memoria = [.. a.Memoria.Select(l => l.Id == "precoLiquido" ? l with { Formula = "o que você quer que sobre" } : l)] };
}
