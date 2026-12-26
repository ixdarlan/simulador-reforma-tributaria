using System.Reflection;
using System.Text;
using System.Text.Json;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.Cli;

public static class Programa
{
    private const string Ajuda = """
        simulador simular <caso.json> [--json]   compara a venda hoje e em cada período
        simulador verificar [pasta]              confere as tabelas e os exemplos
        simulador tabelas                        lista as alíquotas com situação e fonte
        simulador tudo --saida <pasta>           gera as tabelas e figuras da documentação
        """;

    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        return Executar(args, Console.Out, Console.Error);
    }

    /// <summary>0 quando deu certo, 1 quando não.</summary>
    public static int Executar(string[] args, TextWriter saida, TextWriter erro)
    {
        switch (args)
        {
            case ["simular", var arquivo, .. var resto]:
                return Simular(arquivo, resto.Contains("--json"), saida, erro);
            case ["verificar", .. var resto]:
                return Verificar(resto.FirstOrDefault() ?? ".", saida, erro);
            case ["tabelas"]:
                saida.Write(Documentos.Aliquotas(TabelasEmbutidas.Carregar()));
                return 0;
            case ["tudo", "--saida", var pasta]:
                foreach (var (nome, conteudo) in Documentos.Gerar(TabelasEmbutidas.Carregar(), "exemplos"))
                {
                    var caminho = Path.Combine(pasta, nome);
                    Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
                    File.WriteAllText(caminho, conteudo);
                }
                return 0;
            case ["--versao"]:
                saida.WriteLine(typeof(Programa).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]);
                return 0;
            default:
                erro.WriteLine(Ajuda);
                return args is ["--ajuda"] ? 0 : 1;
        }
    }

    /// <summary>Arquivo de empresa tem "tipo": "empresa" na raiz. Não é venda, então o comando recusa.</summary>
    private static bool EhArquivoDeEmpresa(string texto)
    {
        try
        {
            using var doc = JsonDocument.Parse(texto);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("tipo", out var tipo)
                && tipo.ValueKind == JsonValueKind.String
                && tipo.GetString() == "empresa";
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static int Simular(string arquivo, bool json, TextWriter saida, TextWriter erro)
    {
        var tabelas = TabelasEmbutidas.Carregar();
        var texto = File.Exists(arquivo) ? File.ReadAllText(arquivo) : null;
        if (texto is null || ArquivoDeCaso.Ler(texto, tabelas) is not { } caso)
        {
            erro.WriteLine(texto is not null && EhArquivoDeEmpresa(texto)
                ? $"{arquivo} é um arquivo de empresa. O comando simular aceita apenas arquivo de venda."
                : $"Não consegui abrir {arquivo}.");
            return 1;
        }
        var r = Comparador.Comparar(caso.Operacao, caso.Hipoteses, tabelas);
        saida.Write(json
            ? JsonSerializer.Serialize(new { tabelas = tabelas.Versao, resultado = r }, ParaDados) + "\n"
            : Exportacao.Terminal(caso.Operacao, caso.Hipoteses, r, tabelas.Versao));
        return 0;
    }

    private static readonly JsonSerializerOptions ParaDados = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private static int Verificar(string raiz, TextWriter saida, TextWriter erro)
    {
        var pasta = Path.Combine(raiz, "dados", "parametros");
        if (!Directory.Exists(pasta))
        {
            erro.WriteLine($"Não achei {pasta}. Rode na raiz do repositório.");
            return 1;
        }
        var erros = VerificadorDeTabelas.Verificar(pasta).ToList();
        var exemplos = Directory.GetFiles(Path.Combine(raiz, "exemplos"), "*.json");
        if (erros.Count == 0)
        {
            var tabelas = TabelasEmbutidas.DePasta(pasta);
            erros.AddRange(exemplos.Where(e => ArquivoDeCaso.Ler(File.ReadAllText(e), tabelas) is null).Select(e => $"{e}: não abre"));
        }
        erros.ForEach(erro.WriteLine);
        if (erros.Count > 0)
        {
            return 1;
        }
        saida.WriteLine($"Tudo certo: tabelas e {exemplos.Length} exemplos.");
        return 0;
    }
}
