using System.Text.RegularExpressions;
using Simulador.Relatorio;

namespace Simulador.Empresa;

/// <param name="Codigo">NCM ou NBS, só os números. Nulo quando a linha não tem.</param>
/// <param name="Aliquota">A de ICMS ou de ISS, quando veio.</param>
public sealed record LinhaColada(string Nome, string? Codigo, decimal Valor, decimal? Aliquota);

/// <summary>Lê o que a pessoa copiou de uma planilha: nome, código, valor e alíquota, em qualquer ordem.</summary>
public static partial class Colagem
{
    private const string ComAcento = "áàâãéêíóôõúüç", SemEle = "aaaaeeiooouuc";
    private const int Ncm = 8, Nbs = 9;
    private const decimal MaiorValor = 999_999_999.99m, MaiorAliquota = 40;

    private enum Coluna { Nome, Codigo, Valor, Aliquota }

    // O nome da coluna, sem acento e em minúsculas, começa com uma destas palavras.
    private static readonly (Coluna Coluna, string[] Palavras)[] Cabecalhos =
    [
        (Coluna.Codigo, ["ncm", "nbs", "codigo", "cod"]),
        (Coluna.Aliquota, ["aliquota", "icms", "iss", "%"]),
        (Coluna.Valor, ["valor", "venda", "compra", "total", "faturamento", "receita", "r$"]),
        (Coluna.Nome, ["nome", "produto", "descricao", "item", "servico", "despesa", "mercadoria"]),
    ];

    /// <summary>Linha que não dá para entender fica de fora, e os problemas dizem qual e por quê.</summary>
    public static (IReadOnlyList<LinhaColada> Linhas, IReadOnlyList<string> Problemas) Ler(string texto)
    {
        var separador = texto.Contains('\t', StringComparison.Ordinal) ? '\t' : ';';
        var linhas = texto.Split('\n').Select((l, i) => (Numero: i + 1, Celulas: l.Split(separador).Select(Limpar).ToArray()))
            .Where(l => l.Celulas.Any(c => c.Length > 0)).ToList();
        if (linhas.Count == 0)
        {
            return ([], []);
        }
        var colunas = PeloCabecalho(linhas[0].Celulas);
        if (colunas is not null)
        {
            linhas.RemoveAt(0);
        }
        colunas ??= PeloConteudo([.. linhas.Select(l => l.Celulas)]);
        if (!colunas.ContainsKey(Coluna.Valor))
        {
            return ([], ["Não achei a coluna do valor. Copie do Excel ao menos o nome e o valor de cada linha."]);
        }

        List<LinhaColada> lidas = [];
        List<string> problemas = [];
        foreach (var (numero, celulas) in linhas)
        {
            string Na(Coluna c) => colunas.TryGetValue(c, out var i) && i < celulas.Length ? celulas[i] : "";
            void Problema(string qual) => problemas.Add($"Linha {numero}: {qual}");
            var nome = Na(Coluna.Nome);
            if (SemAcento(nome) is "total" or "total geral" or "soma")
            {
                Problema("é o total, e ficou de fora.");
                continue;
            }
            if (FormatoBr.Ler(Na(Coluna.Valor)) is not { } valor)
            {
                Problema(Na(Coluna.Valor).Length == 0 ? "está sem valor." : $"não entendi o valor \"{Na(Coluna.Valor)}\".");
                continue;
            }
            if (valor is <= 0 or > MaiorValor)
            {
                Problema(valor <= 0 ? "o valor precisa ser maior que zero." : "o valor passa de R$ 999.999.999,99.");
                continue;
            }
            var aliquota = Na(Coluna.Aliquota) is { Length: > 0 } a ? FormatoBr.Ler(a) : null;
            if (aliquota is < 0 or > MaiorAliquota || (aliquota is null && Na(Coluna.Aliquota).Length > 0))
            {
                Problema($"não usei a alíquota \"{Na(Coluna.Aliquota)}\".");
                aliquota = null;
            }
            lidas.Add(new(nome, Codigo(Na(Coluna.Codigo), Problema), decimal.Round(valor, 2, MidpointRounding.ToEven), aliquota));
        }
        return (lidas, problemas);
    }

    private static string? Codigo(string celula, Action<string> problema)
    {
        var numeros = SoNumeros(celula);
        switch (numeros.Length)
        {
            case Ncm or Nbs:
                return numeros;
            // O Excel trata o código como número e apaga o zero da frente.
            case Ncm - 1:
                problema($"li o código {celula} como 0{numeros}. O Excel apaga o zero da frente.");
                return "0" + numeros;
            case 0 when celula.Length == 0:
                return null;
            default:
                problema($"não entendi o código \"{celula}\". O NCM tem 8 números, e a NBS, 9.");
                return null;
        }
    }

    /// <summary>Nulo quando a primeira linha já é um produto.</summary>
    private static Dictionary<Coluna, int>? PeloCabecalho(string[] celulas)
    {
        if (celulas.Any(c => FormatoBr.Ler(c) is not null))
        {
            return null;
        }
        var achadas = new Dictionary<Coluna, int>();
        for (var i = 0; i < celulas.Length; i++)
        {
            var titulo = SemAcento(celulas[i]);
            foreach (var (coluna, palavras) in Cabecalhos)
            {
                if (palavras.Any(p => titulo.StartsWith(p, StringComparison.Ordinal)))
                {
                    achadas.TryAdd(coluna, i);
                    break;
                }
            }
        }
        return achadas.Count > 0 ? achadas : null;
    }

    private static Dictionary<Coluna, int> PeloConteudo(string[][] linhas)
    {
        var achadas = new Dictionary<Coluna, int>();
        var total = linhas.Max(l => l.Length);
        List<string> Da(int coluna) => [.. linhas.Where(l => coluna < l.Length && l[coluna].Length > 0).Select(l => l[coluna])];
        bool Maioria(int coluna, Func<string, bool> serve) => Da(coluna) is { Count: > 0 } c && c.Count(serve) * 2 > c.Count;
        List<int> Livres() => [.. Enumerable.Range(0, total).Where(i => !achadas.ContainsValue(i))];

        var numericas = Livres().Where(i => Maioria(i, c => FormatoBr.Ler(c) is not null)).ToList();
        // "7129090" também é um valor: sem ponto, só é código quando há outra coluna para o valor.
        if (Livres().FindIndex(i => Maioria(i, c => ComPontos().IsMatch(c)) || (numericas.Count > 1 && Maioria(i, c => Corrido().IsMatch(c)))) is >= 0 and var codigo)
        {
            achadas[Coluna.Codigo] = codigo;
            numericas.Remove(codigo);
        }
        if (numericas.Count > 1 && numericas.Find(i => Da(i).All(c => FormatoBr.Ler(c) is null or (>= 0 and <= MaiorAliquota))) is var aliquota
            && Da(aliquota).All(c => FormatoBr.Ler(c) is null or (>= 0 and <= MaiorAliquota)))
        {
            achadas[Coluna.Aliquota] = aliquota;
            numericas.Remove(aliquota);
        }
        if (numericas.Count > 0)
        {
            achadas[Coluna.Valor] = numericas.MaxBy(i => Da(i).Sum(c => FormatoBr.Ler(c) ?? 0));
        }
        if (Livres().Where(i => Maioria(i, c => c.Any(char.IsLetter))).ToList() is { Count: > 0 } nomes)
        {
            achadas[Coluna.Nome] = nomes[0];
        }
        return achadas;
    }

    private static string Limpar(string celula) => celula.Replace('\u00a0', ' ').Trim().Trim('"').Trim();

    private static string SoNumeros(string texto) => string.Concat(texto.Where(char.IsAsciiDigit));

    // Sem as culturas do Windows, o Normalize não separa o acento da letra.
    private static string SemAcento(string texto) =>
        string.Concat(texto.ToLowerInvariant().Select(c => ComAcento.IndexOf(c) is >= 0 and var i ? SemEle[i] : c));

    // NCM: 3924.10.00. NBS: 1.0101.10.00.
    [GeneratedRegex(@"^(\d{3,4}\.\d{2}\.\d{2}|\d\.\d{4}\.\d{2}\.\d{2})$")]
    private static partial Regex ComPontos();

    [GeneratedRegex(@"^\d{7,9}$")]
    private static partial Regex Corrido();
}
