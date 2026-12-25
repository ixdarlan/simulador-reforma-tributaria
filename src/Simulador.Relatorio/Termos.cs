namespace Simulador.Relatorio;

/// <summary>As palavras que não são do dia a dia, cada uma em uma frase, para a dica na tela.</summary>
public static class Termos
{
    private const string Sobra = "O que fica com quem vende depois de tirar os impostos da venda. Não desconta custo nem despesa";
    private const string Credito = "A parte do imposto da compra que a empresa abate do que tem a pagar";
    private const string Fcp = "Um adicional do ICMS que vários estados cobram para o fundo de combate à pobreza";
    private const string Difal = "A parte do ICMS que vai para o estado de quem compra";
    private const string Seletivo = "Imposto só para produto que faz mal à saúde ou ao ambiente";

    /// <summary>O termo, ou o jeito como ele aparece na tela, e a explicação.</summary>
    public static IReadOnlyDictionary<string, string> Todos { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Sobra"] = Sobra,
        ["Sobra para você"] = Sobra,
        ["Crédito"] = Credito,
        ["Créditos"] = Credito,
        ["Por fora"] = "Imposto somado ao preço. R$ 100,00 com 10% por fora: a nota sai por R$ 110,00",
        ["Por dentro"] = "Imposto que já está no preço. R$ 100,00 com 10% por dentro: R$ 10,00 são imposto",
        ["DAS"] = "A guia única do Simples Nacional",
        ["DIFAL"] = Difal,
        ["DIFAL do destino"] = Difal,
        ["FCP"] = Fcp,
        ["Combate à pobreza (FCP)"] = Fcp,
        ["NCM"] = "O código da mercadoria. Está na nota de compra",
        ["NBS"] = "O código do serviço",
        ["cClassTrib"] = "O código que diz qual regra de CBS e IBS vale para o produto. Vai na nota",
        ["Imposto Seletivo"] = Seletivo,
        ["Seletivo"] = Seletivo,
        ["Split"] = "O banco separa o imposto na hora do pagamento, e a empresa recebe já sem ele",
        ["Cumulativo"] = "Regra antiga de PIS e Cofins: 3,65%, sem crédito",
        ["Não cumulativo"] = "Regra antiga de PIS e Cofins: 9,25%, com crédito",
        ["Projeção"] = "Estimativa. A alíquota desse ano ainda não foi fixada em lei",
    };

    /// <summary>A explicação do que está escrito na tela. "NCM 1006.30.21" é explicado como NCM.</summary>
    public static string? De(string texto) =>
        Todos.TryGetValue(texto, out var inteiro) ? inteiro
        : texto.Split(' ') is ["NCM" or "NBS", ..] partes ? Todos[partes[0]]
        : null;
}
