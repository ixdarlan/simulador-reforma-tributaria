using System.Text.Json;
using Simulador.Empresa.Planilha;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.Empresa;

/// <param name="EscolhasPerdidas">Quantas escolhas guardadas não são mais uma das opções do código, por as tabelas terem mudado.</param>
public sealed record CadastroSalvo(IReadOnlyList<ProdutoClassificado> Produtos, int EscolhasPerdidas);

/// <summary>A lista de produtos em arquivo. Guarda o que a pessoa trouxe e o que escolheu: a regra, a lei e o cClassTrib saem das tabelas ao abrir.</summary>
public static class ArquivoDoCadastro
{
    public const int Maximo = 5_000;

    private sealed record ItemSalvo(string? Nome, string? Codigo, string? Escolha);

    private sealed record Conteudo(int Formato, string? Tipo, string? Tabelas, IReadOnlyList<ItemSalvo?>? Itens);

    public static string Escrever(IReadOnlyList<ProdutoClassificado> produtos, string tabelas) => JsonSerializer.Serialize(
        new Conteudo(ArquivoDeCaso.FormatoDoCadastro, ArquivoDeCaso.TipoCadastro, tabelas, [.. produtos.Select(p => new ItemSalvo(p.Item.Nome, p.Item.Codigo, Escolha(p)))]),
        ArquivoDeCaso.Opcoes) + "\n";

    /// <summary>Só o que a pessoa decidiu: com uma opção só, não há o que guardar.</summary>
    public static string? Escolha(ProdutoClassificado p) => p.Opcoes.Count > 1 && p.Escolhido is { } e ? ClassificacaoEmLote.Chave(e) : null;

    /// <summary>Nulo quando o arquivo é outra coisa, está estragado, é de versão futura ou tem produtos demais.</summary>
    public static CadastroSalvo? Ler(string json, BuscaDeProdutos busca) => ArquivoDeCaso.Tentar(() =>
    {
        if (JsonSerializer.Deserialize<Conteudo>(json, ArquivoDeCaso.Opcoes) is not { Formato: ArquivoDeCaso.FormatoDoCadastro, Tipo: ArquivoDeCaso.TipoCadastro, Itens: { Count: > 0 and <= Maximo } itens }
            || itens.Any(i => i?.Nome is null))
        {
            return null;
        }
        // O arquivo pode vir de fora: a mesma limpeza da planilha, para um tab no começo não esconder uma fórmula.
        var produtos = ClassificacaoEmLote.Classificar(itens.Select(i => new ItemDoCadastro(TextoEmLinhas.Limpar(i!.Nome!), i.Codigo is { } codigo ? TextoEmLinhas.Limpar(codigo) : null)), busca).ToArray();
        var perdidas = 0;
        for (var n = 0; n < produtos.Length; n++)
        {
            if (itens[n]!.Escolha is not { } escolha)
            {
                continue;
            }
            if (produtos[n].Opcoes.FirstOrDefault(o => ClassificacaoEmLote.Chave(o) == escolha) is { } opcao)
            {
                produtos[n] = produtos[n] with { Escolhido = opcao };
            }
            else
            {
                perdidas++;
            }
        }
        return new CadastroSalvo(produtos, perdidas);
    });
}
