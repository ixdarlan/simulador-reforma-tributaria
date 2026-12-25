using Simulador.Motor;

namespace Simulador.Relatorio;

public enum TipoDeLinha { Tributo, Total, Preco, Percentual }

/// <summary>Uma linha da tabela: um valor por coluna. Nulo onde o tributo não existe.</summary>
/// <param name="Ids">As linhas da memória que, somadas, dão o valor.</param>
public sealed record LinhaDaTabela(string Titulo, TipoDeLinha Tipo, IReadOnlyList<decimal?> Valores, IReadOnlyList<Situacao?> Situacoes, IReadOnlyList<string> Ids);

/// <summary>A mesma tabela na tela, no PDF, no CSV e na linha de comando.</summary>
public sealed record TabelaDoResultado(IReadOnlyList<string> Colunas, IReadOnlyList<Situacao> SituacaoDasColunas, IReadOnlyList<LinhaDaTabela> Linhas)
{
    public const string Fcp = "Combate à pobreza (FCP)";
    public const string Total = "Total de impostos";
    public const string Percentual = "Imposto sobre o preço líquido";
    public const string Teste = "CBS e IBS de teste, fora do preço";

    private static readonly (string Titulo, Tributo[] Tributos)[] Grupos =
    [
        ("IPI", [Tributo.Ipi]),
        ("ICMS", [Tributo.Icms]),
        ("DIFAL do destino", [Tributo.Difal]),
        (Fcp, [Tributo.Fcp]),
        ("ISS", [Tributo.Iss]),
        ("PIS e Cofins", [Tributo.Pis, Tributo.Cofins]),
        ("Seletivo", [Tributo.Seletivo]),
        ("CBS", [Tributo.Cbs]),
        ("IBS", [Tributo.IbsEstado, Tributo.IbsMunicipio, Tributo.IbsDoDas]),
        ("IRPJ, CSLL e CPP", [Tributo.Irpj, Tributo.Csll, Tributo.Cpp]),
    ];

    /// <summary>Hoje e os períodos pedidos. Sem pedir nenhum, vão todos.</summary>
    public static TabelaDoResultado Montar(Resultado r, params string[] periodos)
    {
        Apuracao[] colunas = [r.Hoje, .. r.Periodos.Where(p => periodos.Length == 0 || periodos.Contains(p.Periodo))];
        var linhas = new List<LinhaDaTabela>();
        foreach (var (titulo, tributos) in Grupos)
        {
            decimal?[] valores = [.. colunas.Select(a => tributos.Any(a.Tributos.ContainsKey) ? tributos.Sum(a.Valor) : (decimal?)null)];
            if (valores.Any(v => v is not null and not 0))
            {
                linhas.Add(new(titulo, TipoDeLinha.Tributo, valores,
                    [.. colunas.Select(a => tributos.Where(a.Situacoes.ContainsKey).Select(t => (Situacao?)a.Situacoes[t]).Max())], [.. tributos.Select(Memoria.IdDe)]));
            }
        }
        Situacao?[] daColuna = [.. colunas.Select(a => (Situacao?)a.Situacao)];
        linhas.Add(new(Total, TipoDeLinha.Total, [.. colunas.Select(a => (decimal?)a.TotalTributos)], daColuna, ["total"]));
        linhas.Add(new("Preço líquido", TipoDeLinha.Preco, [.. colunas.Select(a => (decimal?)a.PrecoLiquido)], daColuna, ["precoLiquido"]));
        linhas.Add(new("Preço final", TipoDeLinha.Total, [.. colunas.Select(a => (decimal?)a.PrecoFinal)], daColuna, ["precoFinal"]));
        linhas.Add(new(Percentual, TipoDeLinha.Percentual,
            [.. colunas.Select(a => a.Memoria.FirstOrDefault(l => l.Id == "percentual")?.Valor)], daColuna, ["percentual"]));

        string[] doTeste = ["cbsTeste", "ibsTeste"];
        decimal?[] teste = [.. colunas.Select(a => a.Memoria.Where(l => doTeste.Contains(l.Id)).Sum(l => l.Valor) is var v && v != 0 ? v : (decimal?)null)];
        if (teste.Any(v => v is not null))
        {
            linhas.Add(new(Teste, TipoDeLinha.Preco, teste, [.. teste.Select(v => v is null ? null : (Situacao?)Situacao.Oficial)], doTeste));
        }
        return new([.. colunas.Select(a => Textos.Curto(a.Periodo))], [.. colunas.Select(a => a.Situacao)], linhas);
    }

    public static string Escrever(LinhaDaTabela linha, int coluna) => linha.Valores[coluna] switch
    {
        null => "—",
        { } v when linha.Tipo == TipoDeLinha.Percentual => FormatoBr.Aliquota(v) + "%",
        { } v => FormatoBr.Numero(v),
    };
}
