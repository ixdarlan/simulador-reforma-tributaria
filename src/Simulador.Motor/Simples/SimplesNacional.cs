using static Simulador.Motor.Arredondamento;
using static Simulador.Motor.Operando;

namespace Simulador.Motor;

/// <summary>O DAS de uma receita. A faixa vai de 1 a 6; os percentuais são sobre a receita.</summary>
public sealed record Das(
    int Faixa,
    decimal Efetiva,
    IReadOnlyDictionary<Tributo, decimal> Percentuais,
    IReadOnlyDictionary<Tributo, decimal> Valores,
    decimal Total);

public static class SimplesNacional
{
    /// <summary>Acima disto, em 12 meses, ICMS, ISS e IBS saem do DAS.</summary>
    public const decimal Sublimite = 3_600_000m;

    /// <summary>(receita × nominal − parcela a deduzir) ÷ receita, em porcentagem e sem arredondar.</summary>
    public static decimal Efetiva(TabelaDoSimples tabela, decimal receita12Meses)
    {
        var faixa = tabela.Faixas[Faixa(tabela, receita12Meses)];
        return receita12Meses == 0
            ? faixa.Nominal
            : (receita12Meses * Fracao(faixa.Nominal) - faixa.Deduzir) / receita12Meses * 100;
    }

    /// <summary>
    /// No monofásico, o PIS e a Cofins saem do DAS (LC 123, art. 18, § 4º-A, I). Na revenda, porque quem fabrica ou importa já os
    /// recolheu; em bebidas, só no varejo (Lei 13.097, art. 28). Quem fabrica ou importa os paga à parte, quando há conta a fazer.
    /// Vale enquanto o monofásico existe.
    /// </summary>
    public static bool SemPisCofinsNoDas(Operacao op, ITabelas t) => op.Papel == PapelDoVendedor.Revende
        ? op.Vendedor == RegimeVendedor.SimplesNacional && Monofasico(op, t) is { } tipo
            && (tipo != PisCofinsDeHoje.Bebidas || op.Revenda == TipoDeRevenda.Varejo)
        : PagaPisCofinsAParte(op, t);

    /// <summary>Quem fabrica ou importa monofásico paga o PIS e a Cofins fora do DAS, pelas alíquotas do produto.</summary>
    public static bool PagaPisCofinsAParte(Operacao op, ITabelas t) => AParte(op, t) is not null;

    /// <summary>O tipo de monofásico do produto. Nulo fora deles, ou quando o código pede confirmação e ela não veio.</summary>
    internal static string? Monofasico(Operacao op, ITabelas t) =>
        op.Tipo == TipoOperacao.Mercadoria && t.RegraDoPisCofins(op.Produto) is { Tipo: { } tipo } regra
        && (!regra.Confirmar || op.Hoje.RegraDoPisCofins == regra.Id)
            ? tipo
            : null;

    // Nulo quando não há conta: na revenda, em bebidas, que estão em aberto, e enquanto falta uma resposta.
    private static PisCofinsDeHoje? AParte(Operacao op, ITabelas t) =>
        op.Vendedor == RegimeVendedor.SimplesNacional && op.Papel != PapelDoVendedor.Revende
        && Monofasico(op, t) is { } tipo && tipo != PisCofinsDeHoje.Bebidas
        && PisCofinsDeHoje.Monofasico(op, t.RegraDoPisCofins(op.Produto)!, t, null) is { Pendencia: null } usado ? usado : null;

    /// <summary>Quanto do preço esta venda paga no período, em porcentagem: a repartição do DAS e o que vai à parte.</summary>
    internal static decimal NoDas(Operacao op, Periodo p, ITabelas t)
    {
        // Nos períodos de teste as leis monofásicas ainda valem.
        var sai = p.EhTeste && SemPisCofinsNoDas(op, t);
        var aParte = p.EhTeste && AParte(op, t) is { } pago ? pago.Pis.Valor + pago.Cofins.Valor : 0;
        return aParte + Calcular(Dados(op), p, t).Percentuais.Where(x => !(sai && x.Key is Tributo.Pis or Tributo.Cofins)).Sum(x => x.Value);
    }

    public static Das Calcular(DadosDoSimples dados, Periodo p, ITabelas t, MidpointRounding modo = MidpointRounding.ToEven) =>
        Calcular(dados, dados.ReceitaDoMes, t.Simples(dados.Anexo, p), modo);

    /// <summary>
    /// Quanto da receita precisa ser compra com crédito para valer a pena pagar CBS e IBS por fora do DAS.
    /// Tudo em porcentagem da receita.
    /// </summary>
    public static decimal ComprasParaEmpatar(decimal cbsIbsNoDas, decimal icmsOuIssNoDas, decimal cbsIbsPorFora)
    {
        var t = Fracao(cbsIbsPorFora);
        return ((1 - Fracao(icmsOuIssNoDas)) / (1 + t) - Fracao(cbsIbsNoDas) / t) * 100;
    }

    /// <summary>O ponto de empate de uma empresa, em um período em que CBS e IBS já são cobrados.</summary>
    public static decimal ComprasParaEmpatar(DadosDoSimples dados, Periodo p, Hipoteses h, ITabelas t)
    {
        var das = Calcular(dados, p, t, h.Arredondamento).Percentuais;
        decimal Soma(params Tributo[] tributos) => tributos.Sum(x => das.GetValueOrDefault(x));
        var fora = t.Aliquotas(p, h);
        return ComprasParaEmpatar(Soma(Tributo.Cbs, Tributo.IbsDoDas), Soma(Tributo.Icms, Tributo.Iss),
            fora.Cbs.Valor + fora.IbsEstado.Valor + fora.IbsMunicipio.Valor);
    }

    /// <summary>O mesmo empate, com as compras medidas pelo valor da nota, que é o número que a empresa conhece.</summary>
    public static decimal ComprasNaNotaParaEmpatar(DadosDoSimples dados, Periodo p, Hipoteses h, ITabelas t, decimal icmsDasCompras)
    {
        var compra = new Operacao
        {
            Tipo = TipoOperacao.Mercadoria,
            Valor = 1,
            Vendedor = RegimeVendedor.LucroReal,
            Comprador = TipoComprador.SimplesNacional,
            Origem = "",
            Destino = "",
            Hoje = new() { Icms = icmsDasCompras },
        };
        return ComprasParaEmpatar(dados, p, h, t) * FormaFechada.FatorReforma(compra, p, h, t);
    }

    internal static Apuracao VendaHoje(Operacao op, Hipoteses h, ITabelas t) =>
        Dividir(CalculoHoje.Id, op.ValorDaOperacao, op, t.Periodos(h.InicioDaCobranca)[0], h, t);

    /// <summary>A alíquota efetiva quase não muda na reforma; por isso o preço também não. Muda a divisão.</summary>
    internal static Apuracao Venda(decimal liquido, Operacao op, Periodo p, Hipoteses h, ITabelas t)
    {
        if (p.EhTeste)
        {
            return VendaHoje(op, h, t) with { Periodo = p.Id };
        }
        decimal Sobra(Periodo periodo) => 1 - Fracao(periodo.EhTeste && SemPisCofinsNoDas(op, t)
            ? NoDas(op, periodo, t)
            : Efetiva(t.Simples(Dados(op).Anexo, periodo), Dados(op).Receita12Meses));

        // Partindo do preço de hoje, o arredondamento do DAS não vaza para o preço.
        var hoje = VendaHoje(op, h, t);
        var preco = liquido == hoje.PrecoLiquido
            ? hoje.PrecoFinal * Sobra(t.Periodos(h.InicioDaCobranca)[0]) / Sobra(p)
            : liquido / Sobra(p);
        return Dividir(p.Id, Dinheiro(preco, h.Arredondamento), op, p, h, t);
    }

    internal static Apuracao VendaComPrecoFinal(decimal precoFinal, Operacao op, Periodo p, Hipoteses h, ITabelas t) =>
        Dividir(p.Id, precoFinal, op, p, h, t);

    private static DadosDoSimples Dados(Operacao op) =>
        op.Simples ?? throw new ArgumentException("Faltam os dados do Simples Nacional.", nameof(op));

    private static Apuracao Dividir(string id, decimal preco, Operacao op, Periodo p, Hipoteses h, ITabelas t)
    {
        var dados = Dados(op);
        var tabela = t.Simples(dados.Anexo, p);
        var das = Calcular(dados, preco, tabela, h.Arredondamento);
        var faixa = tabela.Faixas[das.Faixa - 1];
        var conta = new Conta(h.Arredondamento);

        if (id == CalculoHoje.Id)
        {
            CalculoHoje.RegistrarOperacao(op, conta.Memoria, t);
        }
        conta.Memoria.Registrar("efetiva", "Alíquota efetiva do Simples",
            dados.Receita12Meses == 0 ? "a nominal da 1ª faixa" : "({0} × {1} − {2}) ÷ {0}",
            [Reais("receita de 12 meses", dados.Receita12Meses), Porcento("nominal", faixa.Nominal), Reais("parcela a deduzir", faixa.Deduzir)],
            Aliquota(das.Efetiva, h.Arredondamento), Situacao.Oficial, tabela.Fontes, Porcentagem);
        var semPisCofins = p.EhTeste && SemPisCofinsNoDas(op, t);
        var aParte = p.EhTeste ? AParte(op, t) : null;
        var total = 0m;
        foreach (var (tributo, percentual) in das.Percentuais)
        {
            var monofasico = tributo == Tributo.Pis ? aParte?.Pis : tributo == Tributo.Cofins ? aParte?.Cofins : null;
            total += monofasico is not null
                ? conta.Cobrar(tributo, Nome(tributo), "{0} × {1}: à parte, fora do DAS", preco, monofasico.Valor, Situacao.Interpretacao, monofasico.Fontes)
                : semPisCofins && tributo is Tributo.Pis or Tributo.Cofins
                ? conta.Cobrar(tributo, Nome(tributo), "{0} × {1}: fora do DAS na revenda de monofásico", preco, 0, Situacao.Oficial, [t.Norma("lc123")])
                : conta.Cobrar(tributo, Nome(tributo), "{0} × {1}", preco, percentual, Situacao.Oficial, tabela.Fontes);
        }
        conta.Memoria.Registrar("precoLiquido", "Preço líquido", "{0} − {1}", [Reais("preço", preco), Reais(aParte is null ? "DAS desta venda" : "DAS e PIS e Cofins à parte", total)],
            preco - total, Situacao.Oficial, [t.Norma("metodo")]);
        conta.Memoria.Registrar("precoFinal", "Preço final", "{0}", [Reais("preço", preco)], preco, Situacao.Oficial, [t.Norma("metodo")]);
        return conta.Fechar(id, preco - total, preco, t.Norma("metodo"));
    }

    private static string Nome(Tributo tributo) => tributo switch
    {
        Tributo.IbsDoDas => "IBS",
        Tributo.Cpp => "Contribuição previdenciária (CPP)",
        Tributo.Cofins => "Cofins",
        _ => tributo.ToString().ToUpperInvariant(),
    };

    private static int Faixa(TabelaDoSimples tabela, decimal receita12Meses)
    {
        for (var i = 0; i < tabela.Faixas.Count; i++)
        {
            if (receita12Meses <= tabela.Faixas[i].Ate)
            {
                return i;
            }
        }
        throw new ArgumentOutOfRangeException(nameof(receita12Meses), "Receita acima do limite do Simples.");
    }

    private static Das Calcular(DadosDoSimples dados, decimal receita, TabelaDoSimples tabela, MidpointRounding modo)
    {
        var i = Faixa(tabela, dados.Receita12Meses);
        var efetiva = Efetiva(tabela, dados.Receita12Meses);
        var percentuais = tabela.Faixas[i].Reparticao.ToDictionary(r => r.Key, r => efetiva * Fracao(r.Value));

        // Quando o ISS passa do teto, o excesso vai para os outros tributos, nos percentuais da lei.
        if (i == 4 && tabela.TetoDoIss is { } teto && tabela.AcimaDoTeto is { } acima
            && percentuais.GetValueOrDefault(Tributo.Iss) > teto)
        {
            percentuais = acima.ToDictionary(r => r.Key, r => (efetiva - teto) * Fracao(r.Value));
            percentuais[Tributo.Iss] = teto;
        }
        var valores = percentuais.ToDictionary(p => p.Key, p => Dinheiro(receita * Fracao(p.Value), modo));
        return new Das(i + 1, efetiva, percentuais, valores, valores.Values.Sum());
    }
}
