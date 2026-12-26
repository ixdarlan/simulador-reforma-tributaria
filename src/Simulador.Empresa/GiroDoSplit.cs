namespace Simulador.Empresa;

/// <summary>
/// Quanto dinheiro deixa de girar na empresa quando o banco separar o imposto no pagamento. É uma estimativa.
/// Hoje, do meio do mês da venda até o vencimento passam 45 dias, e o imposto fica no caixa nesse tempo.
/// </summary>
public static class GiroDoSplit
{
    public const int DiasAteOVencimento = 45;

    /// <summary>Negativo quando falta: a empresa recebia antes de pagar o imposto. Positivo quando ela paga antes de receber.</summary>
    public static decimal Estimar(decimal impostoDoMes, int diasParaReceber) =>
        decimal.Round(-impostoDoMes * (DiasAteOVencimento - diasParaReceber) / 30, 2, MidpointRounding.ToEven);
}
