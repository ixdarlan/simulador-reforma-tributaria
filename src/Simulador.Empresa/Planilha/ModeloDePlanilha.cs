namespace Simulador.Empresa.Planilha;

/// <summary>Uma planilha de exemplo, com os títulos que o programa reconhece sem perguntar.</summary>
public static class ModeloDePlanilha
{
    public static string Nome(OndeColar onde) => $"modelo-{onde.ToString().ToLowerInvariant()}.csv";

    /// <summary>Separado por ponto e vírgula, como o Excel em português abre.</summary>
    public static string Texto(OndeColar onde) => string.Concat(Linhas(onde).Select(l => l + "\r\n"));

    private static string[] Linhas(OndeColar onde) => onde switch
    {
        OndeColar.Vendas => ["Produto;NCM ou NBS;Valor do mês;Alíquota de ICMS ou ISS;CST", "Copo de plástico;3924.10.00;5.000,00;18;000", "Panela de alumínio;7615.10.00;3.200,00;18;000"],
        OndeColar.Compras => ["Produto;NCM ou NBS;Valor do mês;Alíquota de ICMS;CST;Tipo", "Copo de plástico;3924.10.00;3.000,00;18;000;Mercadoria", "Energia elétrica;;800,00;18;;Despesa"],
        OndeColar.Estoque => ["Item;NCM;Custo", "Copo de plástico;3924.10.00;12.000,00", "Panela de alumínio;7615.10.00;8.500,00"],
        OndeColar.Bens => ["Máquina;NCM;Preço;Alíquota de ICMS", "Balança;8423.81.10;2.500,00;18"],
        OndeColar.Contratos => ["Contrato;NBS;Valor do mês;Alíquota de ISS;Começa em;Acaba em", "Manutenção;;4.000,00;5;01/2027;12/2030"],
        _ => ["Produto;NCM ou NBS", "Copo de plástico;3924.10.00", "Panela de alumínio;7615.10.00"],
    };
}
