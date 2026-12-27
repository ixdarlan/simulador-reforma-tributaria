using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Empresa;

public enum RegimeComparado { SimplesDentro, SimplesPorFora, Presumido, Real }

/// <param name="SemConta">Por que o regime não tem número. Nulo quando tem.</param>
public sealed record ColunaDoRegime(RegimeComparado Regime, string Nome, bool Atual, string? SemConta);

/// <summary>Um mês da empresa em um regime, com o mesmo preço de venda e de compra dos outros.</summary>
/// <param name="Principal">Impostos sobre vendas e compras a pagar: cada tributo abate só o próprio crédito.</param>
/// <param name="SoDoDas">IRPJ, CSLL e CPP, que o DAS junta. Nulo no Presumido e no Real: dependem do lucro e da folha.</param>
public sealed record ValorDoRegime(decimal Principal, decimal? SoDoDas, decimal SaldoCredor, decimal CreditoAosClientes)
{
    public decimal Inteiro => Principal + (SoDoDas ?? 0);
}

/// <param name="Valores">Só os regimes que se aplicam neste período.</param>
/// <param name="Titulo">Vazio quando a conta não é segura.</param>
/// <param name="Avisos">O que vale para este período, inclusive o que impede concluir só nele.</param>
public sealed record RegimesNoPeriodo(
    string Periodo,
    IReadOnlyDictionary<RegimeComparado, ValorDoRegime> Valores,
    string Titulo,
    IReadOnlyList<string> Conclusoes,
    IReadOnlyList<string> Avisos);

/// <param name="Bloqueios">Por que a página não conclui. Vazio quando conclui.</param>
/// <param name="Fora">Grupos que saíram dos quatro regimes.</param>
public sealed record RegimesComparados(
    IReadOnlyList<ColunaDoRegime> Colunas,
    IReadOnlyList<RegimesNoPeriodo> Periodos,
    IReadOnlyList<string> Bloqueios,
    IReadOnlyList<string> Avisos,
    IReadOnlyList<Grupo> Fora);

/// <summary>
/// A mesma empresa nos quatro regimes, com o preço de venda e o de compra de hoje. Não há fórmula de tributo aqui:
/// cada regime é uma cópia da empresa passada pela conta de sempre.
/// </summary>
public static class RegimesDaEmpresa
{
    public const string Premissa = "Mesmo preço de venda e de compra em todos os regimes. O preço real pode mudar.";
    public const string NaoDiz = "Isso não diz qual regime é melhor: faltam IRPJ, CSLL e folha.";
    public const string SimplesPagaMenos = "com os dados informados, o Simples paga menos, mesmo sem contar IRPJ, CSLL e folha do outro regime.";
    public const string Ressalva = "Não inclui créditos que você não informou, benefício de ICMS nem ICMS antecipado em compra de outro estado.";
    public const string NaoDaParaConcluir = "não dá para concluir: faltam IRPJ, CSLL e folha do outro regime.";
    public const string Empate = "Presumido e Real empatam nos impostos sobre vendas e compras. A escolha depende de IRPJ e CSLL.";
    public const decimal LimiteDoSimples = 4_800_000m, LimiteDoPresumido = 78_000_000m;
    private const decimal IssSuposto = 5;

    private static readonly (RegimeComparado Regime, string Nome)[] Todos =
    [
        (RegimeComparado.SimplesDentro, "Simples dentro do DAS"), (RegimeComparado.SimplesPorFora, "Simples por fora"),
        (RegimeComparado.Presumido, "Lucro Presumido"), (RegimeComparado.Real, "Lucro Real"),
    ];

    public static RegimesComparados Comparar(DadosDaEmpresa e, Hipoteses h, ITabelas t, CancellationToken cancelar = default)
    {
        h = h with { Preco = HipoteseDePreco.SegurarPreco };
        var simples = e.Regime == RegimeVendedor.SimplesNacional ? e.Simples : e.SimplesParaComparar;
        var semSimples = simples is null ? "Falta responder o Anexo e a receita de 12 meses."
            : simples.Receita12Meses > LimiteDoSimples ? "Não pode optar pelo Simples: a receita passa de R$ 4.800.000,00 em 12 meses."
            : null;

        var atual = e.Regime switch
        {
            RegimeVendedor.LucroReal => RegimeComparado.Real,
            RegimeVendedor.LucroPresumido => RegimeComparado.Presumido,
            _ => e.PorForaDoDas ? RegimeComparado.SimplesPorFora : RegimeComparado.SimplesDentro,
        };
        var colunas = Todos.Select(x => new ColunaDoRegime(x.Regime, x.Nome, x.Regime == atual, EhSimples(x.Regime) ? semSimples : null)).ToList();

        var (grupos, supostos, semIpi) = Preparar(e, t);
        var contas = new Dictionary<RegimeComparado, ResultadoDaEmpresa>();
        var fora = new Dictionary<string, Grupo>(StringComparer.Ordinal);
        foreach (var g in semIpi)
        {
            fora[g.Id] = g;
        }
        var porRegime = colunas.Where(c => c.SemConta is null).Select(c => c.Regime).ToList();
        ResultadoDaEmpresa Calcular(RegimeComparado r)
        {
            cancelar.ThrowIfCancellationRequested();
            // Grupos copiados: a conta guardada de cada um é da cópia, e a da tela normal não é expulsa.
            return CalculoDaEmpresa.Calcular(Copia(e, r, simples, [.. grupos.Where(g => !fora.ContainsKey(g.Id)).Select(g => g with { })]), h, t);
        }
        foreach (var r in porRegime)
        {
            contas[r] = Calcular(r);
            foreach (var g in contas[r].ForaDaConta)
            {
                fora.TryAdd(g.Id, g);
            }
        }
        // O que fica fora em um regime sai de todos: senão a diferença seria de itens, e não de imposto.
        foreach (var r in porRegime.Where(r => contas[r].Grupos.Any(g => fora.ContainsKey(g.Grupo))).ToList())
        {
            contas[r] = Calcular(r);
        }

        var bloqueios = Bloqueios(e, h, t, simples, semSimples, grupos, supostos, [.. fora.Values], contas);
        var periodos = t.Periodos(h.InicioDaCobranca);
        var linhas = new List<RegimesNoPeriodo>();
        foreach (var periodo in new Periodo?[] { null }.Concat(periodos))
        {
            var id = periodo?.Id ?? CalculoHoje.Id;
            var valores = new Dictionary<RegimeComparado, ValorDoRegime>();
            foreach (var (r, conta) in contas)
            {
                // Antes da cobrança, não há o que pagar por fora.
                if (r == RegimeComparado.SimplesPorFora && periodo is null or { EhTeste: true })
                {
                    continue;
                }
                var mes = periodo is null ? conta.Hoje : conta.Periodos.First(m => m.Periodo == id);
                valores[r] = Valor(mes, r, simples, periodo ?? periodos[0], h, t);
            }
            List<string> avisos = [.. DoSemestre(id)];
            // A parcela do estoque abate a CBS do Presumido e do Real, e a tabela não a desconta.
            var comParcela = periodo is not null && contas.Any(x => !EhSimples(x.Key) && x.Value.Periodos.First(m => m.Periodo == id).Valor("estoque.parcela") != 0);
            if (comParcela)
            {
                avisos.Add("Não dá para concluir neste período: a parcela do estoque de abertura diminui a CBS do Presumido e do Real, e a tabela não a desconta.");
            }
            var segura = bloqueios.Count == 0 && !comParcela;
            linhas.Add(new(id, valores, segura ? Titulo(id, valores) : "", segura ? Conclusoes(valores) : [], avisos));
        }

        List<string> gerais = [];
        if (semSimples is null)
        {
            gerais.Add("Não conferimos se a atividade da empresa pode optar pelo Simples.");
        }
        var vendas = e.Grupos.Where(g => g.Area == Area.Vendas).Sum(g => g.Operacao.ValorDaOperacao);
        if (vendas * 12 > LimiteDoPresumido)
        {
            gerais.Add("Com estas vendas, a empresa passa de R$ 78.000.000,00 no ano, o limite do Lucro Presumido.");
        }
        return new(colunas, linhas, bloqueios, gerais, [.. fora.Values]);

        // A opção por fora do primeiro semestre de 2027 já foi feita ou perdida.
        IReadOnlyList<string> DoSemestre(string id) => semSimples is null && id.StartsWith("2027", StringComparison.Ordinal)
            ? ["Para o primeiro semestre de 2027, o prazo de escolher o Simples por fora já fechou. A próxima escolha vale a partir de julho de 2027."]
            : [];
    }

    private static bool EhSimples(RegimeComparado r) => r is RegimeComparado.SimplesDentro or RegimeComparado.SimplesPorFora;

    private static DadosDaEmpresa Copia(DadosDaEmpresa e, RegimeComparado r, DadosDoSimples? simples, IReadOnlyList<Grupo> grupos) => e with
    {
        Regime = r switch { RegimeComparado.Real => RegimeVendedor.LucroReal, RegimeComparado.Presumido => RegimeVendedor.LucroPresumido, _ => RegimeVendedor.SimplesNacional },
        Simples = EhSimples(r) ? simples : null,
        SimplesParaComparar = null,
        PorForaDoDas = r == RegimeComparado.SimplesPorFora,
        RepasseDosFornecedores = 0,
        Grupos = grupos,
    };

    /// <summary>
    /// Quem está no Simples não guarda o ICMS, o ISS nem o IPI de hoje. Sem eles, os outros regimes sairiam baratos demais:
    /// o ICMS e o ISS entram supostos, só nesta conta, e o que o IPI faria falta fica de fora.
    /// </summary>
    private static (List<Grupo> Grupos, List<Grupo> Supostos, List<Grupo> SemIpi) Preparar(DadosDaEmpresa e, ITabelas t)
    {
        List<Grupo> grupos = [], supostos = [], semIpi = [];
        foreach (var g in e.Grupos.Where(g => g.Area is Area.Vendas or Area.Compras or Area.Despesas && g.Operacao.ValorDaOperacao != 0))
        {
            var op = g.Operacao;
            // Na venda, quem vende é a empresa. Na compra, é o fornecedor, e o do Simples paga pelo DAS.
            var daEmpresa = g.Area == Area.Vendas;
            if (e.Regime != RegimeVendedor.SimplesNacional || (!daEmpresa && op.Vendedor == RegimeVendedor.SimplesNacional))
            {
                grupos.Add(g);
                continue;
            }
            if (op.Tipo == TipoOperacao.Mercadoria && op.Papel != PapelDoVendedor.Revende && op.Hoje.Ipi == 0)
            {
                semIpi.Add(g);
                continue;
            }
            var hoje = op.Hoje;
            if (op.PagaIcms && hoje.Icms == 0)
            {
                hoje = hoje with { Icms = t.IcmsInterno(op.Destino).Valor };
            }
            if (op.PagaIss && hoje.Iss == 0)
            {
                hoje = hoje with { Iss = IssSuposto };
            }
            var suposto = hoje == op.Hoje ? g : g with { Operacao = op with { Hoje = hoje } };
            grupos.Add(suposto);
            if (suposto != g)
            {
                supostos.Add(suposto);
            }
        }
        return (grupos, supostos, semIpi);
    }

    private static ValorDoRegime Valor(MesDaEmpresa mes, RegimeComparado r, DadosDoSimples? simples, Periodo periodo, Hipoteses h, ITabelas t)
    {
        var principal = mes.Impostos.Where(x => x.Key != Imposto.Das).Sum(x => x.Value.ARecolher);
        decimal? soDoDas = null;
        if (EhSimples(r))
        {
            var das = mes.Impostos.GetValueOrDefault(Imposto.Das)?.Debito ?? 0;
            var valores = SimplesNacional.Calcular(simples! with { ReceitaDoMes = mes.Vendas }, periodo, t, h.Arredondamento).Valores;
            soDoDas = das == 0 ? 0 : new[] { Tributo.Irpj, Tributo.Csll, Tributo.Cpp }.Sum(x => valores.GetValueOrDefault(x));
            principal += das - soDoDas.Value;
        }
        return new(principal, soDoDas, mes.SaldoCredor, mes.Valor("clientes.credito"));
    }

    private static List<string> Bloqueios(
        DadosDaEmpresa e, Hipoteses h, ITabelas t, DadosDoSimples? simples, string? semSimples,
        List<Grupo> grupos, List<Grupo> supostos, List<Grupo> fora, Dictionary<RegimeComparado, ResultadoDaEmpresa> contas)
    {
        List<string> motivos = [];
        if (fora.Count > 0)
        {
            var itens = fora.Count == 1 ? "1 item ficou" : $"{fora.Count} itens ficaram";
            motivos.Add($"{itens} fora da conta nos quatro regimes, {FormatoBr.Reais(fora.Sum(g => g.Operacao.ValorDaOperacao))} por mês.");
        }
        if (e.Grupos.Any(g => g.Area == Area.Bens && g.Operacao.ValorDaOperacao != 0))
        {
            motivos.Add("Há máquina: o crédito dela diminui a conta do Presumido e do Real, e não está na tabela.");
        }
        if (semSimples is null && simples!.Anexo == AnexoSimples.IV)
        {
            motivos.Add("No Anexo IV, a CPP também fica fora do DAS.");
        }
        if (semSimples is null && grupos.Any(g => g.Area != Area.Vendas && g.Operacao.EntreEstados))
        {
            motivos.Add("Há compra de outro estado: o Simples pode pagar ICMS antecipado ou diferença de alíquota fora do DAS.");
        }
        if (contas.Values.Any(c => c.Avisos.Any(a => a.Codigo == "falta-responder")))
        {
            motivos.Add("Há pergunta sem resposta na empresa.");
        }
        if (e.VendasComStFora > 0 || e.ComprasComStFora > 0)
        {
            motivos.Add("Há volume com ICMS-ST que não entra na conta.");
        }
        if (simples is { Receita12Meses: > SimplesNacional.Sublimite } && semSimples is null)
        {
            motivos.Add("Acima de R$ 3.600.000,00 em 12 meses, o ICMS e o ISS saem do DAS, e a conta do Simples fica incompleta.");
        }
        if (grupos.Any(g => g.Operacao.Hoje.PisCofins == PisCofinsHoje.Informado))
        {
            motivos.Add("Há PIS e Cofins digitados, que ficam iguais em todos os regimes.");
        }
        if (supostos.Count > 0)
        {
            var itens = supostos.Count == 1 ? "1 item" : $"{supostos.Count} itens";
            motivos.Add($"O ICMS ou o ISS de {itens} é suposto, porque a empresa no Simples não os guarda: o ICMS pela alíquota do estado e o ISS suposto pelo máximo, 5%. Produto isento, com base reduzida ou com ICMS-ST pode tornar a suposição errada.");
        }
        if (semSimples is null)
        {
            var doSimples = grupos.Where(g => g.Area == Area.Vendas).Select(g => CalculoDaEmpresa.ParaAConta(g, Copia(e, RegimeComparado.SimplesDentro, simples, []), t).Operacao);
            motivos.AddRange(doSimples.SelectMany(op => Comparador.AvisosDoDas(op, h, t)).Select(a => a.Texto).Distinct(StringComparer.Ordinal));
        }
        return motivos;
    }

    private static string Titulo(string periodo, Dictionary<RegimeComparado, ValorDoRegime> valores)
    {
        if (valores.Count == 0)
        {
            return "";
        }
        var menor = valores.Values.Min(v => v.Principal);
        var quais = Todos.Where(x => valores.TryGetValue(x.Regime, out var v) && v.Principal - menor <= Indicador.Tolerancia).Select(x => x.Nome).ToList();
        var quando = periodo == CalculoHoje.Id ? "hoje" : $"em {Textos.NaFrase(periodo)}";
        return $"Nos impostos sobre vendas e compras, {Textos.Lista(quais)} {(quais.Count == 1 ? "paga" : "pagam")} menos {quando}.";
    }

    private static List<string> Conclusoes(Dictionary<RegimeComparado, ValorDoRegime> valores)
    {
        List<string> frases = [];
        RegimeComparado[] fora = [RegimeComparado.Presumido, RegimeComparado.Real];
        var outros = fora.Where(valores.ContainsKey).Select(r => valores[r]).ToList();
        foreach (var (regime, nome) in Todos.Where(x => EhSimples(x.Regime) && valores.ContainsKey(x.Regime)))
        {
            // O que falta no outro só pode aumentar a conta dele: por isso a conclusão vale em um sentido só.
            var paga = outros.Count > 0 && valores[regime].Inteiro < outros.Min(o => o.Principal - o.SaldoCredor);
            frases.Add($"{nome}: {(paga ? SimplesPagaMenos : NaoDaParaConcluir)}");
        }
        if (outros.Count == 2)
        {
            var diferenca = outros[0].Principal - outros[1].Principal;
            frases.Add(Math.Abs(diferenca) <= Indicador.Tolerancia ? Empate
                : $"Lucro {(diferenca < 0 ? "Presumido" : "Real")} tem {FormatoBr.Reais(Math.Abs(diferenca))} a menos que o Lucro {(diferenca < 0 ? "Real" : "Presumido")} nesses impostos.");
        }
        return frases;
    }
}
