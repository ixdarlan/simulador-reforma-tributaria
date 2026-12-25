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

    /// <summary>O id da linha de um tributo: "icms", "ibsEstado".</summary>
    public static string IdDe(Tributo tributo) => tributo.ToString() is var nome ? char.ToLowerInvariant(nome[0]) + nome[1..] : "";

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

    /// <summary>"{0} + {1}", só com as partes que não são zero. Quando são todas, o texto no lugar da conta.</summary>
    public decimal Somar(string id, string titulo, IEnumerable<Operando> partes, string semNenhuma, Situacao situacao, IReadOnlyList<Fonte> fontes)
    {
        Operando[] somadas = [.. partes.Where(p => p.Valor != 0)];
        var formula = somadas.Length == 0 ? semNenhuma : string.Join(" + ", somadas.Select((_, i) => $"{{{i}}}"));
        return Registrar(id, titulo, formula, somadas, somadas.Sum(p => p.Valor), situacao, fontes);
    }
}
