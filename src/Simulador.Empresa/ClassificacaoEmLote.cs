using System.Text;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Empresa;

/// <param name="Codigo">NCM ou NBS, só os números; ou o que estava escrito, quando não dá para entender.</param>
public sealed record ItemDoCadastro(string Nome, string? Codigo);

public enum SituacaoDoCadastro { Pronto, PedeEscolha, SemCodigo, CodigoNaoExiste }

/// <param name="Opcoes">O que o código pode ser. Vazio sem código, ou com um que não existe.</param>
/// <param name="Escolhido">Nulo enquanto a pessoa não diz qual das opções é o produto.</param>
public sealed record ProdutoClassificado(ItemDoCadastro Item, IReadOnlyList<ProdutoEncontrado> Opcoes, ProdutoEncontrado? Escolhido)
{
    public SituacaoDoCadastro Situacao => Escolhido is not null ? SituacaoDoCadastro.Pronto
        : Opcoes.Count > 0 ? SituacaoDoCadastro.PedeEscolha
        : string.IsNullOrEmpty(Item.Codigo) ? SituacaoDoCadastro.SemCodigo : SituacaoDoCadastro.CodigoNaoExiste;

    /// <summary>"3924.10.00", ou o que a pessoa escreveu.</summary>
    public string Codigo => Opcoes.Count > 0 ? Opcoes[0].CodigoFormatado : Item.Codigo ?? "";

    public string Nome => Item.Nome.Length > 0 ? Item.Nome : Opcoes.Count > 0 ? Opcoes[0].Nome : "Sem nome";
}

/// <summary>De uma lista de produtos, o cClassTrib de cada um, com a mesma busca da tela de uma venda.</summary>
public static class ClassificacaoEmLote
{
    public const string RegraGeral = "000001";

    public static IReadOnlyList<ProdutoClassificado> Classificar(IEnumerable<ItemDoCadastro> itens, BuscaDeProdutos busca)
    {
        // Em um cadastro grande, o mesmo código volta muitas vezes.
        var vistos = new Dictionary<string, IReadOnlyList<ProdutoEncontrado>>();
        return [.. itens.Select(i =>
        {
            IReadOnlyList<ProdutoEncontrado>? opcoes = [];
            if (i.Codigo is { Length: > 0 } codigo && !vistos.TryGetValue(codigo, out opcoes))
            {
                vistos[codigo] = opcoes = busca.Opcoes(codigo);
            }
            return new ProdutoClassificado(i, opcoes!, opcoes!.Count == 1 ? opcoes[0] : null);
        })];
    }

    /// <summary>"12 produtos: 9 prontos, 2 pedem escolha, 1 com NCM que não existe."</summary>
    public static string Resumo(IReadOnlyList<ProdutoClassificado> produtos)
    {
        var total = produtos.Count == 1 ? "1 produto" : $"{produtos.Count} produtos";
        if (produtos.All(p => p.Escolhido is { Seletivo: null, Classificacao.Codigo: RegraGeral }))
        {
            return produtos.Count == 1 ? "1 produto, com a regra geral." : $"{total}: todos com a regra geral.";
        }
        int Quantos(SituacaoDoCadastro qual) => produtos.Count(p => p.Situacao == qual);
        string[] partes =
        [
            Quantos(SituacaoDoCadastro.Pronto) is > 0 and var prontos ? prontos == 1 ? "1 pronto" : $"{prontos} prontos" : "",
            Quantos(SituacaoDoCadastro.PedeEscolha) is > 0 and var pedem ? pedem == 1 ? "1 pede escolha" : $"{pedem} pedem escolha" : "",
            Quantos(SituacaoDoCadastro.SemCodigo) is > 0 and var sem ? $"{sem} sem NCM" : "",
            Quantos(SituacaoDoCadastro.CodigoNaoExiste) is > 0 and var errados ? $"{errados} com NCM que não existe" : "",
        ];
        return $"{total}: {string.Join(", ", partes.Where(p => p.Length > 0))}.";
    }

    /// <summary>O nome de uma opção do código, que vai ao arquivo da lista: mudar este texto perde as escolhas salvas.</summary>
    public static string Chave(ProdutoEncontrado p) => $"{p.Classificacao.Codigo}/{p.Seletivo?.Id}";

    /// <summary>"Regra geral", "Redução de 60% da alíquota", "Alíquota zero"; com o Seletivo, se houver.</summary>
    public static string Regra(ProdutoEncontrado p)
    {
        var c = p.Classificacao;
        var regra = !c.TemConta ? "Regra própria"
            : c.ReducaoCbs != c.ReducaoIbs ? $"CBS −{c.ReducaoCbs:0.##}%, IBS −{c.ReducaoIbs:0.##}%".Replace('.', ',')
            : c.ReducaoCbs == 100 ? "Alíquota zero"
            : c.ReducaoCbs == 0 ? "Regra geral" : $"Redução de {c.ReducaoCbs:0.##}% da alíquota".Replace('.', ',');
        return p.Seletivo is null ? regra : regra + " e Seletivo";
    }

    /// <summary>As outras classificações que o mesmo produto pode ter, conforme o uso ou quem compra.</summary>
    public static IReadOnlyList<string> ConformeOUso(ProdutoClassificado p, BuscaDeProdutos busca) => p.Opcoes.Count == 0 ? []
        : [.. busca.Tributacoes(p.Opcoes[0].Codigo).Select(c => c.Codigo).Except([RegraGeral, .. p.Opcoes.Select(o => o.Classificacao.Codigo)])];

    /// <summary>Para o sistema da empresa. Quem ainda não foi escolhido vai sem classificação.</summary>
    public static string Csv(IReadOnlyList<ProdutoClassificado> produtos, string dataDasTabelas)
    {
        var texto = new StringBuilder("produto;NCM ou NBS;cClassTrib;redução da CBS (%);redução do IBS (%);Seletivo;base legal;situação;tabelas de\r\n");
        foreach (var p in produtos)
        {
            var c = p.Escolhido?.Classificacao;
            string[] celulas =
            [
                p.Nome, p.Codigo, c?.Codigo ?? "", c is { TemConta: true } ? Numero(c.ReducaoCbs) : "", c is { TemConta: true } ? Numero(c.ReducaoIbs) : "",
                p.Escolhido is null ? "" : p.Escolhido.Seletivo is null ? "não" : "sim", c?.Fontes[0].Norma ?? "", NomeDaSituacao(p), dataDasTabelas,
            ];
            texto.AppendJoin(';', celulas.Select(Celula)).Append("\r\n");
        }
        return texto.Append(Celula(Aviso)).Append("\r\n").ToString();
    }

    public const string Aviso = "A lei dá a regra ao produto, e não só ao código. A classificação final é da empresa.";

    public static string NomeDaSituacao(ProdutoClassificado p) => p.Situacao switch
    {
        SituacaoDoCadastro.Pronto => "Pronto",
        SituacaoDoCadastro.PedeEscolha => "Escolha qual é",
        SituacaoDoCadastro.SemCodigo => "Sem NCM",
        _ => "Esse NCM não existe",
    };

    private static string Numero(decimal valor) => valor.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

    // Nome que começa com = ou @ seria uma fórmula para o Excel, também depois de tab, espaço ou quebra de linha.
    internal static string Celula(string texto)
    {
        texto = texto.Replace('\t', ' ').TrimStart(' ', '\r', '\n');
        if (texto.Length > 0 && texto[0] is '=' or '+' or '-' or '@')
        {
            texto = "'" + texto;
        }
        return texto.AsSpan().IndexOfAny(";\"\r\n") >= 0 ? $"\"{texto.Replace("\"", "\"\"")}\"" : texto;
    }
}
