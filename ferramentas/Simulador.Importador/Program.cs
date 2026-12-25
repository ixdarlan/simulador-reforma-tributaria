using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

// Uso, na raiz do repositório:
//   importador base <pasta da calculadora oficial>   gera classificacao.json, ncm.json e nbs.json
//   importador manifesto                             refaz o SHA-256 de cada arquivo
var destino = Path.Combine("dados", "parametros");
var opcoes = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, NewLine = "\n" };

switch (args)
{
    case ["base", var pasta]:
        using (var banco = Base.Abrir(Path.Combine(pasta, "flyway", "sql")))
        {
            Base.ConferirContagens(banco);
            Gravar("classificacao.json", Exportacao.Classificacoes(banco, Path.Combine(AppContext.BaseDirectory, "Correcoes.json")));
            Gravar("ncm.json", Exportacao.Nomes(banco, "NCM"));
            Gravar("nbs.json", Exportacao.Nomes(banco, "NBS"));
        }
        GravarManifesto(Git(pasta));
        return 0;
    case ["manifesto"]:
        using (var atual = JsonDocument.Parse(File.ReadAllText(Path.Combine("dados", "manifesto.json"))))
        {
            GravarManifesto(atual.RootElement.GetProperty("commit").GetString()!);
        }
        return 0;
    default:
        Console.Error.WriteLine("Uso: importador base <pasta da calculadora oficial> | importador manifesto");
        return 1;
}

void Gravar(string nome, object conteudo) =>
    File.WriteAllText(Path.Combine(destino, nome), JsonSerializer.Serialize(conteudo, opcoes) + "\n");

void GravarManifesto(string commit)
{
    using var normas = JsonDocument.Parse(File.ReadAllText(Path.Combine(destino, "normas.json")));
    var arquivos = Directory.GetFiles(destino, "*.json").Order(StringComparer.Ordinal).ToDictionary(
        a => Path.GetFileName(a),
        a => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(a))));
    var manifesto = new
    {
        tabelas = normas.RootElement.GetProperty("normas").EnumerateArray().Max(n => n.GetProperty("lidoEm").GetString()),
        origem = "https://github.com/ReceitaFederal/calculadora-rtc-regime-regular",
        versaoDaCalculadora = "1.7.3",
        versaoDaBase = "V0074",
        commit,
        licenca = "MIT, Copyright (c) 2026 Receita Federal do Brasil",
        geradosDaBaseOficial = new[] { "classificacao.json", "nbs.json", "ncm.json" },
        sha256 = arquivos,
    };
    File.WriteAllText(Path.Combine("dados", "manifesto.json"), JsonSerializer.Serialize(manifesto, opcoes) + "\n");
    Console.WriteLine($"Manifesto com {arquivos.Count} arquivos.");
}

static string Git(string pasta)
{
    using var p = Process.Start(new ProcessStartInfo("git", ["-C", pasta, "rev-parse", "HEAD"]) { RedirectStandardOutput = true })!;
    return p.StandardOutput.ReadToEnd().Trim();
}

internal static partial class Base
{
    private const int UltimaVersao = 74;

    public static SqliteConnection Abrir(string sql)
    {
        var banco = new SqliteConnection("Data Source=:memory:");
        banco.Open();
        Executar(banco, "PRAGMA foreign_keys = OFF;");
        var scripts = Directory.GetFiles(Path.Combine(sql, "criacao"), "B*.sql")
            .Concat(Directory.GetFiles(Path.Combine(sql, "manutencao"), "V*.sql"))
            .Where(a => Numero().IsMatch(Path.GetFileName(a)))
            .Select(a => (Arquivo: a, Versao: int.Parse(Numero().Match(Path.GetFileName(a)).Value)))
            .Where(s => s.Versao <= UltimaVersao)
            .OrderBy(s => s.Versao);
        foreach (var (arquivo, versao) in scripts)
        {
            var texto = ChavesEstrangeiras().Replace(File.ReadAllText(arquivo), "");
            // O V0016 já abre a própria transação.
            Executar(banco, versao == 16 ? texto : $"BEGIN;\n{texto}\n;COMMIT;");
        }
        using var orfaos = Consultar(banco, "PRAGMA foreign_key_check");
        return orfaos.Read() ? throw new InvalidOperationException("A base oficial tem chaves sem par.") : banco;
    }

    /// <summary>Se a base mudou, alguém precisa olhar antes de aceitar.</summary>
    public static void ConferirContagens(SqliteConnection banco)
    {
        var esperado = new Dictionary<string, long>
        {
            ["CLASSIFICACAO_TRIBUTARIA"] = 202,
            ["SITUACAO_TRIBUTARIA"] = 25,
            ["ANEXO"] = 821,
            ["PERCENTUAL_REDUCAO"] = 519,
            ["NCM_APLICAVEL"] = 1372,
            ["NBS_APLICAVEL"] = 118,
            ["NCM"] = 15162,
            ["NBS"] = 1237,
        };
        foreach (var (tabela, linhas) in esperado)
        {
            using var r = Consultar(banco, $"SELECT count(*) FROM {tabela}");
            r.Read();
            if (r.GetInt64(0) != linhas)
            {
                throw new InvalidOperationException($"{tabela}: esperava {linhas} linhas e achei {r.GetInt64(0)}.");
            }
        }
    }

    /// <summary>O comando fica vivo: descartá-lo fecharia o leitor que volta daqui.</summary>
    public static SqliteDataReader Consultar(SqliteConnection banco, string sql)
    {
        var comando = banco.CreateCommand();
        comando.CommandText = sql;
        return comando.ExecuteReader();
    }

    private static void Executar(SqliteConnection banco, string sql)
    {
        using var comando = banco.CreateCommand();
        comando.CommandText = sql;
        comando.ExecuteNonQuery();
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex Numero();

    [GeneratedRegex(@"^\s*PRAGMA\s+foreign_keys.*$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex ChavesEstrangeiras();
}

internal static partial class Exportacao
{
    private const string Hoje = "2026-12-23";
    private static readonly string[] ComConta = ["000", "200", "011"];

    /// <summary>Código e descrição, na ordem, só dos que estão em vigor.</summary>
    public static SortedDictionary<string, string> Nomes(SqliteConnection banco, string tabela)
    {
        var nomes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        using var r = Base.Consultar(banco, $"SELECT {tabela}_CD, {tabela}_DESCRICAO FROM {tabela} WHERE {tabela}_FIM_VIGENCIA IS NULL OR {tabela}_FIM_VIGENCIA >= '{Hoje}'");
        while (r.Read())
        {
            nomes[r.GetString(0)] = Limpar(r.GetString(1));
        }
        return nomes;
    }

    public static object Classificacoes(SqliteConnection banco, string arquivoDeCorrecoes)
    {
        using var correcoes = JsonDocument.Parse(File.ReadAllText(arquivoDeCorrecoes));
        var raiz = correcoes.RootElement;
        var creditos = raiz.GetProperty("creditos").EnumerateArray().ToDictionary(c => c.GetProperty("codigo").GetString()!, c => c.GetProperty("credito").GetBoolean());
        var ressalvas = Textos(raiz.GetProperty("ressalvas"), "codigos");
        var motivos = Textos(raiz.GetProperty("motivos"), "situacoes");
        var semConta = raiz.GetProperty("semConta").EnumerateArray().ToDictionary(c => c.GetProperty("codigo").GetString()!, c => c.GetProperty("texto").GetString()!);

        var ncm = Produtos(banco, "NCM");
        var nbs = Produtos(banco, "NBS");
        ILookup<(string, string), JsonElement> Bloco(string nome) => raiz.GetProperty(nome).EnumerateArray().ToLookup(
            x => (x.GetProperty("codigo").GetString()!, x.GetProperty("tipo").GetString()!));
        var (acrescentados, excecoes, partes) = (Bloco("produtos"), Bloco("excecoes"), Bloco("partes"));
        List<object> Alcance(Dictionary<long, SortedDictionary<string, SortedSet<string>>> daBase, long id, string codigo, string tipo)
        {
            var produtos = daBase.GetValueOrDefault(id, []).ToDictionary(p => p.Key, p => Linha(p.Key, p.Value.Count == 0 ? null : p.Value));
            foreach (var produto in acrescentados[(codigo, tipo)])
            {
                foreach (var prefixo in Lista(produto, "prefixos"))
                {
                    var linha = Linha(prefixo, null);
                    produtos.Add(prefixo, linha);
                    if (produto.TryGetProperty("opcao", out _))
                    {
                        linha["opcao"] = true;
                    }
                    Anotar(linha, produto);
                }
            }
            foreach (var excecao in excecoes[(codigo, tipo)])
            {
                var prefixo = excecao.GetProperty("prefixo").GetString()!;
                if (!produtos.TryGetValue(prefixo, out var linha))
                {
                    throw new InvalidOperationException($"Correcoes.json muda a exceção de {prefixo} em {codigo}, e a base não tem mais essa linha.");
                }
                linha["exceto"] = Lista(excecao, "exceto");
                if (Anotar(linha, excecao))
                {
                    // Só está em aberto o que a base tira a mais.
                    linha["foraDaBase"] = daBase[id][prefixo];
                }
            }
            foreach (var parte in partes[(codigo, tipo)])
            {
                foreach (var prefixo in Lista(parte, "prefixos"))
                {
                    if (!produtos.Keys.Any(p => prefixo.StartsWith(p, StringComparison.Ordinal)))
                    {
                        throw new InvalidOperationException($"Correcoes.json dá nome a uma parte de {prefixo} em {codigo}, e a base não tem mais esse código.");
                    }
                    var linha = produtos.TryGetValue(prefixo, out var daLei) ? daLei : produtos[prefixo] = Linha(prefixo, null);
                    var campo = parte.TryGetProperty("nome", out _) ? "nome" : "condicao";
                    linha[campo] = parte.GetProperty(campo).GetString();
                    Anotar(linha, parte);
                }
            }
            return [.. produtos.Values];
        }
        static bool Anotar(Dictionary<string, object?> linha, JsonElement e)
        {
            var temPonto = e.TryGetProperty("ponto", out var ponto);
            if (temPonto)
            {
                linha["ponto"] = ponto.GetString();
            }
            return temPonto;
        }
        static List<string> Lista(JsonElement e, string campo) => [.. e.GetProperty(campo).EnumerateArray().Select(x => x.GetString()!)];
        static Dictionary<string, object?> Linha(string codigo, IReadOnlyCollection<string>? exceto) => new() { ["codigo"] = codigo, ["exceto"] = exceto };

        var lista = new List<object>();
        // Tributo 1 é o Seletivo, que tem códigos próprios e repetidos. Aqui entram só os de CBS (2) e IBS (3).
        using var r = Base.Consultar(banco, $"""
            SELECT c.CLTR_ID, c.CLTR_CD, c.CLTR_DESCRICAO, s.SITR_CD, c.CLTR_IN_APROPRIACAO_CREDITOS_ADQUIRENTES_CBS,
                   (SELECT PERE_VALOR FROM PERCENTUAL_REDUCAO WHERE PERE_CLTR_ID = c.CLTR_ID AND PERE_TBTO_ID = 2),
                   (SELECT PERE_VALOR FROM PERCENTUAL_REDUCAO WHERE PERE_CLTR_ID = c.CLTR_ID AND PERE_TBTO_ID = 3),
                   (SELECT f.FDLG_TEXTO_CURTO FROM FUNDAMENTACAO_CLASSIFICACAO x JOIN FUNDAMENTACAO_LEGAL f ON f.FDLG_ID = x.FDCL_FDLG_ID WHERE x.FDCL_CLTR_ID = c.CLTR_ID LIMIT 1)
            FROM CLASSIFICACAO_TRIBUTARIA c JOIN SITUACAO_TRIBUTARIA s ON s.SITR_ID = c.CLTR_SITR_ID
            WHERE s.SITR_ID NOT IN (SELECT TRST_SITR_ID FROM TRIBUTO_SITUACAO_TRIBUTARIA WHERE TRST_TBTO_ID = 1)
              AND (c.CLTR_FIM_VIGENCIA IS NULL OR c.CLTR_FIM_VIGENCIA >= '{Hoje}')
            ORDER BY c.CLTR_CD
            """);
        while (r.Read())
        {
            var id = r.GetInt64(0);
            var codigo = r.GetString(1);
            var situacao = r.GetString(3);
            var temConta = ComConta.Contains(situacao) && !semConta.ContainsKey(codigo);
            lista.Add(new
            {
                codigo,
                descricao = Limpar(r.GetString(2)).TrimEnd('.'),
                artigo = r.IsDBNull(7) ? "LC 214/2025" : r.GetString(7) is var a && a.StartsWith("Art") ? "LC 214/2025, a" + a[1..] : a,
                reducaoCbs = Porcentagem(r, 5),
                reducaoIbs = Porcentagem(r, 6),
                credito = creditos.TryGetValue(codigo, out var corrigido) ? corrigido : !r.IsDBNull(4) && r.GetInt64(4) == 1,
                temConta,
                motivoSemConta = temConta ? null : semConta.GetValueOrDefault(codigo) ?? motivos[situacao],
                ressalva = ressalvas.GetValueOrDefault(codigo),
                ncm = Alcance(ncm, id, codigo, "ncm"),
                nbs = Alcance(nbs, id, codigo, "nbs"),
            });
        }
        return new { versao = "V0074", classificacoes = lista };
    }

    /// <summary>
    /// Por classificação, cada código e o que sai dele. A base repete o código em várias linhas, com uma exceção em cada:
    /// aqui ele vem uma vez, com todas.
    /// </summary>
    private static Dictionary<long, SortedDictionary<string, SortedSet<string>>> Produtos(SqliteConnection banco, string tipo)
    {
        var (p, e) = tipo == "NCM" ? ("NCMA", "ENCM") : ("NBSA", "ENBS");
        var produtos = new Dictionary<long, SortedDictionary<string, SortedSet<string>>>();
        using var r = Base.Consultar(banco, $"""
            SELECT {p}_CLTR_ID, {p}_{tipo}_CD, {e}_{tipo}_CD
            FROM {tipo}_APLICAVEL LEFT JOIN EXCECAO_{tipo}_APLICAVEL ON {e}_{p}_ID = {p}_ID AND ({e}_FIM_VIGENCIA IS NULL OR {e}_FIM_VIGENCIA >= '{Hoje}')
            WHERE {p}_FIM_VIGENCIA IS NULL OR {p}_FIM_VIGENCIA >= '{Hoje}'
            """);
        while (r.Read())
        {
            var daClasse = produtos.TryGetValue(r.GetInt64(0), out var codigos) ? codigos : produtos[r.GetInt64(0)] = new(StringComparer.Ordinal);
            var exceto = daClasse.TryGetValue(r.GetString(1), out var lista) ? lista : daClasse[r.GetString(1)] = new(StringComparer.Ordinal);
            if (!r.IsDBNull(2))
            {
                exceto.Add(r.GetString(2));
            }
        }
        return produtos;
    }

    private static Dictionary<string, string> Textos(JsonElement lista, string chaves) =>
        lista.EnumerateArray()
            .SelectMany(i => i.GetProperty(chaves).EnumerateArray().Select(c => (Chave: c.GetString()!, Texto: i.GetProperty("texto").GetString()!)))
            .ToDictionary(i => i.Chave, i => i.Texto);

    private static string Porcentagem(SqliteDataReader r, int coluna) =>
        r.IsDBNull(coluna) ? "0" : r.GetDecimal(coluna).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Tira os traços de nível e as marcas de itálico da tabela oficial.</summary>
    private static string Limpar(string texto) => Espacos().Replace(Marcas().Replace(texto, ""), " ").TrimStart('-', ' ').Trim();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Marcas();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacos();
}
