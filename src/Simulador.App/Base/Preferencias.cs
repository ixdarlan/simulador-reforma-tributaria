using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Simulador.App.Base;

public enum TemaEscolhido { Windows, Claro, Escuro }

/// <summary>O que a pessoa escolheu para o programa. Cada mudança é gravada na hora, sobre o que estiver na pasta: outra janela pode ter mudado o resto.</summary>
public sealed class Preferencias : Observavel
{
    private const string Arquivo = "preferencias.json";
    private readonly PastaDoPrograma _pasta;
    private Conteudo _c;

    public Preferencias(PastaDoPrograma pasta)
    {
        _pasta = pasta;
        _c = NaPasta();
    }

    private sealed record Conteudo
    {
        public TemaEscolhido Tema { get; init; }

        public int Zoom { get; init; } = Ampliacao.Normal;

        public string? UltimaPasta { get; init; }

        public bool GuardarRecentes { get; init; } = true;

        public bool GuardarRecuperacao { get; init; } = true;

        public bool GuardarColunas { get; init; } = true;
    }

    public TemaEscolhido Tema { get => _c.Tema; set => Trocar(c => c with { Tema = value }); }

    // Um botão para cada tema. Quem perde a marca avisa com falso, que não escolhe nada.
    public bool TemaDoWindows { get => Tema == TemaEscolhido.Windows; set => Tema = value ? TemaEscolhido.Windows : Tema; }

    public bool TemaClaro { get => Tema == TemaEscolhido.Claro; set => Tema = value ? TemaEscolhido.Claro : Tema; }

    public bool TemaEscuro { get => Tema == TemaEscolhido.Escuro; set => Tema = value ? TemaEscolhido.Escuro : Tema; }

    /// <summary>Em porcentagem, no passo mais perto. O arquivo pode ter sido mexido à mão.</summary>
    public int Zoom { get => Ampliacao.Acertar(_c.Zoom); set => Trocar(c => c with { Zoom = Ampliacao.Acertar(value) }); }

    /// <summary>Onde as caixas de abrir e salvar começam.</summary>
    public string? UltimaPasta { get => _c.UltimaPasta; set => Trocar(c => c with { UltimaPasta = c.GuardarRecentes ? value : null }); }

    public bool GuardarRecentes
    {
        get => _c.GuardarRecentes;
        set => Trocar(c => c with { GuardarRecentes = value, UltimaPasta = value ? c.UltimaPasta : null });
    }

    public bool GuardarRecuperacao { get => _c.GuardarRecuperacao; set => Trocar(c => c with { GuardarRecuperacao = value }); }

    public bool GuardarColunas { get => _c.GuardarColunas; set => Trocar(c => c with { GuardarColunas = value }); }

    /// <summary>Por que nada fica guardado. Vazio quando está tudo certo.</summary>
    public string Motivo => _pasta.Motivo;

    public string Onde => _pasta.Caminho is { } pasta && Motivo.Length == 0 ? $"Fica em {pasta}. Nada sai deste computador." : "";

    public void Apagar()
    {
        _pasta.Apagar(Arquivo);
        _c = new();
        Avisar();
    }

    private Conteudo NaPasta() => Json.Ler<Conteudo>(_pasta.Ler(Arquivo)) ?? new();

    private void Trocar(Func<Conteudo, Conteudo> mudar)
    {
        var antes = NaPasta();
        var novas = mudar(antes);
        if (novas != antes)
        {
            _pasta.Gravar(Arquivo, Json.Escrever(novas));
        }
        if (novas != _c)
        {
            _c = novas;
            Avisar();
        }
    }
}

/// <summary>Os arquivos que são só do programa. Estragado é o mesmo que não ter.</summary>
internal static class Json
{
    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static string Escrever<T>(T valor) => JsonSerializer.Serialize(valor, Opcoes);

    public static T? Ler<T>(string? texto)
        where T : class
    {
        try
        {
            return texto is null ? null : JsonSerializer.Deserialize<T>(texto, Opcoes);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
