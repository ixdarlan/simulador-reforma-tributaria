using static Simulador.Motor.Arredondamento;
using static Simulador.Motor.Operando;

namespace Simulador.Motor;

/// <summary>As compras que dão crédito, pelo valor da nota e com o ICMS delas.</summary>
public sealed record ComprasDoMes(decimal ValorNasNotas, decimal Icms);

/// <param name="NoDas">A parte de CBS e IBS dentro do DAS do mês.</param>
/// <param name="PorFora">Débito menos crédito.</param>
/// <param name="Diferenca">Quanto a mais se paga por fora. Negativa quando sair do DAS é melhor.</param>
/// <param name="EmpateNaNota">Compras com crédito que empatam, em porcentagem da receita e pelo valor da nota.</param>
/// <param name="CreditoDosClientes">O crédito a mais que os clientes teriam, se todos fossem empresa que toma crédito.</param>
public sealed record DentroEFora(
    string Periodo,
    decimal NoDas,
    decimal Debito,
    decimal Credito,
    decimal PorFora,
    decimal Diferenca,
    decimal EmpateNaNota,
    decimal CreditoDosClientes,
    Situacao Situacao,
    IReadOnlyList<LinhaDeMemoria> Memoria);

/// <summary>Quem é do Simples pode pagar CBS e IBS pelo regime comum, e continuar no DAS com o resto.</summary>
public static class SimplesForaDoDas
{
    /// <summary>Vazio acima do sublimite: ali o ICMS e o ISS já saem do DAS. A conta usa a alíquota cheia.</summary>
    public static IReadOnlyList<DentroEFora> Calcular(DadosDoSimples dados, IReadOnlyList<ComprasDoMes> compras, Hipoteses h, ITabelas t)
    {
        if (dados.Receita12Meses > SimplesNacional.Sublimite)
        {
            return [];
        }
        var venda = Modelo(RegimeVendedor.SimplesNacional, 0) with { Simples = dados };
        return [.. t.Periodos(h.InicioDaCobranca).Where(p => !p.EhTeste).Select(p => DoPeriodo(p, venda, dados, compras, h with { Preco = HipoteseDePreco.SegurarPreco }, t))];
    }

    private static DentroEFora DoPeriodo(Periodo p, Operacao venda, DadosDoSimples dados, IReadOnlyList<ComprasDoMes> compras, Hipoteses h, ITabelas t)
    {
        var m = new Memoria();
        IReadOnlyList<Fonte> metodo = [t.Norma("metodo")];
        IReadOnlyList<Fonte> lei = [t.Norma("lc214.47")];

        var das = SimplesNacional.Calcular(dados, p, t, h.Arredondamento).Valores;
        var noDas = m.Somar("noDas", "CBS e IBS dentro do DAS", [Reais("CBS", das.GetValueOrDefault(Tributo.Cbs)), Reais("IBS", das.GetValueOrDefault(Tributo.IbsDoDas))],
            "nenhum", Situacao.Oficial, t.Simples(dados.Anexo, p).Fontes);

        var porFora = Novos(dados.ReceitaDoMes, venda, p, h, t);
        // O que sai da base ainda não está escrito: é o ponto A16.
        var situacao = porFora.Situacao > Situacao.Interpretacao ? porFora.Situacao : Situacao.Interpretacao;
        var debito = m.Somar("debito", "CBS e IBS das vendas, por fora", Partes(porFora), "nenhum", situacao, FontesDe(porFora));

        var notas = compras.Where(c => c.ValorNasNotas > 0)
            .Select(c => (Compra: c, Conta: CalculoReforma.CalcularComPrecoFinal(c.ValorNasNotas, Modelo(RegimeVendedor.LucroReal, c.Icms), p, h, t))).ToList();
        var credito = m.Somar("credito", "Crédito das compras",
            notas.Select((n, i) => Reais($"compra {i + 1}", n.Conta.Valor(Tributo.Cbs) + n.Conta.Ibs)),
            "nenhuma compra com crédito", notas.Select(n => n.Conta.Situacao).DefaultIfEmpty(Situacao.Oficial).Max(), lei);

        var fora = m.Registrar("porFora", "CBS e IBS a pagar por fora", "{0} − {1}", [Reais("débito", debito), Reais("crédito", credito)], debito - credito, m.Situacao, lei);
        var diferenca = m.Registrar("diferenca", "Por fora menos dentro", "{0} − {1}", [Reais("por fora", fora), Reais("no DAS", noDas)], fora - noDas, m.Situacao, metodo);

        // Cada compra com o seu ICMS: vale a proporção delas. Sem compra nenhuma, a alíquota informada.
        var peso = notas.Sum(n => n.Compra.ValorNasNotas);
        var icms = compras.Count == 0 ? 0 : compras[0].Icms;
        var naNota = peso == 0 ? FatorDaCompra(icms) : peso / notas.Sum(n => n.Compra.ValorNasNotas / FatorDaCompra(n.Compra.Icms));
        var semImposto = SimplesNacional.ComprasParaEmpatar(dados, p, h, t);
        var empate = semImposto * naNota;
        m.Registrar("empate", "Compras com crédito que empatam", "{0} × {1}",
            [Porcento("compras sem imposto, sobre a receita", decimal.Round(semImposto, 2)), Porcento("preço da nota sobre o preço sem imposto", decimal.Round(naNota * 100, 2))],
            decimal.Round(empate, 1), m.Situacao, metodo, Porcentagem);
        var clientes = m.Registrar("creditoDosClientes", "Crédito a mais dos clientes", "{0} − {1}", [Reais("CBS e IBS por fora", debito), Reais("CBS e IBS no DAS", noDas)], debito - noDas, situacao, lei);
        return new(p.Id, noDas, debito, credito, fora, diferenca, empate, clientes, m.Situacao, m.Linhas);

        decimal FatorDaCompra(decimal aliquota) => FormaFechada.FatorReforma(Modelo(RegimeVendedor.LucroReal, aliquota), p, h, t);
    }

    /// <summary>Uma venda por preço fixo: o DAS sem a parte de CBS e IBS, e os dois calculados pelo regime comum.</summary>
    public static Apuracao Venda(decimal precoFinal, Operacao op, Periodo p, Hipoteses h, ITabelas t)
    {
        var das = SimplesNacional.VendaComPrecoFinal(precoFinal, op, p, h, t);
        var novos = Novos(precoFinal, op, p, h, t);
        Dictionary<Tributo, decimal> tributos = das.Tributos.Where(x => !EhNovo(x.Key)).Concat(novos.Tributos.Where(x => EhNovo(x.Key))).ToDictionary();
        Dictionary<Tributo, Situacao> situacoes = das.Situacoes.Where(x => !EhNovo(x.Key)).Concat(novos.Situacoes.Where(x => EhNovo(x.Key))).ToDictionary();
        var liquido = precoFinal - tributos.Values.Sum();
        var m = new Memoria();
        IReadOnlyList<Fonte> metodo = [t.Norma("metodo")];
        var situacao = novos.Situacao > Situacao.Interpretacao ? novos.Situacao : Situacao.Interpretacao;
        m.Registrar("precoLiquido", "Preço líquido", "{0} − {1}", [Reais("preço", precoFinal), Reais("impostos", precoFinal - liquido)], liquido, situacao, metodo);
        m.Registrar("precoFinal", "Preço final", "{0}", [Reais("preço", precoFinal)], precoFinal, situacao, metodo);
        string[] refeitas = ["precoLiquido", "precoFinal", "total", "percentual", .. Enum.GetValues<Tributo>().Where(EhNovo).Select(Memoria.IdDe)];
        return new()
        {
            Periodo = p.Id,
            PrecoLiquido = liquido,
            PrecoFinal = precoFinal,
            Tributos = tributos,
            Situacoes = situacoes,
            Situacao = situacao,
            Memoria = [.. das.Memoria.Where(l => !refeitas.Contains(l.Id)), .. novos.Memoria.Where(l => l.Id is "cbs" or "ibsEstado" or "ibsMunicipio"), .. m.Linhas],
        };
    }

    /// <summary>
    /// A venda por fora que deixa sobrar <paramref name="liquido"/>: o repasse de tudo. O preço de dentro do DAS não serve,
    /// porque lá ele não muda, e por fora CBS e IBS pesam mais.
    /// </summary>
    public static Apuracao VendaQueSobra(decimal liquido, Operacao op, Periodo p, Hipoteses h, ITabelas t)
    {
        // Tudo é proporcional ao preço. Uma venda grande dá a proporção sem o ruído do centavo.
        const decimal referencia = 1_000_000;
        var parte = Venda(referencia, op, p, h, t).PrecoLiquido / referencia;
        var conta = Venda(Dinheiro(liquido / parte, h.Arredondamento), op, p, h, t);
        IReadOnlyList<Fonte> metodo = [t.Norma("metodo")];
        return conta with
        {
            Memoria = [.. conta.Memoria.Select(l => l.Id != "precoFinal" ? l : l with
            {
                Formula = "{0} ÷ {1}",
                Operandos = [Reais("o que precisa sobrar, como hoje", liquido), Porcento("parte do preço que sobra", decimal.Round(parte * 100, 4))],
                Fontes = metodo,
            })],
        };
    }

    /// <summary>CBS e IBS de um preço que já os contém. O ICMS e o ISS de dentro do DAS saem da base (ponto A16).</summary>
    private static Apuracao Novos(decimal preco, Operacao op, Periodo p, Hipoteses h, ITabelas t)
    {
        var das = SimplesNacional.VendaComPrecoFinal(preco, op, p, h, t);
        var semVelhos = op with { Vendedor = RegimeVendedor.LucroPresumido, Papel = PapelDoVendedor.Revende, Tipo = TipoOperacao.Mercadoria, SemIss = null, Hoje = new(), Simples = null, Origem = "", Destino = "" };
        return CalculoReforma.CalcularComPrecoFinal(preco - das.Valor(Tributo.Icms) - das.Valor(Tributo.Iss), semVelhos, p, h, t);
    }

    private static bool EhNovo(Tributo x) => x is Tributo.Cbs or Tributo.IbsEstado or Tributo.IbsMunicipio or Tributo.IbsDoDas;

    private static IEnumerable<Operando> Partes(Apuracao a) =>
        [Reais("CBS", a.Valor(Tributo.Cbs)), Reais("IBS do estado", a.Valor(Tributo.IbsEstado)), Reais("IBS do município", a.Valor(Tributo.IbsMunicipio))];

    private static IReadOnlyList<Fonte> FontesDe(Apuracao a) =>
        [.. a.Memoria.Where(l => l.Id is "cbs" or "ibsEstado" or "ibsMunicipio").SelectMany(l => l.Fontes).Distinct()];

    private static Operacao Modelo(RegimeVendedor vendedor, decimal icms) => new()
    {
        Tipo = TipoOperacao.Mercadoria,
        Valor = 1,
        Vendedor = vendedor,
        Comprador = TipoComprador.LucroReal,
        CompradorRevende = true,
        Origem = "",
        Destino = "",
        Hoje = new() { Icms = icms },
    };
}
