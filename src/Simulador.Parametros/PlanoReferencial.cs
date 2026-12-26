namespace Simulador.Parametros;

/// <summary>Uma conta do plano oficial da Receita, com o que o programa faz com ela.</summary>
/// <param name="Compra">Que compra é, quando o papel é despesa: energia, aluguel, servico…</param>
/// <param name="Motivo">Por que fica fora da conta.</param>
public sealed record ContaReferencial(string Codigo, string Papel, string? Compra, string? Motivo);

/// <summary>Conta sem código oficial: o nome dela leva a um. Lado é debito ou credito.</summary>
public sealed record NomeDeConta(string Lado, List<string> Palavras, string Codigo, string? Compra);

/// <summary>De que conta da contabilidade para que área da empresa.</summary>
public sealed record PlanoReferencial(string Fonte, string Situacao, List<ContaReferencial> Contas, List<NomeDeConta> Nomes)
{
    public static PlanoReferencial Carregar() => LeitorDeTabelas.DoPrograma.Ler<PlanoReferencial>("plano-referencial.json");
}
