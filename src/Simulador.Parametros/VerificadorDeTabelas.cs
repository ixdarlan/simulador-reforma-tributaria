using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace Simulador.Parametros;

/// <summary>Confere os arquivos de tabela antes de eles virarem conta. Lista vazia quer dizer que está tudo certo.</summary>
public static class VerificadorDeTabelas
{
    private static readonly string[] Situacoes = ["oficial", "informado", "interpretacao", "emDisputa", "projecao"];

    public static IReadOnlyList<string> Verificar(string pasta)
    {
        var erros = new List<string>();
        var parametros = new List<JsonElement>();
        var normas = new HashSet<string>();
        foreach (var arquivo in Directory.GetFiles(pasta, "*.json").Order(StringComparer.Ordinal))
        {
            JsonElement raiz;
            try
            {
                using var documento = JsonDocument.Parse(File.ReadAllText(arquivo));
                raiz = documento.RootElement.Clone();
            }
            catch (JsonException e)
            {
                erros.Add($"{Path.GetFileName(arquivo)}: não é um JSON válido ({e.Message})");
                continue;
            }
            switch (Path.GetFileName(arquivo))
            {
                case "normas.json":
                    VerificarNormas(raiz, normas, erros);
                    break;
                case "simples.json":
                    VerificarSimples(raiz, erros);
                    break;
                case "servicos.json":
                    VerificarServicos(raiz, normas, erros);
                    break;
                case "seletivo.json":
                    parametros.AddRange(raiz.GetProperty("produtos").EnumerateArray().SelectMany(p => p.GetProperty("parametros").EnumerateArray()));
                    break;
                default:
                    if (raiz.TryGetProperty("parametros", out var lista))
                    {
                        parametros.AddRange(lista.EnumerateArray());
                    }
                    break;
            }
        }
        foreach (var parametro in parametros)
        {
            VerificarParametro(parametro, normas, erros);
        }
        VerificarVigencias(parametros, erros);
        VerificarManifesto(pasta, erros);
        return erros;
    }

    private static void VerificarNormas(JsonElement raiz, HashSet<string> normas, List<string> erros)
    {
        foreach (var norma in raiz.GetProperty("normas").EnumerateArray())
        {
            var id = Texto(norma, "id");
            if (!normas.Add(id))
            {
                erros.Add($"norma {id}: repetida");
            }
            if (!Uri.TryCreate(Texto(norma, "url"), UriKind.Absolute, out var url) || url.Scheme != "https")
            {
                erros.Add($"norma {id}: link inválido");
            }
            if (!Dia(norma, "lidoEm", out _))
            {
                erros.Add($"norma {id}: sem data de leitura");
            }
        }
    }

    private static void VerificarParametro(JsonElement p, HashSet<string> normas, List<string> erros)
    {
        var id = Texto(p, "id");
        if (!p.TryGetProperty("valor", out var valor) || valor.ValueKind != JsonValueKind.String)
        {
            erros.Add($"{id}: valor deve ser texto");
        }
        else if (!decimal.TryParse(valor.GetString(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _))
        {
            erros.Add($"{id}: valor não é um número com ponto decimal");
        }
        VerificarOrigem(id, p, normas, erros);
        if (Texto(p, "situacao") == "projecao" && Texto(p, "regra").Length == 0)
        {
            erros.Add($"{id}: projeção sem a regra de cálculo");
        }
    }

    private static void VerificarOrigem(string id, JsonElement e, HashSet<string> normas, List<string> erros)
    {
        if (!Situacoes.Contains(Texto(e, "situacao")))
        {
            erros.Add($"{id}: situação desconhecida");
        }
        var fontes = Lista(e, "fontes").Select(x => x.GetString() ?? "").ToList();
        if (fontes.Count == 0)
        {
            erros.Add($"{id}: sem fonte");
        }
        erros.AddRange(fontes.Where(x => !normas.Contains(x)).Select(x => $"{id}: fonte desconhecida, {x}"));
    }

    private static void VerificarServicos(JsonElement raiz, HashSet<string> normas, List<string> erros)
    {
        var vistos = new List<(string Id, AlcanceJson Alcance)>();
        foreach (var servico in Lista(raiz, "servicos"))
        {
            var id = Texto(servico, "id");
            void Exigir(bool certo, string problema)
            {
                if (!certo)
                {
                    erros.Add($"servico {id}: {problema}");
                }
            }
            Exigir(Texto(servico, "imposto") is "icms" or "nenhum", "imposto desconhecido");
            Exigir(Texto(servico, "entreEstados") is "" or "interestadual" or "aereo" or "origem", "alíquota entre estados desconhecida");
            Exigir(Texto(servico, "explicacao").Length > 0, "sem explicação");
            VerificarOrigem($"servico {id}", servico, normas, erros);

            var alcances = Lista(servico, "nbs").Select(a => new AlcanceJson(Texto(a, "codigo"), [.. Lista(a, "exceto").Select(x => x.GetString() ?? "")])).ToList();
            Exigir(alcances.Count > 0, "sem código");
            foreach (var alcance in alcances)
            {
                foreach (var codigo in alcance.Exceto!.Prepend(alcance.Codigo))
                {
                    Exigir(codigo.Length > 0 && codigo.All(char.IsAsciiDigit), $"código que não é só número, {codigo}");
                }
                var dono = vistos.Find(v => v.Alcance.Cobre(alcance.Codigo) || alcance.Cobre(v.Alcance.Codigo)).Id;
                Exigir(dono is null, $"{alcance.Codigo} já está em {dono}");
                vistos.Add((id, alcance));
            }
        }
    }

    private static void VerificarVigencias(List<JsonElement> parametros, List<string> erros)
    {
        var series = new Dictionary<string, List<(DateOnly De, DateOnly Ate)>>();
        foreach (var p in parametros)
        {
            var id = Texto(p, "id");
            if (!id.Contains('.') || !Dia(p, "de", out var de) || !Dia(p, "ate", out var ate) || ate < de)
            {
                erros.Add($"{id}: vigência inválida");
                continue;
            }
            var serie = TabelasEmbutidas.Serie(id);
            (series.TryGetValue(serie, out var lista) ? lista : series[serie] = []).Add((de, ate));
        }
        foreach (var (serie, vigencias) in series)
        {
            var ordenadas = vigencias.OrderBy(v => v.De).ToList();
            foreach (var (antes, depois) in ordenadas.Zip(ordenadas.Skip(1)))
            {
                if (depois.De <= antes.Ate)
                {
                    erros.Add($"{serie}: {depois.De:yyyy-MM-dd} está em dois valores");
                }
                else if (depois.De > antes.Ate.AddDays(1))
                {
                    erros.Add($"{serie}: falta valor de {antes.Ate.AddDays(1):yyyy-MM-dd} a {depois.De.AddDays(-1):yyyy-MM-dd}");
                }
            }
        }
    }

    private static void VerificarSimples(JsonElement raiz, List<string> erros)
    {
        foreach (var anexo in raiz.GetProperty("periodos").EnumerateArray().SelectMany(p => p.GetProperty("reparticao").EnumerateObject()))
        {
            var faixa = 0;
            foreach (var reparticao in anexo.Value.EnumerateArray())
            {
                faixa++;
                var soma = reparticao.EnumerateObject().Sum(t => TabelasEmbutidas.Numero(t.Value.GetString()!));
                if (soma != 100)
                {
                    erros.Add($"simples {anexo.Name} faixa {faixa}: soma {soma.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',')}");
                }
            }
        }
    }

    /// <summary>O manifesto fica ao lado da pasta. Sem ele, como nos testes, não há o que conferir.</summary>
    private static void VerificarManifesto(string pasta, List<string> erros)
    {
        var caminho = Path.Combine(pasta, "..", "manifesto.json");
        if (!File.Exists(caminho))
        {
            return;
        }
        using var manifesto = JsonDocument.Parse(File.ReadAllText(caminho));
        var esperados = manifesto.RootElement.GetProperty("sha256").EnumerateObject().ToDictionary(a => a.Name, a => a.Value.GetString());
        foreach (var arquivo in Directory.GetFiles(pasta, "*.json"))
        {
            var nome = Path.GetFileName(arquivo);
            if (!esperados.Remove(nome, out var esperado))
            {
                erros.Add($"{nome}: fora do manifesto");
            }
            else if (esperado != Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(arquivo))))
            {
                erros.Add($"{nome}: diferente do manifesto");
            }
        }
        erros.AddRange(esperados.Keys.Select(n => $"{n}: está no manifesto e não na pasta"));
    }

    private static IEnumerable<JsonElement> Lista(JsonElement e, string campo) =>
        e.TryGetProperty(campo, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : [];

    private static string Texto(JsonElement e, string campo) =>
        e.TryGetProperty(campo, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

    private static bool Dia(JsonElement e, string campo, out DateOnly dia) =>
        DateOnly.TryParseExact(Texto(e, campo), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dia);
}
