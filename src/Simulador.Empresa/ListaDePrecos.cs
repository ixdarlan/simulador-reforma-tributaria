using Simulador.Empresa.Planilha;
using Simulador.Relatorio;

namespace Simulador.Empresa;

/// <param name="Codigo">NCM ou NBS, só os números. Nulo quando a linha não tem.</param>
/// <param name="Preco">O preço de uma unidade, o da etiqueta. Nulo quando a linha não tem um que se entenda.</param>
/// <param name="Icms">Nulo: a lista não diz, e vale o da venda aberta.</param>
public sealed record ProdutoDaLista(string Nome, string? Codigo, decimal? Preco, decimal? Icms)
{
    /// <summary>A célula do ICMS tem algo que não é uma alíquota.</summary>
    public bool IcmsIlegivel { get; init; }
}

/// <summary>Lê a lista de preços da loja: produto, NCM, preço unitário e, quando há, o ICMS.</summary>
public static class ListaDePrecos
{
    public const int Maximo = 2000;

    private const decimal MaiorAliquota = 40;
    private const string SemPreco = "Não achei a coluna do preço de venda. Copie o nome, o NCM e o preço de uma unidade de cada produto.";

    // "Valor do ICMS", "Preço de custo" e "Valor total" também são dinheiro, e não são a etiqueta.
    private static readonly string[] Dinheiro = ["preco", "precos", "valor", "vlr", "vl", "venda", "r$"];
    private static readonly string[] NaoEhEtiqueta =
        ["custo", "custos", "compra", "compras", "total", "totais", "desconto", "margem", "lucro", "frete", "icms", "iss", "ipi", "pis", "cofins", "st"];

    public static (IReadOnlyList<ProdutoDaLista> Produtos, IReadOnlyList<string> Avisos) Ler(string texto) => Ler(TextoEmLinhas.Ler(texto));

    public static (IReadOnlyList<ProdutoDaLista> Produtos, IReadOnlyList<string> Avisos) Ler(IReadOnlyList<LinhaDaPlanilha> linhas)
    {
        if (linhas.Count == 0)
        {
            return ([], []);
        }
        var palpite = Palpite.De(linhas, OndeColar.Cadastros);
        List<string> avisos = [];
        if (ColunaDoPreco(linhas, palpite, avisos) is not { } colunaDoPreco)
        {
            return ([], [SemPreco]);
        }
        string Na(LinhaDaPlanilha l, Campo campo) => palpite.Colunas.TryGetValue(campo, out var i) ? l.Na(i) : "";
        var dados = linhas.Skip(palpite.Titulo + 1).Where(l => l.Celulas.Any(c => c.Length > 0)).ToList();
        var aliquotas = dados.Select(l => FormatoBr.Ler(Na(l, Campo.Aliquota))).Where(a => a is > 0).ToList();
        // O Excel guarda 18% como 0,18.
        var fracao = aliquotas.Count > 0 && aliquotas.TrueForAll(a => a < 1);
        if (fracao)
        {
            avisos.Add("Li as alíquotas como fração: 0,18 é 18%.");
        }
        if (dados.Count > Maximo)
        {
            avisos.Add($"Os outros {dados.Count - Maximo} não couberam: são {Maximo} por vez.");
        }
        return ([.. dados.Take(Maximo).Select(l =>
        {
            var escrito = Na(l, Campo.Aliquota);
            var icms = FormatoBr.Ler(escrito) * (fracao ? 100 : 1);
            var errado = escrito.Length > 0 && icms is not (>= 0 and <= MaiorAliquota);
            var codigo = Na(l, Campo.Codigo).Replace(".", "", StringComparison.Ordinal).Trim();
            return new ProdutoDaLista(Na(l, Campo.Nome), codigo.Length > 0 ? codigo : null,
                FormatoBr.Ler(l.Na(colunaDoPreco)) is > 0 and var preco ? preco : null, errado ? null : icms)
            {
                IcmsIlegivel = errado,
            };
        })], avisos);
    }

    private static int? ColunaDoPreco(IReadOnlyList<LinhaDaPlanilha> linhas, Palpite palpite, List<string> avisos)
    {
        int? doPalpite = palpite.Colunas.TryGetValue(Campo.Valor, out var i) ? i : null;
        if (palpite.Titulo < 0)
        {
            return doPalpite;
        }
        var titulos = linhas[palpite.Titulo].Celulas;
        var emDinheiro = Enumerable.Range(0, titulos.Count).Where(c => Palpite.Palavras(titulos[c]).Any(Dinheiro.Contains)).ToList();
        var etiquetas = emDinheiro.Where(c => !Palpite.Palavras(titulos[c]).Any(NaoEhEtiqueta.Contains)).ToList();
        if (etiquetas.Count == 0)
        {
            return emDinheiro.Count > 0 ? null : doPalpite;
        }
        var escolhida = etiquetas.OrderByDescending(c => Palpite.Palavras(titulos[c]).Contains("venda")).First();
        if (emDinheiro.Count > 1)
        {
            avisos.Add($"Usei \"{Curto(titulos[escolhida])}\" como o preço.");
        }
        return escolhida;
    }

    private static string Curto(string titulo) => titulo.Length <= 60 ? titulo : $"{titulo[..60]}…";
}
