using System.Text.RegularExpressions;
using Simulador.Relatorio;

namespace Simulador.Empresa.Planilha;

/// <summary>A lista que vai receber a planilha.</summary>
public enum OndeColar { Vendas, Compras, Estoque, Bens, Contratos, Cadastros }

/// <summary>O que uma coluna pode ser.</summary>
public enum Campo { Nome, Codigo, Valor, Aliquota, Tipo, Inicio, Fim, Cst, Cfop }

/// <summary>Que coluna é o quê, pelos títulos ou, sem eles, pelo que está escrito embaixo.</summary>
/// <param name="Titulo">Onde estão os títulos, entre as linhas lidas. −1 sem títulos.</param>
/// <param name="Avisos">O que foi escolhido entre duas possibilidades.</param>
/// <param name="Duvida">Por que não dá para escolher a coluna do valor. Vazio quando dá.</param>
public sealed partial record Palpite(int Titulo, IReadOnlyDictionary<Campo, int> Colunas, IReadOnlyList<string> Avisos, string Duvida = "")
{
    private const string ComAcento = "áàâãéêíóôõúüç", SemEle = "aaaaeeiooouuc";
    private const int LinhasDeTitulo = 20;
    private const decimal MaiorAliquota = 40;

    private static readonly string[] Dinheiro = ["valor", "valores", "vlr", "vl", "total", "totais", "r$", "preco", "precos"];
    private static readonly string[] Movimento = ["venda", "vendas", "compra", "compras", "custo", "custos", "faturamento", "receita", "receitas"];
    private static readonly string[] Unidade = ["un", "und", "unid", "unidade", "unidades", "pecas", "pcs", "itens"];
    private static readonly string[] Impostos = ["icms", "iss", "ipi", "pis", "cofins", "fcp", "st", "difal", "cbs", "ibs"];
    private static readonly string[] Outras =
        ["desconto", "descontos", "frete", "margem", "lucro", "markup", "comissao", "data", "dt", "hora", "numero", "nota", "nf", "nfe", "serie", "cfop", "cst", "csosn", "cest", "cnpj", "cpf", "uf", "cidade", "base", "bc", "saldo"];
    private static readonly string[] Nomes =
        ["nome", "produto", "descri", "item", "servico", "despesa", "mercadoria", "bem", "bens", "maquina", "equipamento", "contrato", "historico", "material", "insumo", "conta"];

    // PIS e Cofins de quem está em um regime ou no outro, separados e somados.
    private static readonly decimal[] DePisCofins = [0.65m, 1.65m, 3, 3.65m, 7.6m, 9.25m];

    /// <summary>O que o título diz da coluna. Quantidade não é um campo, mas ajuda a saber se o valor é o de uma unidade.</summary>
    private readonly record struct Leitura(Campo? Campo, int Pontos, bool Quantidade = false, bool DeUmaUnidade = false);

    /// <summary>Para quem cola, o que copiar da próxima vez.</summary>
    public string Impede => Duvida.Length == 0 ? "" : $"{Duvida} {(Titulo < 0 ? "Copie também a linha dos títulos." : "Copie também a coluna do valor total.")}";

    public static Palpite De(IReadOnlyList<LinhaDaPlanilha> linhas, OndeColar onde)
    {
        var titulo = linhas.Take(LinhasDeTitulo).ToList().FindIndex(l => EhTitulo(l, onde));
        // Uma coluna conhecida só basta na primeira linha, e sozinha na célula: "Valor" e "Loja Centro".
        return Com(linhas, titulo < 0 && linhas.Count > 0 && EhTituloDeUmaColuna(linhas[0], onde) ? 0 : titulo, onde);
    }

    /// <summary>Com os títulos na linha que a pessoa disse. −1 sem títulos.</summary>
    public static Palpite Com(IReadOnlyList<LinhaDaPlanilha> linhas, int titulo, OndeColar onde) => titulo < 0 ? PeloConteudo(linhas, onde) : PelosTitulos(linhas, titulo, onde);

    internal static bool PareceTitulo(IReadOnlyList<string> celulas) => celulas.Count(c => Ler(c, OndeColar.Vendas).Campo is not null) >= 2;

    /// <summary>As palavras, em minúsculas e sem acento: "Vlr. Total (R$)" é vlr, total e r$.</summary>
    internal static string[] Palavras(string texto) =>
        SeparaPalavras().Split(SemAcento(texto)).Where(p => p.Length > 0).ToArray();

    // Sem as culturas do Windows, o Normalize não separa o acento da letra.
    private static string SemAcento(string texto) =>
        string.Concat(texto.ToLowerInvariant().Select(c => ComAcento.IndexOf(c) is >= 0 and var i ? SemEle[i] : c));

    /// <summary>"Preço de venda" ou "de compra", sem dizer se é o total: pode ser o de uma unidade.</summary>
    internal static bool EhPrecoDeVendaOuCompra(string titulo) =>
        Ler(titulo, OndeColar.Vendas) is { Campo: Campo.Valor, Pontos: 2 } && Palavras(titulo).Any(Movimento.Contains);

    /// <summary>Só "Preço", sem movimento nem total: entra como o valor do mês, e a pessoa precisa saber.</summary>
    internal static bool EhPrecoSozinho(string titulo) =>
        Ler(titulo, OndeColar.Vendas) is { Campo: Campo.Valor, Pontos: 2 } && !Palavras(titulo).Any(Movimento.Contains);

    internal static bool PareceCodigo(string celula) => ComPontos().IsMatch(celula) || Corrido().IsMatch(celula);

    private static bool EhTitulo(LinhaDaPlanilha linha, OndeColar onde) =>
        SoTexto(linha) && linha.Celulas.Select(c => Ler(c, onde)).Where(l => l.Campo is not null || l.Quantidade).Select(l => l.Campo).Distinct().Count() >= 2;

    private static bool EhTituloDeUmaColuna(LinhaDaPlanilha linha, OndeColar onde) =>
        SoTexto(linha) && linha.Celulas.Where(c => Ler(c, onde) is { Campo: not null } or { Quantidade: true }).ToList() is [var uma] && Palavras(uma).Length == 1 && Ler(uma, onde).Campo is not null;

    private static bool SoTexto(LinhaDaPlanilha linha) => !linha.Celulas.Any(c => FormatoBr.Ler(c) is not null || PareceCodigo(c));

    private static Leitura Ler(string titulo, OndeColar onde)
    {
        var p = Palavras(titulo);
        if (p.Length == 0)
        {
            return default;
        }
        bool Tem(params string[] quais) => p.Any(quais.Contains);
        bool Comeca(params string[] quais) => quais.Any(q => p[0].StartsWith(q, StringComparison.Ordinal));
        if (onde == OndeColar.Contratos && !Tem(Dinheiro))
        {
            if (p.Any(x => x.StartsWith("inicio", StringComparison.Ordinal) || x.StartsWith("inicia", StringComparison.Ordinal) || x.StartsWith("comec", StringComparison.Ordinal)))
            {
                return new(Campo.Inicio, 3);
            }
            if (p.Any(x => x is "fim" or "final" or "ate" || x.StartsWith("termin", StringComparison.Ordinal) || x.StartsWith("acaba", StringComparison.Ordinal)
                || x.StartsWith("vencimento", StringComparison.Ordinal) || x.StartsWith("encerra", StringComparison.Ordinal)))
            {
                return new(Campo.Fim, 3);
            }
        }
        if (Tem("ncm", "nbs"))
        {
            return new(Campo.Codigo, 3);
        }
        // Só nas vendas: nas compras, a planilha costuma trazer o CFOP de quem vendeu. Antes do "Cód.", que é do produto.
        if (onde == OndeColar.Vendas && Tem("cfop") && !Tem(Dinheiro))
        {
            return new(Campo.Cfop, 3);
        }
        // Só o CST do ICMS diz se há substituição: "CST PIS" e "CST IPI" não servem.
        if (onde is OndeColar.Vendas or OndeColar.Compras && Tem("cst", "csosn") && p.All(x => x is "cst" or "csosn" or "icms" or "cod" or "codigo" or "do" or "da" or "de"))
        {
            return new(Campo.Cst, 3);
        }
        if (Tem(Impostos))
        {
            // "Valor do ICMS" é dinheiro, e não alíquota. No estoque, só PIS e Cofins dizem se há crédito.
            var serve = onde == OndeColar.Estoque ? Tem("pis", "cofins") : Tem("icms", "iss") && !Tem("st");
            return serve && !Tem(Dinheiro) && !Tem(Outras) ? new(Campo.Aliquota, 3) : default;
        }
        if (Comeca("cod") || Tem("codigo"))
        {
            return Tem("barras", "ean", "gtin") ? default : new(Campo.Codigo, 1);
        }
        if (Comeca("qtd", "qtde", "qte", "quant"))
        {
            return new(null, 0, Quantidade: true);
        }
        if (Comeca("aliq"))
        {
            return new(Campo.Aliquota, 2);
        }
        if (Comeca("%"))
        {
            return p.Length == 1 ? new(Campo.Aliquota, 1) : default;
        }
        if (onde == OndeColar.Compras && Comeca("tipo", "categoria", "natureza"))
        {
            return new(Campo.Tipo, 2);
        }
        if (Tem(Outras))
        {
            return default;
        }
        var unidade = Tem(Unidade) || p.Any(x => x.StartsWith("unit", StringComparison.Ordinal)) || Tem("medio");
        if (Tem(Dinheiro))
        {
            // "Preço de venda" é preço, como "Preço": sem "total", pode ser o de uma unidade.
            var preco = Tem("preco", "precos");
            return unidade ? new(Campo.Valor, 1, DeUmaUnidade: true) : Tem("total", "totais") || (Tem(Movimento) && !preco) ? new(Campo.Valor, 4) : new(Campo.Valor, preco ? 2 : 3);
        }
        if (Comeca(Nomes))
        {
            return new(Campo.Nome, Comeca("nome", "descri") ? 3 : Comeca("item", "conta") ? 1 : 2);
        }
        return !Tem(Movimento) ? default : Tem("unitario", "unitaria", "medio") ? new(Campo.Valor, 1, DeUmaUnidade: true) : unidade ? new(null, 0, Quantidade: true) : new(Campo.Valor, 3);
    }

    private static Palpite PelosTitulos(IReadOnlyList<LinhaDaPlanilha> linhas, int titulo, OndeColar onde)
    {
        var titulos = linhas[titulo].Celulas;
        var dados = linhas.Skip(titulo + 1).ToList();
        var lidas = titulos.Select((t, i) => (Coluna: i, Titulo: t, Leitura: Ler(t, onde))).ToList();
        IEnumerable<string> Da(int coluna) => dados.Select(l => l.Na(coluna)).Where(c => c.Length > 0);
        bool Maioria(int coluna, Func<string, bool> serve) => Da(coluna).ToList() is { Count: > 0 } c && c.Count(serve) * 2 > c.Count;
        var achadas = new Dictionary<Campo, int>();
        List<string> avisos = [];
        foreach (var campo in Enum.GetValues<Campo>())
        {
            var candidatas = lidas.Where(l => l.Leitura.Campo == campo).OrderByDescending(l => l.Leitura.Pontos).ToList();
            switch (campo)
            {
                case Campo.Valor when candidatas.Exists(c => Da(c.Coluna).Any(x => FormatoBr.Ler(x) is not null)):
                    // "Compra em" tem datas.
                    candidatas.RemoveAll(c => !Da(c.Coluna).Any(x => FormatoBr.Ler(x) is not null));
                    break;
                case Campo.Nome when candidatas.Exists(c => Maioria(c.Coluna, x => x.Any(char.IsLetter))):
                    // "Item" pode ser só a ordem das linhas.
                    candidatas.RemoveAll(c => !Maioria(c.Coluna, x => x.Any(char.IsLetter)));
                    break;
                case Campo.Codigo when candidatas.Count > 0 && candidatas[0].Leitura.Pontos == 1:
                    // Sem NCM no título, "Código" costuma ser o da loja.
                    var primeira = candidatas[0].Titulo;
                    candidatas.RemoveAll(c => Da(c.Coluna).ToList() is var x && x.Count(PareceCodigo) * 2 < Math.Max(x.Count, 1));
                    if (candidatas.Count == 0 && dados.Count > 0)
                    {
                        avisos.Add($"Não usei a coluna \"{primeira}\": não parece NCM nem NBS.");
                    }
                    break;
                case Campo.Aliquota when onde == OndeColar.Estoque && candidatas.Count > 0 && candidatas[0].Leitura.Pontos < 3:
                    var numeros = Da(candidatas[0].Coluna).Select(FormatoBr.Ler).Where(n => n is not null and not 0).ToList();
                    if (numeros.Count == 0 || numeros.Exists(n => !DePisCofins.Contains(n!.Value)))
                    {
                        avisos.Add($"Não usei a coluna \"{candidatas[0].Titulo}\": no estoque, ela precisa ser a de PIS e Cofins.");
                        candidatas.Clear();
                    }
                    break;
                case Campo.Cst when candidatas.Exists(c => Da(c.Coluna).Any()):
                    // Quem está no Simples deixa a coluna de CST vazia e preenche a de CSOSN.
                    candidatas.RemoveAll(c => !Da(c.Coluna).Any());
                    break;
                default:
                    break;
            }
            if (candidatas.Count == 0)
            {
                continue;
            }
            achadas[campo] = candidatas[0].Coluna;
            if (campo is Campo.Valor or Campo.Aliquota or Campo.Cst && candidatas.Count > 1 && candidatas[1].Leitura.Pontos == candidatas[0].Leitura.Pontos)
            {
                avisos.Add($"Há \"{candidatas[0].Titulo}\" e \"{candidatas[1].Titulo}\". Usei \"{candidatas[0].Titulo}\".");
            }
        }
        if (!achadas.ContainsKey(Campo.Nome) && lidas.Find(l => !achadas.ContainsValue(l.Coluna) && l.Leitura.Campo is null or Campo.Valor && Maioria(l.Coluna, x => x.Any(char.IsLetter))) is { Titulo: not null } texto)
        {
            // "Compra" com texto embaixo é o nome do que se comprou.
            achadas[Campo.Nome] = texto.Coluna;
        }
        if (onde != OndeColar.Cadastros && achadas.TryGetValue(Campo.Valor, out var valor))
        {
            var (_, nome, leitura) = lidas[valor];
            var temQuantidade = lidas.Exists(l => l.Leitura.Quantidade);
            if (temQuantidade && (leitura.DeUmaUnidade || leitura.Pontos == 2))
            {
                return new(titulo, achadas, avisos, $"\"{nome}\" parece o valor de uma unidade.");
            }
            if (leitura.DeUmaUnidade)
            {
                avisos.Add($"Usei \"{nome}\" como o valor da linha inteira. Confira.");
            }
            else if (temQuantidade && leitura.Pontos == 3)
            {
                avisos.Add($"Usei \"{nome}\" como o total da linha, e não o de uma unidade.");
            }
        }
        return new(titulo, achadas, avisos);
    }

    private static Palpite PeloConteudo(IReadOnlyList<LinhaDaPlanilha> linhas, OndeColar onde)
    {
        var achadas = new Dictionary<Campo, int>();
        var total = linhas.Count == 0 ? 0 : linhas.Max(l => l.Celulas.Count);
        List<string> Da(int coluna) => [.. linhas.Select(l => l.Na(coluna)).Where(c => c.Length > 0)];
        bool Maioria(int coluna, Func<string, bool> serve) => Da(coluna) is { Count: > 0 } c && c.Count(serve) * 2 > c.Count;
        List<int> Livres() => [.. Enumerable.Range(0, total).Where(i => !achadas.ContainsValue(i))];

        if (onde == OndeColar.Contratos)
        {
            var datas = Livres().Where(i => Maioria(i, c => Datas.LerMes(c) is not null)).ToList();
            if (datas.Count == 2)
            {
                (achadas[Campo.Inicio], achadas[Campo.Fim]) = (datas[0], datas[1]);
            }
        }
        var numericas = Livres().Where(i => Maioria(i, c => FormatoBr.Ler(c) is not null)).ToList();
        var cadastro = onde == OndeColar.Cadastros;
        // "7129090" também é um valor: sem ponto, só é código quando há outra coluna para o valor.
        if (Livres().FindIndex(i => Maioria(i, c => ComPontos().IsMatch(c)) || ((cadastro || numericas.Count > 1) && Maioria(i, c => Corrido().IsMatch(c)))) is >= 0 and var qual)
        {
            // A posição é entre as livres, e não entre todas.
            achadas[Campo.Codigo] = Livres()[qual];
            numericas.Remove(achadas[Campo.Codigo]);
        }
        else if (cadastro && Livres().Find(i => Da(i).Exists(PareceCodigo)) is var alguma && Da(alguma).Exists(PareceCodigo))
        {
            achadas[Campo.Codigo] = alguma;
        }
        // Só o sinal diz que é alíquota: 12 pode ser uma quantidade.
        if (numericas.Count > 1 && numericas.Where(i => Da(i).Exists(c => c.Contains('%', StringComparison.Ordinal))
            && Da(i).TrueForAll(c => FormatoBr.Ler(c) is null or (>= 0 and <= MaiorAliquota))).ToList() is [var aliquota, ..])
        {
            achadas[Campo.Aliquota] = aliquota;
            numericas.Remove(aliquota);
        }
        if (numericas.Count > 0)
        {
            achadas[Campo.Valor] = numericas[0];
        }
        if (Livres().Where(i => Maioria(i, c => c.Any(char.IsLetter))).ToList() is { Count: > 0 } nomes)
        {
            achadas[Campo.Nome] = nomes[0];
        }
        return new(-1, achadas, [], numericas.Count > 1 && !cadastro ? "Há mais de uma coluna de números, e não sei qual é o valor." : "");
    }

    [GeneratedRegex(@"[^a-z0-9%$]+")]
    private static partial Regex SeparaPalavras();

    // NCM: 3924.10.00. NBS: 1.0101.10.00.
    [GeneratedRegex(@"^(\d{3,4}\.\d{2}\.\d{2}|\d\.\d{4}\.\d{2}\.\d{2})$")]
    private static partial Regex ComPontos();

    [GeneratedRegex(@"^\d{7,9}$")]
    private static partial Regex Corrido();
}
