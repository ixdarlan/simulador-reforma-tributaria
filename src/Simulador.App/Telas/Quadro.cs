using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>Uma linha pronta para a tela. A fixa continua à vista quando a tabela rola, e a de apoio não entra na soma.</summary>
public sealed record LinhaDoQuadro(string Titulo, IReadOnlyList<string> Celulas, bool Forte = false, Situacao? Situacao = null, bool Fixa = false, bool Apoio = false);

/// <summary>Uma tabela pronta para a tela: tudo já é texto.</summary>
/// <param name="Titulo">O que a primeira coluna lista.</param>
/// <param name="ComSituacao">Tem a coluna da situação, com o símbolo e a palavra.</param>
/// <param name="Escolhida">Qual coluna é a do período escolhido, quando estão todos.</param>
public sealed record Quadro(IReadOnlyList<string> Colunas, IReadOnlyList<LinhaDoQuadro> Linhas, string Titulo = "", bool ComSituacao = false, int? Escolhida = null)
{
    /// <summary>O que mudou em cada imposto, de hoje para o período. O preço e o que sobra já estão nos números do alto.</summary>
    public static Quadro DosImpostos(Resultado r, string periodo)
    {
        static LinhaDoQuadro Linha(LinhaDaTabela l)
        {
            string[] valores = [TabelaDoResultado.Escrever(l, 0), TabelaDoResultado.Escrever(l, 1)];
            var total = l.Titulo == TabelaDoResultado.Total;
            return l.Titulo == TabelaDoResultado.Teste
                ? new(l.Titulo, [.. valores, ""], Apoio: true)
                : new(l.Titulo, [.. valores, FormatoBr.ComSinal((l.Valores[1] ?? 0) - (l.Valores[0] ?? 0))], Forte: total, Situacao: total ? null : l.Situacoes[1], Fixa: total);
        }
        var linhas = TabelaDoResultado.Montar(r, periodo).Linhas.Where(l => l.Tipo == TipoDeLinha.Tributo || l.Titulo is TabelaDoResultado.Total or TabelaDoResultado.Teste);
        return new([.. Cabecalho([CalculoHoje.Id, periodo]), "Diferença"], [.. linhas.Select(Linha)], "Tributo", ComSituacao: true);
    }

    /// <summary>Todos os períodos, com a situação de cada um na última linha. São dez colunas: o nome comprido encurta.</summary>
    public static Quadro DeTodos(Resultado r, string escolhido)
    {
        var t = TabelaDoResultado.Montar(r);
        LinhaDoQuadro Linha(LinhaDaTabela l) => new(
            l.Titulo switch { TabelaDoResultado.Fcp => "FCP", TabelaDoResultado.Percentual => "Imposto ÷ líquido", TabelaDoResultado.Teste => "Teste, fora do preço", _ => l.Titulo },
            [.. t.Colunas.Select((_, c) => TabelaDoResultado.Escrever(l, c))], Forte: l.Tipo == TipoDeLinha.Total, Fixa: l.Titulo == TabelaDoResultado.Total, Apoio: l.Titulo == TabelaDoResultado.Teste);
        return new(
            Cabecalho([CalculoHoje.Id, .. r.Periodos.Select(p => p.Periodo)]),
            [.. t.Linhas.Select(Linha), new("Situação", [.. t.SituacaoDasColunas.Select(s => s.Nome())], Apoio: true)],
            "Tributo",
            Escolhida: 1 + r.Periodos.ToList().FindIndex(p => p.Periodo == escolhido));
    }

    public static Quadro DoComprador(Resultado r, string periodo)
    {
        CustoDoComprador[] custos = [r.Custos[0], .. r.Custos.Where(c => c.Periodo == periodo || c.Periodo == r.Periodos[^1].Periodo)];
        string[] Celulas(Func<CustoDoComprador, decimal> valor) => [.. custos.Select(c => FormatoBr.Numero(valor(c)))];
        return new(Cabecalho(custos.Select(c => c.Periodo)),
        [
            new("Preço pago", Celulas(c => c.PrecoPago)),
            new("Créditos", Celulas(c => c.Creditos)),
            new("Custo final", Celulas(c => c.Custo), Forte: true),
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
        return new(Cabecalho(colunas.Select(a => a.Periodo)),
            [.. partes.Where(p => colunas.Any(a => p.Tributos.Sum(a.Valor) != 0)).Select(p => new LinhaDoQuadro(p.Nome,
                [.. colunas.Select(a => p.Tributos.Sum(a.Valor) is var v && v == 0 || a.TotalTributos == 0
                    ? "—"
                    : FormatoBr.Numero(v / a.TotalTributos * 100) + "%")]))]);
    }

    private static IReadOnlyList<string> Cabecalho(IEnumerable<string> periodos) => [.. periodos.Select(Textos.NaRegua)];
}
