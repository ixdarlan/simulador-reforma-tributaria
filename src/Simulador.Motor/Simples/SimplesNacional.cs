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
        decimal Sobra(Periodo periodo) => 1 - Fracao(Efetiva(t.Simples(Dados(op).Anexo, periodo), Dados(op).Receita12Meses));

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
        foreach (var (tributo, percentual) in das.Percentuais)
        {
            conta.Cobrar(tributo, tributo.ToString().ToLowerInvariant(), Nome(tributo), "{0} × {1}", preco, percentual, Situacao.Oficial, tabela.Fontes);
        }
        conta.Memoria.Registrar("precoLiquido", "Preço líquido", "{0} − {1}", [Reais("preço", preco), Reais("DAS desta venda", das.Total)],
            preco - das.Total, Situacao.Oficial, [t.Norma("metodo")]);
        conta.Memoria.Registrar("precoFinal", "Preço final", "{0}", [Reais("preço", preco)], preco, Situacao.Oficial, [t.Norma("metodo")]);
        return conta.Fechar(id, preco - das.Total, preco);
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
