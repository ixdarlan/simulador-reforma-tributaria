using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

public sealed record LinhaDoQuadro(string Titulo, IReadOnlyList<string> Celulas, bool Forte = false, bool Separada = false);

/// <summary>Uma tabela pronta para a tela: tudo já é texto.</summary>
public sealed record Quadro(IReadOnlyList<string> Colunas, IReadOnlyList<LinhaDoQuadro> Linhas, bool UltimaColunaEmApoio = false)
{
    /// <summary>Hoje, o período escolhido e a situação de cada imposto nele.</summary>
    public static Quadro DosImpostos(Resultado r, string periodo)
    {
        var t = TabelaDoResultado.Montar(r, periodo);
        return new([.. t.Colunas, "Situação"], [.. Montar(t, (linha, celulas) =>
            [.. celulas, linha.Tipo is TipoDeLinha.Tributo && linha.Situacoes[1] is { } s ? s.Nome() : ""])], UltimaColunaEmApoio: true);
    }

    /// <summary>Todos os períodos, com a situação de cada um na última linha.</summary>
    public static Quadro DeTodos(Resultado r)
    {
        var t = TabelaDoResultado.Montar(r);
        return new(t.Colunas, [.. Montar(t, (_, celulas) => celulas), new("Situação", [.. t.SituacaoDasColunas.Select(s => s.Nome())], Separada: true)]);
    }

    public static Quadro DoComprador(Resultado r, string periodo)
    {
        CustoDoComprador[] custos = [r.Custos[0], .. r.Custos.Where(c => c.Periodo == periodo || c.Periodo == r.Periodos[^1].Periodo)];
        string[] Celulas(Func<CustoDoComprador, decimal> valor) => [.. custos.Select(c => FormatoBr.Numero(valor(c)))];
        return new([.. custos.Select(c => Textos.Curto(c.Periodo))],
        [
            new("Preço pago", Celulas(c => c.PrecoPago)),
            new("Créditos", Celulas(c => c.Creditos)),
            new("Custo final", Celulas(c => c.Custo), Forte: true, Separada: true),
        ]);
    }

    /// <summary>Quanto de cada R$ 100 do DAS vai para cada tributo.</summary>
    public static Quadro DoDas(Resultado r, string periodo)
    {
        Apuracao[] colunas = [r.Hoje, r.Periodos.First(p => p.Periodo == periodo), r.Periodos[^1]];
        colunas = [.. colunas.DistinctBy(a => a.Periodo)];
        (string Nome, Tributo[] Tributos)[] partes =
        [
            ("ICMS", [Tributo.Icms]), ("ISS", [Tributo.Iss]), ("IPI", [Tributo.Ipi]), ("PIS e Cofins", [Tributo.Pis, Tributo.Cofins]),
            ("CBS", [Tributo.Cbs]), ("IBS", [Tributo.IbsDoDas]), ("IRPJ e CSLL", [Tributo.Irpj, Tributo.Csll]), ("CPP", [Tributo.Cpp]),
        ];
        return new([.. colunas.Select(a => Textos.Curto(a.Periodo))],
            [.. partes.Where(p => colunas.Any(a => p.Tributos.Sum(a.Valor) != 0)).Select(p => new LinhaDoQuadro(p.Nome,
                [.. colunas.Select(a => p.Tributos.Sum(a.Valor) is var v && v == 0 || a.TotalTributos == 0
                    ? "—"
                    : FormatoBr.Numero(v / a.TotalTributos * 100) + "%")]))]);
    }

    private static IEnumerable<LinhaDoQuadro> Montar(TabelaDoResultado t, Func<LinhaDaTabela, IReadOnlyList<string>, IReadOnlyList<string>> completar) =>
        t.Linhas.Select(l => new LinhaDoQuadro(l.Titulo, completar(l, [.. t.Colunas.Select((_, c) => TabelaDoResultado.Escrever(l, c))]),
            Forte: l.Tipo == TipoDeLinha.Total, Separada: l.Titulo is "Total de impostos" or "Preço líquido"));
}
