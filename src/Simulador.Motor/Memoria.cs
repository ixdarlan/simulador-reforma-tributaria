namespace Simulador.Motor;

/// <summary>Um número do resultado, com a conta e a lei que o explicam.</summary>
public sealed record LinhaDeMemoria(
    string Id,
    string Titulo,
    string Formula,
    IReadOnlyList<Operando> Operandos,
    decimal Valor,
    Situacao Situacao,
    IReadOnlyList<Fonte> Fontes,
    string Unidade = Operando.Real);

public sealed record Operando(string Nome, decimal Valor, string Unidade)
{
    public const string Real = "R$";
    public const string Porcentagem = "%";

    public static Operando Reais(string nome, decimal valor) => new(nome, valor, Real);

    public static Operando Porcento(string nome, decimal valor) => new(nome, valor, Porcentagem);
}

public sealed class Memoria
{
    private readonly List<LinhaDeMemoria> _linhas = [];

    public IReadOnlyList<LinhaDeMemoria> Linhas => _linhas;

    /// <summary>A mais fraca entre as registradas.</summary>
    public Situacao Situacao => _linhas.Count == 0 ? Situacao.Oficial : _linhas.Max(l => l.Situacao);

    /// <summary>A fórmula usa {0}, {1}… no lugar de cada operando.</summary>
    public decimal Registrar(
        string id,
        string titulo,
        string formula,
        IReadOnlyList<Operando> operandos,
        decimal valor,
        Situacao situacao,
        IReadOnlyList<Fonte> fontes,
        string unidade = Operando.Real)
    {
        if (fontes.Count == 0)
        {
            throw new ArgumentException($"A linha '{id}' não tem fonte.", nameof(fontes));
        }
        _linhas.Add(new LinhaDeMemoria(id, titulo, formula, operandos, valor, situacao, fontes, unidade));
        return valor;
    }
}
