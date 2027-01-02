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

    private const string SemTitulos = "Há mais de uma coluna de números, e não sei qual é o preço. Copie também a linha dos títulos.";

    // "Valor do ICMS", "Preço de custo" e "Valor total" também são dinheiro, e não são a etiqueta.
    private static readonly string[] Dinheiro = ["preco", "precos", "valor", "vlr", "vl", "venda", "r$"];
    private static readonly string[] NaoEhEtiqueta =
        ["custo", "custos", "compra", "compras", "total", "totais", "subtotal", "vendido", "vendidos", "vendida", "vendidas", "faturamento", "receita",
            "desconto", "margem", "lucro", "frete", "icms", "iss", "ipi", "pis", "cofins", "st"];

    public static (IReadOnlyList<ProdutoDaLista> Produtos, IReadOnlyList<string> Avisos) Ler(string texto) => Ler(TextoEmLinhas.Ler(texto));

    public static (IReadOnlyList<ProdutoDaLista> Produtos, IReadOnlyList<string> Avisos) Ler(IReadOnlyList<LinhaDaPlanilha> linhas)
    {
        if (linhas.Count == 0)
        {
            return ([], []);
        }
        var palpite = Palpite.De(linhas, OndeColar.Cadastros);
        List<string> avisos = [];
        var (coluna, recusa) = ColunaDoPreco(linhas, palpite, avisos);
        if (coluna is not { } colunaDoPreco)
        {
            return ([], [recusa]);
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
            // Só a fração é multiplicada: um número absurdo vezes 100 não cabe no decimal.
            var icms = FormatoBr.Ler(escrito);
            if (fracao && icms is > 0 and < 1)
            {
                icms *= 100;
            }
            var errado = escrito.Length > 0 && icms is not (>= 0 and <= MaiorAliquota);
            var codigo = Na(l, Campo.Codigo).Replace(".", "", StringComparison.Ordinal).Trim();
            return new ProdutoDaLista(Na(l, Campo.Nome), codigo.Length > 0 ? codigo : null,
                FormatoBr.Ler(l.Na(colunaDoPreco)) is > 0 and var preco ? preco : null, errado ? null : icms)
            {
                IcmsIlegivel = errado,
            };
        })], avisos);
    }

    // Um preço errado vira etiqueta: na dúvida entre o de uma unidade e o total da linha, a lista não entra.
    private static (int? Coluna, string Recusa) ColunaDoPreco(IReadOnlyList<LinhaDaPlanilha> linhas, Palpite palpite, List<string> avisos)
    {
        int? doPalpite = palpite.Colunas.TryGetValue(Campo.Valor, out var i) ? i : null;
        if (palpite.Titulo < 0)
        {
            return MaisDeUmNumero(linhas, palpite) ? (null, SemTitulos) : (doPalpite, SemPreco);
        }
        var titulos = linhas[palpite.Titulo].Celulas;
        string[] Palavras(int c) => Palpite.Palavras(titulos[c]);
        var emDinheiro = Enumerable.Range(0, titulos.Count).Where(c => Palavras(c).Any(Dinheiro.Contains)).ToList();
        var etiquetas = emDinheiro.Where(c => !Palavras(c).Any(NaoEhEtiqueta.Contains)).ToList();
        var temQuantidade = Enumerable.Range(0, titulos.Count).Any(c => EhQuantidade(Palavras(c)));
        if (etiquetas.Count == 0)
        {
            return (emDinheiro.Count > 0 || temQuantidade ? null : doPalpite, SemPreco);
        }
        // O de uma unidade vence "preço", que vence "venda".
        var escolhida = etiquetas.OrderByDescending(c => (EhDeUmaUnidade(Palavras(c)) ? 4 : 0) + (EhPreco(Palavras(c)) ? 2 : 0) + (Palavras(c).Contains("venda") ? 1 : 0)).First();
        if (temQuantidade && !EhDeUmaUnidade(Palavras(escolhida)) && !EhPreco(Palavras(escolhida)))
        {
            return (null, $"\"{Curto(titulos[escolhida])}\" pode ser o total da linha, porque a lista tem quantidade. Use uma coluna com o preço de uma unidade.");
        }
        if (emDinheiro.Count > 1)
        {
            avisos.Add($"Usei \"{Curto(titulos[escolhida])}\" como o preço.");
        }
        return (escolhida, "");
    }

    private static bool EhPreco(string[] palavras) => palavras.Contains("preco") || palavras.Contains("precos");

    private static bool EhDeUmaUnidade(string[] palavras) => palavras.Any(p => p is "un" or "und" or "unid" or "unidade" || p.StartsWith("unit", StringComparison.Ordinal));

    private static bool EhQuantidade(string[] palavras) => palavras.Length > 0 && !palavras.Any(Dinheiro.Contains)
        && (palavras[0] is "qtd" or "qtde" or "qte" or "estoque" or "unidades" || palavras[0].StartsWith("quant", StringComparison.Ordinal));

    // Sem os títulos, uma quantidade e um preço são só dois números.
    private static bool MaisDeUmNumero(IReadOnlyList<LinhaDaPlanilha> linhas, Palpite palpite)
    {
        var usadas = palpite.Colunas.Where(x => x.Key is Campo.Codigo or Campo.Aliquota).Select(x => x.Value).ToHashSet();
        return Enumerable.Range(0, linhas.Max(l => l.Celulas.Count)).Count(c => !usadas.Contains(c)
            && linhas.Select(l => l.Na(c)).Where(x => x.Length > 0).ToList() is { Count: > 0 } celulas
            && celulas.Count(x => FormatoBr.Ler(x) is not null) * 2 > celulas.Count) > 1;
    }

    private static string Curto(string titulo) => titulo.Length <= 60 ? titulo : $"{titulo[..60]}…";
}
