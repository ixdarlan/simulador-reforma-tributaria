using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Simulador.Motor;

namespace Simulador.Relatorio;

/// <summary>Uma simulação guardada em arquivo.</summary>
public sealed record Caso(Operacao Operacao, Hipoteses Hipoteses);

public static class ArquivoDeCaso
{
    public const int Formato = 1;
    public const string NaoAbriu = "Não consegui abrir este arquivo. A simulação atual foi mantida.";

    public const string VersaoNova = "Este arquivo é de uma versão mais nova. Atualize o programa.";

    /// <summary>A lista de produtos começa no 2: a 2.5.1, que não a conhece, pede para atualizar em vez de dizer que não abriu.</summary>
    public const int FormatoDoCadastro = 2;

    public const string TipoCadastro = "cadastro";

    /// <summary>O motivo, para quem tentou ler e não conseguiu.</summary>
    public static string PorQueNao(string json) => Tentar(() =>
    {
        var raiz = JsonDocument.Parse(json).RootElement;
        var ultimo = raiz.TryGetProperty("tipo", out var tipo) && tipo.GetString() == TipoCadastro ? FormatoDoCadastro : Formato;
        return raiz.TryGetProperty("formato", out var f) && f.GetInt32() > ultimo ? VersaoNova : null;
    }) ?? NaoAbriu;

    /// <summary>O jeito de todos os arquivos do programa: número como texto, nomes em português, sem campo vazio.</summary>
    public static JsonSerializerOptions Opcoes { get; } = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        NewLine = "\n",
        IgnoreReadOnlyProperties = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false), new DecimalComoTexto() },
    };

    private const string TipoComparacao = "comparacao";

    private sealed record Conteudo(int Formato, Operacao? Operacao, Hipoteses? Hipoteses);

    private sealed record Lado(Operacao? Operacao, Hipoteses? Hipoteses);

    /// <summary>Sem "operacao" na raiz: a versão 1 recusa o arquivo, em vez de abrir só metade dele.</summary>
    private sealed record Comparacao(int Formato, string? Tipo, Lado? A, Lado? B);

    public static string Escrever(Caso caso) => JsonSerializer.Serialize(new Conteudo(Formato, caso.Operacao, caso.Hipoteses), Opcoes) + "\n";

    public static string EscreverComparacao(Caso a, Caso b) =>
        JsonSerializer.Serialize(new Comparacao(Formato, TipoComparacao, new(a.Operacao, a.Hipoteses), new(b.Operacao, b.Hipoteses)), Opcoes) + "\n";

    /// <summary>Nulo quando o arquivo está estragado, é de versão futura ou tem um valor que o programa não aceita.</summary>
    public static Caso? Ler(string json, ITabelas tabelas) =>
        Tentar(() => JsonSerializer.Deserialize<Conteudo>(json, Opcoes) is { Formato: Formato } c ? Conferir(c.Operacao, c.Hipoteses, tabelas) : null);

    /// <summary>As duas vendas de uma comparação. Nulo quando o arquivo é outra coisa ou uma delas não serve.</summary>
    public static (Caso A, Caso B)? LerComparacao(string json, ITabelas tabelas)
    {
        var c = Tentar(() => JsonSerializer.Deserialize<Comparacao>(json, Opcoes));
        return c is { Formato: Formato, Tipo: TipoComparacao, A: { } a, B: { } b }
            && Tentar(() => Conferir(a.Operacao, a.Hipoteses, tabelas)) is { } casoA && Tentar(() => Conferir(b.Operacao, b.Hipoteses, tabelas)) is { } casoB
                ? (casoA, casoB)
                : null;
    }

    private static Caso? Conferir(Operacao? operacao, Hipoteses? hipoteses, ITabelas tabelas)
    {
        if (operacao is not { Hoje: not null } op || Validador.Validar(op, hipoteses ?? new()).Count > 0)
        {
            return null;
        }
        // Crédito corrigido à mão é da conta da empresa: em uma venda, ninguém o veria na tela.
        var caso = new Caso(op with { Creditos = null }, hipoteses ?? new());
        // Estado, classificação ou cenário desconhecido só aparece ao calcular.
        tabelas.IcmsInterno(op.Origem);
        tabelas.IcmsInterno(op.Destino);
        Comparador.Comparar(caso.Operacao, caso.Hipoteses, tabelas);
        return caso;
    }

    /// <summary>Nulo no lugar de qualquer erro que um arquivo estragado causa.</summary>
    public static T? Tentar<T>(Func<T?> ler)
        where T : class
    {
        try
        {
            return ler();
        }
        catch (Exception e) when (e is JsonException or ArgumentException or KeyNotFoundException or InvalidOperationException or OverflowException or NullReferenceException or FormatException)
        {
            return null;
        }
    }

    private sealed class DecimalComoTexto : JsonConverter<decimal>
    {
        public override decimal Read(ref Utf8JsonReader reader, Type tipo, JsonSerializerOptions options) =>
            reader.TokenType == JsonTokenType.String
            && decimal.TryParse(reader.GetString(), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var valor)
                ? valor
                : throw new JsonException("Número precisa ser texto, com ponto decimal.");

        public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString("0.############", CultureInfo.InvariantCulture));
    }
}
