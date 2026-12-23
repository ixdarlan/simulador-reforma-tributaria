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

    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        NewLine = "\n",
        IgnoreReadOnlyProperties = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false), new DecimalComoTexto() },
    };

    private sealed record Conteudo(int Formato, Operacao? Operacao, Hipoteses? Hipoteses);

    public static string Escrever(Caso caso) => JsonSerializer.Serialize(new Conteudo(Formato, caso.Operacao, caso.Hipoteses), Opcoes) + "\n";

    /// <summary>Nulo quando o arquivo está estragado, é de versão futura ou tem um valor que o programa não aceita.</summary>
    public static Caso? Ler(string json, ITabelas tabelas)
    {
        try
        {
            var c = JsonSerializer.Deserialize<Conteudo>(json, Opcoes);
            if (c is not { Formato: Formato, Operacao: { Hoje: not null } op } || Validador.Validar(op, c.Hipoteses ?? new()).Count > 0)
            {
                return null;
            }
            var caso = new Caso(op, c.Hipoteses ?? new());
            // Estado, classificação ou cenário desconhecido só aparece ao calcular.
            tabelas.IcmsInterno(op.Origem);
            tabelas.IcmsInterno(op.Destino);
            Comparador.Comparar(caso.Operacao, caso.Hipoteses, tabelas);
            return caso;
        }
        catch (Exception e) when (e is JsonException or ArgumentException or KeyNotFoundException or InvalidOperationException or OverflowException or NullReferenceException)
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
