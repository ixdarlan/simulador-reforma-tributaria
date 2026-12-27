namespace Simulador.Relatorio;

/// <summary>As palavras que não são do dia a dia, cada uma em uma frase, para a dica na tela.</summary>
public static class Termos
{
    private const string Sobra = "O que fica com quem vende depois de tirar os impostos da venda. Não desconta custo nem despesa";
    private const string Credito = "A parte do imposto da compra que a empresa abate do que tem a pagar";
    private const string Fcp = "Um adicional do ICMS que vários estados cobram para o fundo de combate à pobreza";
    private const string Difal = "A parte do ICMS que vai para o estado de quem compra";
    private const string Seletivo = "Imposto só para produto que faz mal à saúde ou ao ambiente";
    private const string PisCofins = "PIS e Cofins são contribuições federais sobre a receita, e acabam quando a CBS começa";
    private const string Split = "O banco separa o imposto na hora do pagamento, e a empresa recebe já sem ele";
    private const string CreditoDosClientes = "O imposto que o cliente que é empresa abate por ter comprado de você";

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
        ["Split"] = Split,
        ["Split, no máximo"] = Split,
        ["Cumulativo"] = "Regra antiga de PIS e Cofins: 3,65%, sem crédito",
        ["Não cumulativo"] = "Regra antiga de PIS e Cofins: 9,25%, com crédito",
        ["Projeção"] = "Estimativa. A alíquota desse ano ainda não foi fixada em lei",
        ["Oficial"] = "Alíquota ou regra que já está em lei ou em ato publicado",
        ["Informado"] = "Número que você digitou ou trocou, e não a regra da lei",
        ["Interpretação"] = "A lei não é clara, e o programa escolheu uma leitura dela",
        ["Em disputa"] = "Há discussão sobre esta cobrança, na Justiça ou entre fiscos. O valor pode mudar",
        ["Crédito dos clientes"] = CreditoDosClientes,
        ["Sem crédito"] = "Compras e despesas que não dão imposto para abater",
        ["Sobra do mês"] = "Vendas menos compras, despesas e impostos do mês",
        ["Vendas que empatam no caixa"] = "Quanto é preciso vender no mês para a sobra continuar a de hoje",
        ["Tributação"] = "Integral é a regra geral. Alguns produtos têm desconto ou alíquota zero, conforme o código",
        ["Anexo"] = "A tabela do Simples para a atividade da empresa. Ela define a alíquota da guia",
        ["CBS"] = "Tributo federal novo que toma o lugar do PIS e da Cofins",
        ["IBS"] = "Tributo novo dos estados e municípios: toma o lugar do ICMS e do ISS, aos poucos, até 2033",
        ["CBS e IBS"] = "Os dois tributos novos: a CBS é federal, o IBS é dos estados e municípios",
        ["ICMS"] = "Imposto do estado sobre mercadoria, e também sobre transporte e comunicação",
        ["ISS"] = "Imposto da cidade sobre serviço",
        ["PIS"] = PisCofins,
        ["Cofins"] = PisCofins,
        ["PIS e Cofins"] = PisCofins,
        ["PIS/Cofins"] = PisCofins,
        ["Parcial"] = "Algum valor ficou de fora da conta, então o total não é o da empresa inteira",
        ["Saldo credor"] = "Crédito que passa do imposto do mês. Abate os próximos; o de CBS e IBS pode ser pedido de volta",
    };

    /// <summary>A explicação do que está escrito na tela. "NCM 1006.30.21" é explicado como NCM.</summary>
    public static string? De(string texto) =>
        Todos.TryGetValue(texto, out var inteiro) ? inteiro
        : texto.Split(' ') is ["NCM" or "NBS", ..] partes ? Todos[partes[0]]
        : null;
}
