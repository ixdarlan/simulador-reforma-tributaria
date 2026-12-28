using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Sped;

public enum Como { Lido, Deduzido, FaltaResponder, ForaDaConta }

public enum GrupoDeItens { Empresa, Vendas, Compras, EstoqueEPrazos, ForaDaConta }

/// <summary>Uma linha da tabela Conferir.</summary>
/// <param name="Valor">Já escrito: a média do mês, uma porcentagem, um nome.</param>
/// <param name="DeOnde">O registro e a conta, ou a conta de cabeça que levou ao número.</param>
/// <param name="Conta">Só na conta sem área, para a pessoa dizer se dá crédito.</param>
public sealed record ItemLido(string Id, GrupoDeItens Grupo, string Nome, string Valor, Como Como, string DeOnde, string? Motivo = null, string? Conta = null);

/// <summary>Uma resposta pronta, para a pergunta que não pede número.</summary>
public sealed record Opcao(string Texto, decimal Valor);

/// <summary>Uma pergunta respondida com uma porcentagem, um valor em reais ou, se houver opções, com uma delas.</summary>
/// <param name="EfeitoEmReais">Quanto a resposta <paramref name="Exemplo"/> muda, por mês, em 2027.</param>
public sealed record Pergunta(string Id, string Texto, string PorQue, decimal EfeitoEmReais, decimal Exemplo, IReadOnlyList<Opcao>? Opcoes = null, bool EmReais = false);

/// <summary>O número que a conta do programa dá, ao lado do que o arquivo traz.</summary>
public sealed record Conferencia(string Nome, decimal NaConta, decimal NoArquivo, string SeNaoBate)
{
    private const decimal Folga = 0.02m;

    public string RotuloDaConta { get; init; } = "Na conta";

    public string RotuloDoArquivo { get; init; } = "No arquivo";

    public string SeBate { get; init; } = "Confere.";

    public bool Bate => Math.Abs(NaConta - NoArquivo) <= Math.Max(1, Math.Abs(NoArquivo) * Folga);
}

public sealed record Rascunho(
    DadosDaEmpresa Empresa, IReadOnlyList<ItemLido> Itens, IReadOnlyList<Pergunta> Perguntas, IReadOnlyList<Conferencia> Conferencias, IReadOnlyList<Aviso> Avisos);
