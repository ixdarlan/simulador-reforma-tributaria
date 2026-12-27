using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>A conta que um número abre: o período dela e as linhas que, somadas, dão o número.</summary>
public sealed record ContaPedida(string Periodo, IReadOnlyList<string> Ids)
{
    /// <summary>De quem é a conta, quando há mais de uma por período: a proposta A, a venda B.</summary>
    public string Dona { get; init; } = "";

    public bool Equals(ContaPedida? outra) => outra is not null && (Periodo, Dona) == (outra.Periodo, outra.Dona) && Ids.SequenceEqual(outra.Ids);

    public override int GetHashCode() => HashCode.Combine(Periodo, Ids.Count);
}

/// <summary>Uma linha pronta para a tela. A fixa continua à vista quando a tabela rola, e a de apoio não entra na soma.</summary>
public sealed record LinhaDoQuadro(string Titulo, IReadOnlyList<string> Celulas, bool Forte = false, Situacao? Situacao = null, bool Fixa = false, bool Apoio = false)
{
    /// <summary>As linhas da memória que dão os números desta. Sem elas, os números não abrem nada.</summary>
    public IReadOnlyList<string> IdsDaMemoria { get; init; } = [];

    /// <summary>De quem são esses números, quando a tabela tem mais de uma conta.</summary>
    public string Dona { get; init; } = "";

    /// <summary>A conta de cada número, quando eles não são todos da mesma. Nula no que não abre nada.</summary>
    public IReadOnlyList<ContaPedida?> Contas { get; init; } = [];

    /// <summary>O que se lê na coluna de texto.</summary>
    public string Texto { get; init; } = "";
}

/// <summary>Uma tabela pronta para a tela: tudo já é texto.</summary>
/// <param name="Titulo">O que a primeira coluna lista.</param>
/// <param name="ComSituacao">Tem a coluna da situação, com o símbolo e a palavra.</param>
/// <param name="Escolhida">Qual coluna é a do período escolhido, quando estão todos.</param>
public sealed record Quadro(IReadOnlyList<string> Colunas, IReadOnlyList<LinhaDoQuadro> Linhas, string Titulo = "", bool ComSituacao = false, int? Escolhida = null)
{
    public const string Nada = "—";

    /// <summary>O período de cada coluna. A da diferença não tem o dela.</summary>
    public IReadOnlyList<string> Periodos { get; init; } = [];

    /// <summary>O nome da última coluna, quando ela é de texto. Vazio quando não há.</summary>
    public string TituloDoTexto { get; init; } = "";

    /// <summary>As linhas na ordem da planilha, em blocos: cada um traz todos os períodos. Vazio quando é a ordem da tela.</summary>
    public IReadOnlyList<IReadOnlyList<LinhaDoQuadro>> BlocosDaPlanilha { get; init; } = [];

    /// <summary>A conta do número que está ali. Nulo quando não há número.</summary>
    public ContaPedida? Conta(int linha, int coluna)
    {
        var l = Linhas[linha];
        if (l.Contas.Count > 0)
        {
            return l.Contas[coluna];
        }
        bool TemNumero(int c) => l.Celulas[c] is not ("" or Nada);
        if (l.IdsDaMemoria.Count == 0 || !TemNumero(coluna))
        {
            return null;
        }
        // A diferença abre a conta do período. Se o tributo já acabou, só existe a de hoje.
        return new(Periodos[coluna < Periodos.Count ? coluna : TemNumero(1) ? 1 : 0], l.IdsDaMemoria) { Dona = l.Dona };
    }

    /// <summary>O que mudou em cada imposto, de hoje para o período. O preço e o que sobra já estão nos números do alto.</summary>
    public static Quadro DosImpostos(Resultado r, string periodo)
    {
        static LinhaDoQuadro Linha(LinhaDaTabela l)
        {
            string[] valores = [TabelaDoResultado.Escrever(l, 0), TabelaDoResultado.Escrever(l, 1)];
            var total = l.Titulo == TabelaDoResultado.Total;
            LinhaDoQuadro linha = l.Titulo == TabelaDoResultado.Teste
                ? new(l.Titulo, [.. valores, ""], Apoio: true)
                : new(l.Titulo, [.. valores, FormatoBr.ComSinal((l.Valores[1] ?? 0) - (l.Valores[0] ?? 0))], Forte: total, Situacao: total ? null : l.Situacoes[1], Fixa: total);
            return linha with { IdsDaMemoria = l.Ids };
        }
        var linhas = TabelaDoResultado.Montar(r, periodo).Linhas.Where(l => l.Tipo == TipoDeLinha.Tributo || l.Titulo is TabelaDoResultado.Total or TabelaDoResultado.Teste);
        string[] periodos = [CalculoHoje.Id, periodo];
        return new([.. Cabecalho(periodos), "Diferença"], [.. linhas.Select(Linha)], "Tributo", ComSituacao: true) { Periodos = periodos };
    }

    /// <summary>Todos os períodos, com a situação de cada um na última linha. São dez colunas: o nome comprido encurta.</summary>
    public static Quadro DeTodos(Resultado r, string escolhido)
    {
        var t = TabelaDoResultado.Montar(r);
        LinhaDoQuadro Linha(LinhaDaTabela l) => new(
            l.Titulo switch { TabelaDoResultado.Fcp => "FCP", TabelaDoResultado.Percentual => "Imposto ÷ líquido", TabelaDoResultado.Teste => "Teste, fora do preço", _ => l.Titulo },
            [.. t.Colunas.Select((_, c) => TabelaDoResultado.Escrever(l, c))], Forte: l.Tipo == TipoDeLinha.Total, Fixa: l.Titulo == TabelaDoResultado.Total, Apoio: l.Titulo == TabelaDoResultado.Teste)
        {
            IdsDaMemoria = l.Ids,
        };
        string[] periodos = [CalculoHoje.Id, .. r.Periodos.Select(p => p.Periodo)];
        return new(
            Cabecalho(periodos),
            [.. t.Linhas.Select(Linha), new("Situação", [.. t.SituacaoDasColunas.Select(s => s.Nome())], Apoio: true)],
            "Tributo",
            Escolhida: Array.IndexOf(periodos, escolhido))
        {
            Periodos = periodos,
        };
    }

    /// <summary>Quem não toma crédito não tem conta de crédito: o custo é o próprio preço.</summary>
    public static Quadro DoComprador(Resultado r, string periodo)
    {
        CustoDoComprador[] custos = [r.Custos[0], .. r.Custos.Where(c => c.Periodo == periodo || c.Periodo == r.Periodos[^1].Periodo)];
        var toma = custos[0].Memoria.Count > 0;
        string[] Celulas(Func<CustoDoComprador, decimal> valor) => [.. custos.Select(c => FormatoBr.Numero(valor(c)))];
        string[] periodos = [.. custos.Select(c => c.Periodo)];
        return new(Cabecalho(periodos),
        [
            new("Preço pago", Celulas(c => c.PrecoPago)) { IdsDaMemoria = ["precoFinal"] },
            new("Créditos", toma ? Celulas(c => c.Creditos) : [.. custos.Select(_ => Nada)]) { IdsDaMemoria = ["creditos"] },
            new("Custo final", Celulas(c => c.Custo), Forte: true) { IdsDaMemoria = [toma ? "custo" : "precoFinal"] },
        ])
        {
            Periodos = periodos,
        };
    }

    /// <summary>Quanto de cada R$ 100 do DAS vai para cada tributo. A conta que se abre é a do tributo, em reais.</summary>
    public static Quadro DoDas(Resultado r, string periodo)
    {
        Apuracao[] colunas = [r.Hoje, r.Periodos.First(p => p.Periodo == periodo), r.Periodos[^1]];
        colunas = [.. colunas.DistinctBy(a => a.Periodo)];
        (string Nome, Tributo[] Tributos)[] partes =
        [
            ("ICMS", [Tributo.Icms]), ("ISS", [Tributo.Iss]), ("IPI", [Tributo.Ipi]), ("PIS e Cofins", [Tributo.Pis, Tributo.Cofins]),
            ("CBS", [Tributo.Cbs]), ("IBS", [Tributo.IbsDoDas]), ("IRPJ e CSLL", [Tributo.Irpj, Tributo.Csll]), ("CPP", [Tributo.Cpp]),
        ];
        string[] periodos = [.. colunas.Select(a => a.Periodo)];
        return new(Cabecalho(periodos),
            [.. partes.Where(p => colunas.Any(a => p.Tributos.Sum(a.Valor) != 0)).Select(p => new LinhaDoQuadro(p.Nome,
                [.. colunas.Select(a => p.Tributos.Sum(a.Valor) is var v && v == 0 || a.TotalTributos == 0
                    ? Nada
                    : FormatoBr.Numero(v / a.TotalTributos * 100) + "%")])
            {
                IdsDaMemoria = [.. p.Tributos.Select(Memoria.IdDe)],
            })])
        {
            Periodos = periodos,
        };
    }

    private static IReadOnlyList<string> Cabecalho(IEnumerable<string> periodos) => [.. periodos.Select(Textos.NaRegua)];
}
