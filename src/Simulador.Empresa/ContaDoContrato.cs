using Simulador.Motor;
using Simulador.Relatorio;
using static Simulador.Motor.Operando;

namespace Simulador.Empresa;

/// <param name="Meses">Quantos meses do contrato caem neste período.</param>
/// <param name="PrecoIgual">O preço do mês que deixa sobrar, para quem vende, o mesmo que hoje.</param>
/// <param name="SobraTravada">O que sobra para quem vende, sem os impostos, com o preço de hoje.</param>
public sealed record ContratoNoPeriodo(string Periodo, int Meses, decimal PrecoIgual, decimal SobraTravada, Situacao Situacao);

/// <summary>Um preço combinado, mês a mês, até o fim do contrato.</summary>
public sealed class ContaDoContrato
{
    private readonly List<CalculoDaEmpresa.Linha> _repassando, _travado;
    private readonly ITabelas _tabelas;

    private ContaDoContrato(Grupo contrato, DadosDaEmpresa empresa, List<CalculoDaEmpresa.Linha> repassando, List<CalculoDaEmpresa.Linha> travado, IReadOnlyList<ContratoNoPeriodo> periodos, ITabelas t)
    {
        Empresa = empresa;
        (Contrato, _repassando, _travado, Periodos, _tabelas) = (contrato, repassando, travado, periodos, t);
        (PrecoDeHoje, SobraDeHoje) = (repassando[0].Preco, repassando[0].Fica);
    }

    public Grupo Contrato { get; }

    public DadosDaEmpresa Empresa { get; }

    /// <summary>A venda do contrato é revenda de um monofásico: o PDF precisa dizer a leitura do corte que valeu.</summary>
    public bool RevendeMonofasico { get; private init; }

    public decimal PrecoDeHoje { get; }

    public decimal SobraDeHoje { get; }

    public IReadOnlyList<ContratoNoPeriodo> Periodos { get; }

    /// <summary>Quanto o preço precisa subir, somado até o fim. Negativo quando pode cair.</summary>
    public decimal ACobrar => Periodos.Sum(ACobrarEm);

    /// <summary>Quanto deixa de sobrar com o preço travado, somado até o fim.</summary>
    public decimal AMenos => Periodos.Sum(AMenosEm);

    public decimal ACobrarEm(ContratoNoPeriodo p) => p.Meses * (p.PrecoIgual - PrecoDeHoje);

    public decimal AMenosEm(ContratoNoPeriodo p) => p.Meses * (SobraDeHoje - p.SobraTravada);

    /// <summary>O contrato precisa ter conta: quem chama confere antes.</summary>
    public static ContaDoContrato Calcular(Grupo contrato, DadosDaEmpresa e, Hipoteses h, ITabelas t)
    {
        var g = CalculoDaEmpresa.ParaAConta(contrato, e, t);
        // Na compra, quem vende é o fornecedor: o Simples por fora desta empresa não é o dele.
        var quemVende = g.Area == Area.ContratosDeCompra ? e with { PorForaDoDas = false } : e;
        var repassando = CalculoDaEmpresa.DaVenda(g, quemVende, h with { Preco = HipoteseDePreco.RepassarTudo }, t);
        var travado = CalculoDaEmpresa.DaVenda(g, quemVende, h with { Preco = HipoteseDePreco.SegurarPreco }, t);
        var periodos = t.Periodos(h.InicioDaCobranca);
        var meses = Meses(g.Vigencia!, periodos);
        return new(g, e, repassando, travado, [.. periodos.Select((p, i) =>
            new ContratoNoPeriodo(p.Id, meses[i], repassando[i + 1].Preco, travado[i + 1].Fica, repassando[i + 1].Situacao > travado[i + 1].Situacao ? repassando[i + 1].Situacao : travado[i + 1].Situacao))], t)
        {
            RevendeMonofasico = Comparador.AvisosDaEmpresa(g.Operacao, h, t).Any(a => a.Codigo == "monofasico-revenda"),
        };
    }

    /// <summary>Cada mês é do período em que ele começa. Depois do último, vale a regra dele.</summary>
    internal static int[] Meses(Vigencia v, IReadOnlyList<Periodo> periodos)
    {
        var meses = new int[periodos.Count];
        for (var i = 0; i < periodos.Count; i++)
        {
            var de = Maior(Primeiro(v.Inicio), Primeiro(periodos[i].Inicio));
            var ate = i == periodos.Count - 1 ? Primeiro(v.Fim) : Menor(Primeiro(v.Fim), Primeiro(periodos[i].Fim));
            meses[i] = Math.Max(0, (ate.Year - de.Year) * 12 + ate.Month - de.Month + 1);
        }
        return meses;

        static DateOnly Primeiro(DateOnly dia) => new(dia.Year, dia.Month, 1);
        static DateOnly Maior(DateOnly a, DateOnly b) => a > b ? a : b;
        static DateOnly Menor(DateOnly a, DateOnly b) => a < b ? a : b;
    }

    /// <summary>A conta do mês com o preço novo, ou com o travado.</summary>
    public IReadOnlyList<LinhaDeMemoria> MemoriaDoMes(string periodo, bool travado) => (travado ? _travado : _repassando)[Indice(periodo)].Memoria;

    /// <summary>O crédito e o custo de quem compra. Vazia para quem não toma crédito: o custo é o preço.</summary>
    public IReadOnlyList<LinhaDeMemoria> MemoriaDoComprador(string periodo, bool travado) => (travado ? _travado : _repassando)[Indice(periodo)].MemoriaDoComprador;

    /// <summary>Do mês ao total: quanto cada período pesa.</summary>
    public IReadOnlyList<LinhaDeMemoria> MemoriaDoTotal()
    {
        var m = new Memoria();
        IReadOnlyList<Fonte> metodo = [_tabelas.Norma("metodo")];
        var pior = Periodos.Where(p => p.Meses > 0).Select(p => p.Situacao).DefaultIfEmpty(Situacao.Oficial).Max();
        foreach (var p in Periodos.Where(p => p.Meses > 0))
        {
            var nome = Textos.NaRegua(p.Periodo);
            m.Registrar($"aCobrar.{p.Periodo}", $"A mais no preço, {nome}", $"({{0}} − {{1}}) × {p.Meses}", [Reais("preço para sobrar o mesmo", p.PrecoIgual), Reais("preço de hoje", PrecoDeHoje)], ACobrarEm(p), p.Situacao, metodo);
            m.Registrar($"aMenos.{p.Periodo}", $"A menos na sobra, {nome}", $"({{0}} − {{1}}) × {p.Meses}", [Reais("sobra de hoje", SobraDeHoje), Reais("sobra com o preço travado", p.SobraTravada)], AMenosEm(p), p.Situacao, metodo);
        }
        m.Somar("aCobrar", "A mais no preço, até o fim", Periodos.Select(p => Reais(Textos.NaRegua(p.Periodo), ACobrarEm(p))), "nada", pior, metodo);
        m.Somar("aMenos", "A menos na sobra, até o fim", Periodos.Select(p => Reais(Textos.NaRegua(p.Periodo), AMenosEm(p))), "nada", pior, metodo);
        return m.Linhas;
    }

    private int Indice(string periodo) => periodo == CalculoHoje.Id ? 0 : 1 + Periodos.ToList().FindIndex(p => p.Periodo == periodo);
}
