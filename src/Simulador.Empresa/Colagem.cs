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
public static class Colagem
{
    /// <summary>Vendas e compras sem NCM nem NBS: um aviso para a planilha toda. Sozinho, não pede a janela.</summary>
    public const string SemColunaDeCodigo = "Sem coluna de NCM ou NBS: o que entra fica com a tributação integral.";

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
        return palpite.Impede.Length > 0 ? ([], [palpite.Impede]) : Resumir(palpite, onde, Conferidor.Conferir(linhas, palpite, onde));
    }

    /// <summary>O aviso de uma coluna só "Preço", sem quantidade, lida como o valor do mês. Nulo: não é o caso.</summary>
    public static string? PrecoLidoComoValor(string texto, OndeColar onde)
    {
        var linhas = TextoEmLinhas.Ler(texto);
        if (linhas.Count == 0)
        {
            return null;
        }
        var palpite = Palpite.De(linhas, onde);
        return palpite.Impede.Length > 0 ? null : Conferidor.Conferir(linhas, palpite, onde).Select(l => l.AvisoDaColuna).FirstOrDefault(a => a is not null);
    }

    private static (IReadOnlyList<LinhaColada> Linhas, IReadOnlyList<string> Problemas) Resumir(Palpite palpite, OndeColar onde, IReadOnlyList<LinhaConferida> linhas)
    {
        IReadOnlyList<LinhaColada> entram = [.. linhas.Where(l => l.Entra).Select(l => l.Linha!)];
        var semColuna = onde is OndeColar.Vendas or OndeColar.Compras && !palpite.Colunas.ContainsKey(Campo.Codigo) && entram.Any(l => !l.Despesa);
        // A substituição, o combustível e o que o CFOP tira vão somados no aviso geral: uma linha para cada uma esconderia os outros.
        var porLinha = linhas.Where(l => l.Situacao is not (SituacaoDaLinha.SubstituicaoTributaria or SituacaoDaLinha.Combustivel or SituacaoDaLinha.DevolucaoDeVenda or SituacaoDaLinha.NaoEVenda)).SelectMany(l => l.Problemas.Where(p => p != l.DaColuna).Select(p => $"Linha {l.Numero}: {p}"));
        var daColuna = linhas.Select(l => l.DaColuna).OfType<string>().Distinct();
        return (entram, [.. palpite.Avisos, .. daColuna, .. Resumidos(linhas), .. semColuna ? [SemColunaDeCodigo] : Array.Empty<string>(), .. porLinha]);
    }

    private static IEnumerable<string> Resumidos(IReadOnlyList<LinhaConferida> linhas)
    {
        foreach (var aviso in Conferidor.DoQueFicouDeFora(linhas.Where(l => !l.Entra)))
        {
            yield return aviso;
        }
        var fora = linhas.Where(l => l.Situacao == SituacaoDaLinha.Fora).ToList();
        if (fora.Count > 0)
        {
            var nomes = string.Join(", ", fora.Take(3).Select(f => f.Nome)) + (fora.Count > 3 ? " e outras" : "");
            yield return $"Ficou de fora o que não dá crédito, {FormatoBr.Reais(fora.Sum(f => f.Linha!.Valor))}: {nomes}. Some em Outras despesas, na Visão geral.";
        }
        var totais = linhas.Where(l => l.Situacao == SituacaoDaLinha.Total).Select(l => l.Numero).ToList();
        if (totais.Count > 0)
        {
            yield return totais.Count == 1 ? $"A linha {totais[0]} é um total, e ficou de fora."
                : totais.Count <= 5 ? $"As linhas {string.Join(", ", totais[..^1])} e {totais[^1]} são totais, e ficaram de fora." : $"{totais.Count} linhas são totais, e ficaram de fora.";
        }
        if (linhas.Any(l => l.EraFracao))
        {
            yield return "Li as alíquotas como fração: 0,18 é 18%.";
        }
    }

    /// <summary>Só o nome e o código, para classificar. O código que não dá para entender vem como está: quem lê diz que ele não existe.</summary>
    public static IReadOnlyList<ItemDoCadastro> LerCadastro(string texto)
    {
        var linhas = TextoEmLinhas.Ler(texto);
        return [.. Conferidor.Conferir(linhas, Palpite.De(linhas, OndeColar.Cadastros), OndeColar.Cadastros).Where(l => l.Entra).Select(l => new ItemDoCadastro(l.Linha!.Nome, l.Linha.Codigo))];
    }
}
