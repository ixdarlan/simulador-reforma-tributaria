using Simulador.Motor;

namespace Simulador.Sped;

/// <summary>Uma conta analítica no período do arquivo. Débito é positivo, e crédito, negativo.</summary>
/// <param name="Natureza">01 ativo, 02 passivo, 03 patrimônio líquido, 04 resultado.</param>
/// <param name="Referencial">Só os números do código oficial. Nulo quando a empresa não ligou a conta a nenhum.</param>
/// <param name="Debitos">A soma do período, sempre positiva, como a dos créditos.</param>
/// <param name="Resultado">O saldo antes de encerrar o resultado. Zero em conta de balanço.</param>
public sealed record ContaDaEcd(
    string Codigo, string Nome, string Natureza, string? Referencial, decimal SaldoInicial, decimal Debitos, decimal Creditos, decimal SaldoFinal, decimal Resultado);

/// <summary>O que o programa usa de uma ECD.</summary>
public sealed record Ecd
{
    public required string Nome { get; init; }
    public required string Cnpj { get; init; }
    public required string Uf { get; init; }
    public required DateOnly Inicio { get; init; }
    public required DateOnly Fim { get; init; }

    /// <summary>1 é Lucro Real, 2 é Presumido. Nulo quando a empresa não usa o plano oficial.</summary>
    public int? PlanoReferencial { get; init; }

    /// <summary>Falso quando o arquivo não traz a apuração do resultado: sem ela não há venda nem despesa.</summary>
    public bool TemResultado { get; init; }
    public required IReadOnlyList<ContaDaEcd> Contas { get; init; }
    public required IReadOnlyList<Aviso> Avisos { get; init; }

    public int Meses => (Fim.Year - Inicio.Year) * 12 + Fim.Month - Inicio.Month + 1;
}
