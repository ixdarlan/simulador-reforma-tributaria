using System.IO;

namespace Simulador.App.Telas;

/// <summary>Uma venda pronta, para ver o programa funcionando. O arquivo vai dentro do executável.</summary>
public sealed record Exemplo(string Arquivo, string Nome)
{
    public static IReadOnlyList<Exemplo> Todos { get; } =
    [
        new("mercadoria", "Mercadoria para o consumidor"),
        new("mercadoria-para-revenda", "Mercadoria para outra empresa revender"),
        new("mercadoria-entre-estados", "Mercadoria, de São Paulo para a Bahia"),
        new("arroz", "Arroz, da cesta básica"),
        new("cerveja-de-fabrica", "Cerveja, da fábrica para o mercado"),
        new("combustivel", "Gasolina, que ainda não tem conta"),
        new("venda-ao-governo", "Mercadoria para o governo"),
        new("simples-comercio", "Loja no Simples"),
        new("servico", "Serviço para o consumidor"),
        new("servico-para-empresa", "Serviço para uma empresa"),
        new("servico-segurando-o-preco", "Serviço, segurando o preço"),
        new("simples-servico", "Serviço de quem está no Simples"),
        new("advocacia", "Advocacia"),
        new("escola", "Mensalidade de escola"),
        new("aluguel-de-imovel", "Aluguel de imóvel"),
        new("internet", "Internet em casa"),
        new("frete-entre-estados", "Frete, de São Paulo para a Bahia"),
    ];

    public static Exemplo Loja { get; } = new("empresa/loja", "Loja de utilidades, no Lucro Presumido");

    /// <summary>A venda, no mesmo texto de um arquivo salvo.</summary>
    public string Ler() => Ler(Arquivo);

    internal static string Ler(string arquivo)
    {
        using var leitor = new StreamReader(typeof(Exemplo).Assembly.GetManifestResourceStream($"exemplos/{arquivo}.json")!);
        return leitor.ReadToEnd();
    }
}
