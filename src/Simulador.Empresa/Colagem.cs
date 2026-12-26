using System.Text.RegularExpressions;
using Simulador.Empresa.Planilha;
using Simulador.Relatorio;

namespace Simulador.Empresa;

/// <param name="Codigo">NCM ou NBS, só os números. Nulo quando a linha não tem.</param>
/// <param name="Aliquota">A de ICMS ou de ISS, quando veio. No estoque, a de PIS e Cofins.</param>
public sealed record LinhaColada(string Nome, string? Codigo, decimal Valor, decimal? Aliquota)
{
    /// <summary>Só em compras: energia, aluguel e serviços, e não mercadoria.</summary>
    public bool Despesa { get; init; }

    /// <summary>Só em contratos, quando a planilha diz.</summary>
    public Vigencia? Vigencia { get; init; }
}

/// <summary>Lê o que a pessoa copiou de uma planilha. O que fica de fora, ou foi escolhido entre duas possibilidades, é dito.</summary>
public static partial class Colagem
{
    private const int Ncm = 8, Nbs = 9;
    private const decimal MaiorValor = 999_999_999.99m, MaiorAliquota = 40, Centavos = 0.05m;

    private static readonly string[] DeTotal = ["total", "totais", "subtotal", "subtotais", "soma"];
    private static readonly string[] DepoisDeTotal = ["de", "do", "da", "dos", "das", "e", "geral", "gerais", "mes", "ano", "periodo", "estoque", "venda", "vendas", "compra", "compras", "produto", "produtos", "itens", "parcial", "r$", "grupo", "despesas", "servicos"];

    // Vão em Outras despesas: a reforma não muda o que se paga, e nada disto dá crédito.
    private static readonly string[] ForaDasCompras =
        ["salario", "salarios", "folha", "inss", "fgts", "prolabore", "ferias", "rescisao", "rescisoes", "juros", "iptu", "ipva", "das", "darf", "irpj", "csll", "emprestimo", "emprestimos", "financiamento", "financiamentos"];
    private static readonly string[] Despesas =
        ["energia", "luz", "aluguel", "alugueis", "condominio", "contador", "contabilidade", "contabil", "contabeis", "internet", "telefone", "telefonia", "honorarios", "consultoria", "publicidade", "marketing"];

    /// <summary>O total deixa a pessoa conferir com o da planilha.</summary>
    public static string Recado(int linhas, decimal total) => $"{(linhas == 1 ? "1 linha" : $"{linhas} linhas")}, {FormatoBr.Reais(total)}.";

    /// <summary>O recado e os primeiros avisos. Todos não cabem em uma linha.</summary>
    public static string Juntar(string recado, IReadOnlyList<string> avisos) =>
        string.Join(' ', [recado, .. avisos.Take(3), .. avisos.Count > 3 ? [avisos.Count == 4 ? "E mais 1 aviso." : $"E mais {avisos.Count - 3} avisos."] : Array.Empty<string>()]);

    /// <summary>Linha que não dá para entender fica de fora, e os problemas dizem qual e por quê.</summary>
    public static (IReadOnlyList<LinhaColada> Linhas, IReadOnlyList<string> Problemas) Ler(string texto, OndeColar onde = OndeColar.Vendas)
    {
        var linhas = TextoEmLinhas.Ler(texto);
        if (linhas.Count == 0)
        {
            return ([], []);
        }
        var palpite = Palpite.De(linhas, onde);
        if (!palpite.Colunas.ContainsKey(Campo.Valor))
        {
            return ([], ["Não achei a coluna do valor. Copie do Excel ao menos o nome e o valor de cada linha."]);
        }
        return palpite.Impede.Length > 0 ? ([], [palpite.Impede]) : Ler(linhas, palpite, onde);
    }

    private static (IReadOnlyList<LinhaColada> Linhas, IReadOnlyList<string> Problemas) Ler(IReadOnlyList<LinhaDaPlanilha> linhas, Palpite palpite, OndeColar onde)
    {
        string Na(LinhaDaPlanilha linha, Campo campo) => palpite.Colunas.TryGetValue(campo, out var i) ? linha.Na(i) : "";
        var dados = linhas.Skip(palpite.Titulo + 1).ToList();
        var fracao = EmFracao([.. dados.Select(l => Na(l, Campo.Aliquota)).Where(a => a.Length > 0)]);
        var tudoDespesa = palpite.Titulo >= 0 && Palpite.Palavras(Na(linhas[palpite.Titulo], Campo.Nome)).FirstOrDefault()?.StartsWith("despesa", StringComparison.Ordinal) == true;
        List<LinhaColada> lidas = [];
        List<string> problemas = [];
        List<int> totais = [];
        List<(string Nome, decimal Valor)> fora = [];
        // Para reconhecer o total: a soma de tudo, e a do que veio depois do último subtotal.
        var (soma, desdeOTotal) = (0m, 0m);
        foreach (var linha in dados)
        {
            void Problema(string qual) => problemas.Add($"Linha {linha.Numero}: {qual}");
            var (nome, escrito) = (Na(linha, Campo.Nome), Na(linha, Campo.Valor));
            var valor = FormatoBr.Ler(escrito);
            if (EhTotal(linha, palpite.Colunas.ContainsKey(Campo.Nome) && nome.Length == 0, Codigo(Na(linha, Campo.Codigo), _ => { }), valor, soma, desdeOTotal))
            {
                totais.Add(linha.Numero);
                desdeOTotal = 0;
                continue;
            }
            if (valor is not { } v)
            {
                Problema(escrito.Length == 0 ? "está sem valor." : $"não entendi o valor \"{escrito}\".");
                continue;
            }
            if (v is <= 0 or > MaiorValor)
            {
                Problema(v <= 0 ? "o valor precisa ser maior que zero." : "o valor passa de R$ 999.999.999,99.");
                continue;
            }
            v = decimal.Round(v, 2, MidpointRounding.ToEven);
            soma += v;
            desdeOTotal += v;
            var palavras = Palpite.Palavras(nome);
            if (onde == OndeColar.Compras && (palavras.Any(ForaDasCompras.Contains) || palavras is ["pro", "labore", ..]))
            {
                fora.Add((nome, v));
                continue;
            }
            var daAliquota = Na(linha, Campo.Aliquota);
            var aliquota = FormatoBr.Ler(daAliquota) * (fracao ? 100 : 1);
            if (aliquota is < 0 or > MaiorAliquota || (aliquota is null && daAliquota.Length > 0))
            {
                Problema($"não usei a alíquota \"{daAliquota}\".");
                aliquota = null;
            }
            lidas.Add(new(nome, Codigo(Na(linha, Campo.Codigo), Problema), v, aliquota)
            {
                Despesa = onde == OndeColar.Compras && EhDespesa(Na(linha, Campo.Tipo), palavras, tudoDespesa),
                Vigencia = onde == OndeColar.Contratos ? LerVigencia(Na(linha, Campo.Inicio), Na(linha, Campo.Fim), Problema) : null,
            });
        }
        return (lidas, [.. palpite.Avisos, .. Resumidos(fora, totais, fracao), .. problemas]);
    }

    private static IEnumerable<string> Resumidos(List<(string Nome, decimal Valor)> fora, List<int> totais, bool fracao)
    {
        if (fora.Count > 0)
        {
            var nomes = string.Join(", ", fora.Take(3).Select(f => f.Nome)) + (fora.Count > 3 ? " e outras" : "");
            yield return $"Ficou de fora o que não dá crédito, {FormatoBr.Reais(fora.Sum(f => f.Valor))}: {nomes}. Some em Outras despesas, na Visão geral.";
        }
        if (totais.Count > 0)
        {
            yield return totais.Count == 1 ? $"A linha {totais[0]} é um total, e ficou de fora."
                : totais.Count <= 5 ? $"As linhas {string.Join(", ", totais[..^1])} e {totais[^1]} são totais, e ficaram de fora." : $"{totais.Count} linhas são totais, e ficaram de fora.";
        }
        if (fracao)
        {
            yield return "Li as alíquotas como fração: 0,18 é 18%.";
        }
    }

    /// <summary>Só o nome e o código, para classificar. O código que não dá para entender vem como está: quem lê diz que ele não existe.</summary>
    public static IReadOnlyList<ItemDoCadastro> LerCadastro(string texto)
    {
        var linhas = TextoEmLinhas.Ler(texto);
        var palpite = Palpite.De(linhas, OndeColar.Cadastros);
        string Na(LinhaDaPlanilha linha, Campo campo) => palpite.Colunas.TryGetValue(campo, out var i) ? linha.Na(i) : "";
        return [.. linhas.Skip(palpite.Titulo + 1).Where(l => !SoTotal(l)).Select(l =>
        {
            var escrito = Na(l, Campo.Codigo);
            return new ItemDoCadastro(Na(l, Campo.Nome), Codigo(escrito, _ => { }) ?? (escrito.Length > 0 ? escrito : null));
        }).Where(i => i.Nome.Length > 0 || i.Codigo is not null)];
    }

    /// <summary>Diz total, ou não tem nome nem código e o valor é a soma do que veio antes.</summary>
    private static bool EhTotal(LinhaDaPlanilha linha, bool faltaNome, string? codigo, decimal? valor, decimal soma, decimal desdeOTotal)
    {
        if (codigo is not null)
        {
            return false;
        }
        var fecha = valor is > 0 && soma > 0 && (Math.Abs(valor.Value - soma) <= Centavos || Math.Abs(valor.Value - desdeOTotal) <= Centavos);
        return SoTotal(linha) || (fecha && (faltaNome || linha.Celulas.Any(ComecaComTotal)));
    }

    // "Total do mês" é um total. "Total Flex, óleo de motor" é um produto.
    private static bool SoTotal(LinhaDaPlanilha linha) => linha.Celulas.Any(c => ComecaComTotal(c) && Palpite.Palavras(c).Skip(1).All(p => DepoisDeTotal.Contains(p) || DeTotal.Contains(p)));

    private static bool ComecaComTotal(string celula) => Palpite.Palavras(celula) is [var primeira, .. var resto] && (DeTotal.Contains(primeira) || (primeira is "sub" or "valor" && resto is ["total", ..]));

    /// <summary>O Excel guarda 18% como 0,18, e é assim que a coluna sai quando ninguém pôs o formato.</summary>
    private static bool EmFracao(List<string> aliquotas)
    {
        var numeros = aliquotas.Select(FormatoBr.Ler).Where(a => a is not null and not 0).ToList();
        return numeros.Count > 0 && numeros.TrueForAll(a => a is > 0 and <= MaiorAliquota / 100) && !aliquotas.Exists(a => a.Contains('%', StringComparison.Ordinal));
    }

    private static bool EhDespesa(string tipo, string[] nome, bool tudoDespesa) =>
        Palpite.Palavras(tipo) is { Length: > 0 } t ? t.Any(p => p.StartsWith("despesa", StringComparison.Ordinal) || p.StartsWith("servico", StringComparison.Ordinal)) : tudoDespesa || (nome.Length > 0 && Despesas.Contains(nome[0]));

    private static Vigencia? LerVigencia(string inicio, string fim, Action<string> problema)
    {
        if (inicio.Length == 0 && fim.Length == 0)
        {
            return null;
        }
        if (Datas.LerMes(inicio) is { } de && Datas.LerMes(fim) is { } ate && ate >= de)
        {
            return new(de, ate.AddMonths(1).AddDays(-1));
        }
        problema($"não entendi as datas \"{inicio}\" e \"{fim}\".");
        return null;
    }

    private static string? Codigo(string celula, Action<string> problema)
    {
        // Vindo como número, "10063021.0" ainda é o mesmo código.
        var numeros = SoNumeros(ZeroDecimal().Replace(celula, ""));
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

    private static string SoNumeros(string texto) => string.Concat(texto.Where(char.IsAsciiDigit));

    [GeneratedRegex(@"(?<=^\d{7,9})[.,]0+$")]
    private static partial Regex ZeroDecimal();
}
