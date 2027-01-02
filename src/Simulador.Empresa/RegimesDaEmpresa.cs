using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Empresa;

public enum RegimeComparado { SimplesDentro, SimplesPorFora, Presumido, Real }

/// <param name="SemConta">Por que o regime não tem número. Nulo quando tem.</param>
public sealed record ColunaDoRegime(RegimeComparado Regime, string Nome, bool Atual, string? SemConta);

/// <summary>Um mês da empresa em um regime, com o mesmo preço de venda e de compra dos outros.</summary>
/// <param name="Principal">Impostos sobre vendas e compras a pagar: cada tributo abate só o próprio crédito.</param>
/// <param name="SoDoDas">IRPJ, CSLL e CPP, que o DAS junta. Nulo no Presumido e no Real.</param>
public sealed record ValorDoRegime(decimal Principal, decimal? SoDoDas, decimal SaldoCredor, decimal CreditoAosClientes)
{
    /// <summary>A estimativa de IRPJ e CSLL fora do DAS. Nulo: não calculada, ou está no DAS.</summary>
    public decimal? IrpjCsll { get; init; }

    /// <summary>A contribuição sobre a folha fora do DAS, só com o que foi respondido. Nulo: nada calculado.</summary>
    public decimal? Encargos { get; init; }

    /// <summary>O que falta para as contas deste regime ficarem completas.</summary>
    public Falta Falta { get; init; }

    public decimal Inteiro => Principal + (SoDoDas ?? 0) + (Encargos ?? 0);

    /// <summary>Todas as contas feitas, já sem o saldo credor. Incompleta, é o mínimo que o regime paga.</summary>
    public decimal Total => Inteiro - SaldoCredor + (IrpjCsll ?? 0);
}

[Flags]
public enum Falta { Nada = 0, Lucro = 1, Folha = 2, ProLabore = 4, Rat = 8, Terceiros = 16, Desoneracao = 32 }

public enum Veredito { PagaMenos, NaoDaParaConcluir, SemConclusao, OutroPagaMenos, Empate }

/// <summary>Um regime do Simples contra um de fora dele.</summary>
public sealed record ComparacaoDoSimples(RegimeComparado Simples, RegimeComparado Outro, Veredito Veredito);

/// <param name="Valores">Só os regimes que se aplicam neste período.</param>
/// <param name="Titulo">Vazio quando algo impede concluir neste período.</param>
/// <param name="Motivos">O que impede concluir neste período, em algum par de regimes.</param>
public sealed record RegimesNoPeriodo(
    string Periodo,
    IReadOnlyDictionary<RegimeComparado, ValorDoRegime> Valores,
    string Titulo,
    IReadOnlyList<ComparacaoDoSimples> Comparacoes,
    IReadOnlyList<string> Conclusoes,
    IReadOnlyList<string> Motivos,
    IReadOnlyList<string> Avisos);

/// <param name="Bloqueios">Tudo o que impede concluir em algum período. Vazio quando nada impede.</param>
/// <param name="Fora">Grupos que saíram dos quatro regimes.</param>
public sealed record RegimesComparados(
    IReadOnlyList<ColunaDoRegime> Colunas,
    IReadOnlyList<RegimesNoPeriodo> Periodos,
    IReadOnlyList<string> Bloqueios,
    IReadOnlyList<string> Avisos,
    IReadOnlyList<Grupo> Fora)
{
    /// <summary>Preenchido quando nenhuma venda entrou na conta: aí não há valores, e nenhum zero a mostrar.</summary>
    public string? PorQueSemVenda { get; init; }
}

/// <summary>
/// A mesma empresa nos quatro regimes, com o preço de venda e o de compra de hoje. Não há fórmula de tributo aqui:
/// cada regime é uma cópia da empresa passada pela conta de sempre.
/// </summary>
public static class RegimesDaEmpresa
{
    public const string Premissa = "Mesmo preço de venda e de compra em todos os regimes. O preço real pode mudar.";
    public const string NaoDiz = "Isso não diz qual regime é melhor: ficam de fora receita financeira, incentivos, prejuízo de anos anteriores e créditos que você não informou.";
    public const string SimplesPagaMenos = "nestas contas, o Simples paga menos.";
    public const string Estimativa = "IRPJ e CSLL são estimativa de um mês típico, sem receita financeira, incentivos, prejuízo de anos anteriores, adições nem exclusões.";
    public const string Ressalva = "Não inclui créditos que você não informou, benefício de ICMS nem ICMS antecipado em compra de outro estado.";
    public const string NaoDaParaConcluir = "não dá para concluir";
    public const string Empate = "Presumido e Real empatam nos impostos sobre vendas e compras. A escolha depende de IRPJ e CSLL.";
    public const decimal LimiteDoSimples = 4_800_000m, LimiteDoPresumido = 78_000_000m;
    private const decimal IssSuposto = 5;

    /// <summary>Um motivo para não concluir, e onde ele vale.</summary>
    /// <param name="Contra">Nulo quando vale contra o Presumido e contra o Real.</param>
    /// <param name="SoDoSimples">Só atinge a comparação com o Simples, e não a do Presumido com o Real.</param>
    private sealed record Trava(string Motivo, Func<Periodo?, bool> Quando, bool SoDoSimples = false, RegimeComparado? Contra = null);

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

        List<Grupo> naConta = [.. grupos.Where(g => !fora.ContainsKey(g.Id))];
        var motivosDoFora = MotivosDoFora(e, h, t, semIpi, [.. fora.Values.Except(semIpi)]);
        if (!naConta.Any(g => g.Area == Area.Vendas))
        {
            return new(colunas, [], motivosDoFora, [], [.. fora.Values])
            {
                PorQueSemVenda = string.Join(' ', motivosDoFora.Prepend("Nenhuma venda entrou na conta.")),
            };
        }
        var travas = Travas(e, h, t, simples, semSimples, naConta, supostos, motivosDoFora, contas);
        var periodos = t.Periodos(h.InicioDaCobranca);
        var vendidos = naConta.Where(g => g.Area == Area.Vendas).ToList();
        var doServico = e.Encargos?.AtividadeDoServico;
        var total = vendidos.Sum(g => g.Operacao.ValorDaOperacao);
        Dictionary<Presuncao, decimal> partes = total > 0
            ? vendidos.GroupBy(g => EncargosDoRegime.De(g, doServico)).ToDictionary(x => x.Key, x => x.Sum(g => g.Operacao.ValorDaOperacao) / total)
            : new() { [Presuncao.Mercadoria] = 1 };
        var comDezesseis = EncargosDoRegime.PodeSerServicoPequeno(e) && e.Encargos?.ProfissaoRegulamentada == false;
        var encargos = new ContaDosEncargos(e, atual, partes, comDezesseis, t);
        // O lucro dos outros regimes e períodos parte do que se paga hoje.
        if (contas.TryGetValue(atual == RegimeComparado.SimplesPorFora ? RegimeComparado.SimplesDentro : atual, out var deHoje))
        {
            var regime = atual == RegimeComparado.SimplesPorFora ? RegimeComparado.SimplesDentro : atual;
            encargos.CustoDeHoje = encargos.Custo(deHoje.Hoje, regime, Valor(deHoje.Hoje, regime, simples, periodos[0], DiaDeHoje, h, t, encargos));
        }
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
                valores[r] = Valor(mes, r, simples, periodo ?? periodos[0], periodo?.Fim ?? DiaDeHoje, h, t, encargos);
            }
            var valem = travas.Where(x => x.Quando(periodo)).ToList();
            bool Travado(RegimeComparado outro, bool comSimples) =>
                valem.Any(x => (comSimples || !x.SoDoSimples) && (x.Contra is null || x.Contra == outro));
            var comparacoes = Comparacoes(valores, outro => Travado(outro, true));

            var motivos = valem.Select(x => x.Motivo).Distinct(StringComparer.Ordinal).ToList();
            linhas.Add(new(id, valores, motivos.Count == 0 ? Titulo(id, valores) : "", comparacoes,
                Conclusoes(valores, comparacoes, Travado(RegimeComparado.Presumido, false) || Travado(RegimeComparado.Real, false)),
                motivos, [.. DoSemestre(id)]));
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
        var falta = linhas.SelectMany(l => l.Valores.Values).Aggregate(Falta.Nada, (soma, v) => soma | v.Falta);
        if (falta != Falta.Nada)
        {
            gerais.Add($"Para completar estas contas, falta {Dizer(falta)}.");
        }
        if (e.Encargos is { LucroAnual: not null } && e.Encargos.RegimeDoLucro != e.Regime)
        {
            gerais.Add("O lucro foi respondido quando a empresa estava em outro regime. Responda de novo para calcular o Lucro Real.");
        }
        gerais.Add(Estimativa);
        if (comDezesseis)
        {
            gerais.Add("Usamos 16% no IRPJ. Se a receita passar de R$ 120.000,00 no ano, a diferença dos meses anteriores é devida.");
        }
        if (partes.Count > 1)
        {
            gerais.Add("No Lucro Presumido, a receita é repartida entre as atividades pela proporção das vendas.");
        }
        if (doServico is null && vendidos.Any(g => g.Operacao.Tipo == TipoOperacao.Servico && g.Presuncao is null))
        {
            gerais.Add(comDezesseis
                ? "Supusemos serviço em geral nas vendas sem atividade respondida. Transporte e serviço hospitalar têm outros percentuais: confira a atividade."
                : "Supusemos 32% de presunção no serviço. Transporte e serviço hospitalar têm percentuais menores: confira a atividade.");
        }
        return new(colunas, linhas, [.. travas.Select(x => x.Motivo).Distinct(StringComparer.Ordinal)], gerais, [.. fora.Values]);

        // A opção por fora do primeiro semestre de 2027 já foi feita ou perdida.
        IReadOnlyList<string> DoSemestre(string id) => semSimples is null && id.StartsWith("2027", StringComparison.Ordinal)
            ? ["Para o primeiro semestre de 2027, o prazo de escolher o Simples por fora encerrou em 30/10/2026. A escolha para julho a dezembro de 2027 é a de março de 2027."]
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

    /// <summary>IRPJ, CSLL e folha de cada regime e período, com o que a pessoa respondeu.</summary>
    private sealed class ContaDosEncargos(DadosDaEmpresa e, RegimeComparado atual, IReadOnlyDictionary<Presuncao, decimal> partes, bool servicoPequeno, ITabelas t)
    {
        private readonly EncargosParaComparar? _respostas = e.Encargos;

        /// <summary>Nulo quando o regime de hoje não tem conta completa.</summary>
        public decimal? CustoDeHoje { get; set; }

        /// <summary>O que sai do lucro. No Presumido e no Real a folha é a mesma, e só entra na conta de quem é hoje do Simples.</summary>
        public decimal? Custo(MesDaEmpresa mes, RegimeComparado r, ValorDoRegime v)
        {
            var semFolha = v.Principal - v.SaldoCredor;
            if (!EhSimples(atual))
            {
                return semFolha;
            }
            if (EhSimples(r))
            {
                var cppNoDas = v.SoDoDas is null ? 0 : CppNoDas;
                return v.Falta == Falta.Nada ? semFolha + cppNoDas + (v.Encargos ?? 0) : null;
            }
            return (v.Falta & ~Falta.Lucro) == Falta.Nada ? semFolha + v.Encargos : null;
        }

        public decimal CppNoDas { get; set; }

        public ValorDoRegime Completar(ValorDoRegime v, MesDaEmpresa mes, RegimeComparado r, DadosDoSimples? simples, DateOnly dia)
        {
            var folha = EncargosDoRegime.Folha(_respostas, dia, t);
            if (EhSimples(r))
            {
                // Só no Anexo IV a CPP e o RAT ficam fora do DAS, e sem os terceiros.
                if (simples!.Anexo != AnexoSimples.IV)
                {
                    return v;
                }
                return v with { Encargos = Soma(folha.Patronal, folha.Rat), Falta = DaFolha(folha, comTerceiros: false) };
            }
            var foraDoDas = v with { Encargos = Soma(folha.Patronal, folha.Rat, folha.Terceiros), Falta = DaFolha(folha, comTerceiros: true) };
            if (r == RegimeComparado.Presumido)
            {
                var receita = mes.Vendas - new[] { Imposto.Ipi, Imposto.Cbs, Imposto.Ibs }.Sum(i => mes.Impostos.GetValueOrDefault(i)?.Debito ?? 0);
                var (irpj, csll) = EncargosDoRegime.Presumido(receita, partes, dia, t, servicoPequeno);
                return foraDoDas with { IrpjCsll = irpj + csll };
            }
            if (_respostas is not { LucroAnual: { } informado } || _respostas.RegimeDoLucro != e.Regime)
            {
                return foraDoDas with { Falta = foraDoDas.Falta | Falta.Lucro };
            }
            if (CustoDeHoje is not { } deHoje || Custo(mes, r, foraDoDas) is not { } custo)
            {
                return foraDoDas;
            }
            var (ir, contribuicao) = EncargosDoRegime.Real(informado / 12 + deHoje - custo, dia, t);
            return foraDoDas with { IrpjCsll = ir + contribuicao };
        }

        private static decimal? Soma(params decimal?[] parcelas) => parcelas.All(p => p is null) ? null : parcelas.Sum(p => p ?? 0);

        private Falta DaFolha(EncargosDaFolha folha, bool comTerceiros)
        {
            var falta = Falta.Nada;
            if (_respostas?.FolhaAnual is null)
            {
                falta |= Falta.Folha;
            }
            if (_respostas?.ProLaboreAnual is null)
            {
                falta |= Falta.ProLabore;
            }
            if (_respostas?.RatFap is null)
            {
                falta |= Falta.Rat;
            }
            if (comTerceiros && _respostas?.Terceiros is null)
            {
                falta |= Falta.Terceiros;
            }
            return _respostas?.Desonerada == true && folha.Patronal is null ? falta | Falta.Desoneracao : falta;
        }
    }

    private static string Dizer(Falta falta) => Textos.Lista([.. new (Falta Qual, string Nome)[]
    {
        (Falta.Lucro, "o lucro anual"), (Falta.Folha, "a folha"), (Falta.ProLabore, "o pró-labore"), (Falta.Rat, "o RAT"),
        (Falta.Terceiros, "os terceiros"), (Falta.Desoneracao, "a contribuição patronal da folha desonerada, que o programa não calcula"),
    }.Where(x => falta.HasFlag(x.Qual)).Select(x => x.Nome)]);

    // A coluna "hoje" é a lei em vigor: nos encargos, a de 01/01/2027. O DAS e o PIS e a Cofins não mudam até 28/02.
    private static readonly DateOnly DiaDeHoje = new(2027, 1, 1);

    private static ValorDoRegime Valor(MesDaEmpresa mes, RegimeComparado r, DadosDoSimples? simples, Periodo periodo, DateOnly dia, Hipoteses h, ITabelas t, ContaDosEncargos encargos)
    {
        var principal = mes.Impostos.Where(x => x.Key != Imposto.Das).Sum(x => x.Value.ARecolher);
        decimal? soDoDas = null;
        if (EhSimples(r))
        {
            var das = mes.Impostos.GetValueOrDefault(Imposto.Das)?.Debito ?? 0;
            var valores = SimplesNacional.Calcular(simples! with { ReceitaDoMes = mes.Vendas }, periodo, t, h.Arredondamento).Valores;
            soDoDas = das == 0 ? 0 : new[] { Tributo.Irpj, Tributo.Csll, Tributo.Cpp }.Sum(x => valores.GetValueOrDefault(x));
            encargos.CppNoDas = das == 0 ? 0 : valores.GetValueOrDefault(Tributo.Cpp);
            principal += das - soDoDas.Value;
        }
        return encargos.Completar(new(principal, soDoDas, mes.SaldoCredor, mes.Valor("clientes.credito")), mes, r, simples, dia);
    }

    /// <summary>Quantos itens saíram, quanto valem e por quê. O do IPI é o que só esta página tira.</summary>
    private static List<string> MotivosDoFora(DadosDaEmpresa e, Hipoteses h, ITabelas t, List<Grupo> semIpi, List<Grupo> outros)
    {
        static string Fora(List<Grupo> grupos) =>
            $"{(grupos.Count == 1 ? "1 item ficou" : $"{grupos.Count} itens ficaram")} fora da conta nos quatro regimes, {FormatoBr.Reais(grupos.Sum(g => g.Operacao.ValorDaOperacao))} por mês";
        List<string> motivos = [];
        if (semIpi.Count > 0)
        {
            motivos.Add($"{Fora(semIpi)}: o Simples não guarda o IPI de hoje de quem fabrica ou importa, e sem ele os outros regimes sairiam baratos demais.");
        }
        if (outros.Count > 0)
        {
            var porques = outros.Select(g => Comparador.MotivoSemConta(CalculoDaEmpresa.ParaAConta(g, e, t).Operacao, h, t)).OfType<string>().Distinct(StringComparer.Ordinal);
            motivos.Add(string.Join(' ', porques.Prepend($"{Fora(outros)}.")));
        }
        return motivos;
    }

    private static List<Trava> Travas(
        DadosDaEmpresa e, Hipoteses h, ITabelas t, DadosDoSimples? simples, string? semSimples,
        List<Grupo> grupos, List<Grupo> supostos, List<string> motivosDoFora, Dictionary<RegimeComparado, ResultadoDaEmpresa> contas)
    {
        List<Trava> travas = [];
        static bool Sempre(Periodo? p) => true;
        // Hoje e os períodos de teste: o PIS e a Cofins ainda valem.
        static bool ComPisCofins(Periodo? p) => p is null or { EhTeste: true };
        static bool ComIcms(Periodo? p) => p is null || p.Inicio.Year < 2033;
        travas.AddRange(motivosDoFora.Select(m => new Trava(m, Sempre)));
        if (contas.Values.Any(c => c.Avisos.Any(a => a.Codigo == "falta-responder")))
        {
            travas.Add(new("Há pergunta sem resposta na empresa.", Sempre));
        }
        if (e.VendasComStFora > 0 || e.ComprasComStFora > 0)
        {
            travas.Add(new("Há volume com ICMS-ST que não entra na conta.", Sempre));
        }
        if (supostos.Count > 0)
        {
            var itens = supostos.Count == 1 ? "1 item" : $"{supostos.Count} itens";
            travas.Add(new($"O ICMS ou o ISS de {itens} é suposto, porque a empresa no Simples não os guarda: o ICMS pela alíquota do estado e o ISS suposto pelo máximo, 5%. Produto isento, com base reduzida ou com ICMS-ST pode tornar a suposição errada.", Sempre));
        }
        if (grupos.Any(g => g.Operacao.Hoje.PisCofins is PisCofinsHoje.Informado or PisCofinsHoje.Cumulativo))
        {
            travas.Add(new("Há PIS e Cofins de hoje digitado ou cumulativo, que fica igual em todos os regimes.", ComPisCofins));
        }
        foreach (var g in grupos.Where(g => g.Area != Area.Vendas))
        {
            var (semPisCofins, semIcms) = SemRespostaSobreCredito(g, e, h, t);
            if (semPisCofins)
            {
                travas.Add(new("Há compra ou despesa sem resposta sobre o crédito de PIS e Cofins.", ComPisCofins, Contra: RegimeComparado.Real));
            }
            if (semIcms)
            {
                travas.Add(new("Há compra ou despesa sem resposta sobre o crédito de ICMS.", ComIcms));
            }
        }
        // O direito é o de cada regime comparado, e não o do regime de hoje.
        var doPresumido = EstoqueDeAbertura.ComDireito(Copia(e, RegimeComparado.Presumido, null, []), t);
        var doReal = EstoqueDeAbertura.ComDireito(Copia(e, RegimeComparado.Real, null, []), t);
        if (doPresumido > 0 || doReal > 0)
        {
            var pedido = EstoqueDeAbertura.Pedido(e, h);
            // Com direitos diferentes, a parcela muda também a comparação do Presumido com o Real.
            travas.Add(new("A parcela do estoque de abertura diminui a CBS do Presumido e do Real, e a tabela não a desconta.",
                p => p is not null && EstoqueDeAbertura.CaiNo(pedido, p), doPresumido == doReal));
        }
        var temMaquina = e.Grupos.Any(g => g.Area == Area.Bens && g.Operacao.ValorDaOperacao != 0);
        if (temMaquina)
        {
            travas.Add(new("Há máquina: só o Lucro Real tem o crédito de PIS e Cofins dela, e ele não está na tabela.", ComPisCofins));
        }
        // O código não diz se é combustível: sem a resposta, a conta usa os 8% e não conclui (Lei 9.249, art. 15, § 1º, I).
        if (grupos.Any(g => EncargosDoRegime.PodeSerCombustivel(g) && g.Presuncao is null))
        {
            travas.Add(new("Há venda que pode ser de combustível para consumo: diga se é, porque no Lucro Presumido o percentual do IRPJ muda.", Sempre, Contra: RegimeComparado.Presumido));
        }
        // Quem só presta serviço em geral e fatura até 120 mil no ano pode usar 16% no IRPJ (Lei 9.250, art. 40). A
        // profissão decide: sem a resposta, a conta usa 32% e não conclui.
        if (EncargosDoRegime.PodeSerServicoPequeno(e) && e.Encargos?.ProfissaoRegulamentada is null)
        {
            travas.Add(new("Prestadora de serviço com receita de até R$ 120.000,00 no ano pode ter 16% de presunção no IRPJ, se a profissão não for regulamentada. A conta usa 32%.", Sempre, Contra: RegimeComparado.Presumido));
        }
        if (semSimples is not null)
        {
            return travas;
        }
        if (simples!.Receita12Meses > SimplesNacional.Sublimite)
        {
            travas.Add(new("Acima de R$ 3.600.000,00 em 12 meses, o ICMS e o ISS saem do DAS, e a conta do Simples fica incompleta.", Sempre, true));
        }
        var folha = e.Encargos;
        var temFolha = folha is { FolhaAnual: not null, ProLaboreAnual: not null, RatFap: not null, Desonerada: not true };
        if (simples.Anexo == AnexoSimples.IV && !temFolha)
        {
            travas.Add(new("No Anexo IV, a CPP e o RAT ficam fora do DAS: responda a folha, o pró-labore e o RAT.", Sempre, true));
        }
        if (grupos.Any(g => g.Area != Area.Vendas && g.Operacao.Tipo == TipoOperacao.Mercadoria && g.Operacao.Origem.Length > 0 && g.Operacao.Origem != e.Uf))
        {
            travas.Add(new("Há compra de outro estado: o Simples pode pagar ICMS antecipado ou diferença de alíquota fora do DAS.", Sempre, true));
        }
        if (temMaquina)
        {
            travas.Add(new("Há máquina: o crédito dela diminui a conta do Presumido e do Real, e não está na tabela.", Sempre, true));
        }
        // Com ou sem monofásico: a venda do que a empresa fabrica é do Anexo II (LC 123, art. 18, § 4º, II).
        if (simples.Anexo == AnexoSimples.I && e.Grupos.Any(g => g.Area == Area.Vendas && g.Operacao.Tipo == TipoOperacao.Mercadoria && g.Operacao.Papel == PapelDoVendedor.Fabrica))
        {
            travas.Add(new("Quem fabrica calcula o DAS pelo Anexo II, e a conta está no Anexo I: confira o anexo.", Sempre, true));
        }
        var doSimples = grupos.Where(g => g.Area == Area.Vendas).Select(g => CalculoDaEmpresa.ParaAConta(g, Copia(e, RegimeComparado.SimplesDentro, simples, []), t).Operacao);
        // Cada aviso só impede concluir enquanto o imposto de que ele fala existe: o monofásico é do PIS e da Cofins,
        // e o Seletivo começa junto com a CBS.
        static Func<Periodo?, bool> Quando(string codigo) => codigo.StartsWith("simples-monofasico", StringComparison.Ordinal) ? ComPisCofins
            : codigo == "seletivo-simples" ? p => p is { EhTeste: false }
            : Sempre;
        travas.AddRange(doSimples.SelectMany(op => Comparador.AvisosDoDas(op, h, t)).DistinctBy(a => a.Texto)
            .Select(a => new Trava(a.Texto, Quando(a.Codigo), true)));
        return travas;
    }

    /// <summary>
    /// A regra padrão não deu crédito, ninguém disse que não dá, e respondendo que sim haveria crédito.
    /// Na revenda o crédito é automático, e não há o que perguntar.
    /// </summary>
    private static (bool PisCofins, bool Icms) SemRespostaSobreCredito(Grupo g, DadosDaEmpresa e, Hipoteses h, ITabelas t)
    {
        var op = CalculoDaEmpresa.ParaAConta(g, Copia(e, RegimeComparado.Real, null, []), t).Operacao;
        var hoje = CalculoHoje.Calcular(op, h, t);
        var padrao = CreditosDoComprador.Calcular(hoje, true, op, t).PorTributo;
        var (icms, pisCofins, cbsEIbs) = (op.Creditos?.Icms, op.Creditos?.PisCofins, op.Creditos?.CbsEIbs);
        var sim = CreditosDoComprador.Calcular(hoje, true, op with { Creditos = new(icms ?? true, pisCofins ?? true, cbsEIbs) }, t).PorTributo;
        bool Falta(Tributo x, bool? resposta) => resposta is null && padrao.GetValueOrDefault(x) == 0 && sim.GetValueOrDefault(x) > 0;
        return (Falta(Tributo.Pis, pisCofins), Falta(Tributo.Icms, icms));
    }

    private static List<ComparacaoDoSimples> Comparacoes(Dictionary<RegimeComparado, ValorDoRegime> valores, Func<RegimeComparado, bool> travado) =>
    [
        .. from simples in Todos.Select(x => x.Regime).Where(x => EhSimples(x) && valores.ContainsKey(x))
           from outro in new[] { RegimeComparado.Presumido, RegimeComparado.Real }.Where(valores.ContainsKey)
           let veredito = travado(outro) ? Veredito.SemConclusao : Julgar(valores[simples], valores[outro])
           select new ComparacaoDoSimples(simples, outro, veredito),
    ];

    private static Veredito Julgar(ValorDoRegime simples, ValorDoRegime outro)
    {
        if (simples.Falta == Falta.Nada && outro.Falta == Falta.Nada)
        {
            var diferenca = simples.Total - outro.Total;
            return Math.Abs(diferenca) <= Indicador.Tolerancia ? Veredito.Empate : diferenca < 0 ? Veredito.PagaMenos : Veredito.OutroPagaMenos;
        }
        // O que falta no outro só pode aumentar a conta dele: por isso a conclusão vale em um sentido só.
        return simples.Falta == Falta.Nada && simples.Inteiro < outro.Total ? Veredito.PagaMenos : Veredito.NaoDaParaConcluir;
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
        // Empatados todos os que há, nenhum paga menos que outro.
        var frase = quais.Count == 1 ? "paga menos" : quais.Count == valores.Count ? "pagam o mesmo" : "pagam menos";
        return $"Nos impostos sobre vendas e compras, {Textos.Lista(quais)} {frase} {quando}.";
    }

    private static string Nome(RegimeComparado r) => Todos.First(x => x.Regime == r).Nome;

    private static List<string> Conclusoes(Dictionary<RegimeComparado, ValorDoRegime> valores, List<ComparacaoDoSimples> comparacoes, bool semPresumidoComReal)
    {
        List<string> frases = [.. comparacoes.Select(c => $"{Nome(c.Simples)} contra {Nome(c.Outro)}: " + c.Veredito switch
        {
            Veredito.PagaMenos => SimplesPagaMenos,
            Veredito.OutroPagaMenos => $"nestas contas, o {Nome(c.Outro)} paga menos.",
            Veredito.Empate => "nestas contas, os dois pagam o mesmo.",
            Veredito.NaoDaParaConcluir => (valores[c.Simples].Falta | valores[c.Outro].Falta) is var falta && falta != Falta.Nada
                ? $"{NaoDaParaConcluir}: falta {Dizer(falta)}."
                : $"{NaoDaParaConcluir}.",
            _ => "sem conclusão neste período.",
        })];
        if (!semPresumidoComReal && valores.TryGetValue(RegimeComparado.Presumido, out var presumido) && valores.TryGetValue(RegimeComparado.Real, out var real))
        {
            var diferenca = presumido.Principal - real.Principal;
            if (presumido.IrpjCsll is not null && real.IrpjCsll is not null)
            {
                var tudo = presumido.Total - real.Total;
                frases.Add(Math.Abs(tudo) <= Indicador.Tolerancia ? "Nestas contas, o Lucro Presumido e o Lucro Real pagam o mesmo."
                    : $"Nestas contas, o Lucro {(tudo < 0 ? "Presumido" : "Real")} paga menos que o Lucro {(tudo < 0 ? "Real" : "Presumido")}: {FormatoBr.Reais(Math.Abs(tudo))} por mês.");
                return frases;
            }
            frases.Add(Math.Abs(diferenca) <= Indicador.Tolerancia ? Empate
                : $"Lucro {(diferenca < 0 ? "Presumido" : "Real")} tem {FormatoBr.Reais(Math.Abs(diferenca))} a menos que o Lucro {(diferenca < 0 ? "Real" : "Presumido")} nesses impostos.");
        }
        return frases;
    }
}
