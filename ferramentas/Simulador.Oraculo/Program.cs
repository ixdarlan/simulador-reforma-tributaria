using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Simulador.Motor;
using Simulador.Parametros;

// Compara Seletivo, CBS e IBS com a calculadora oficial da Receita, que precisa estar no ar.
// Uso: oraculo [http://localhost:8080/api] [arquivo do relatório]
var servidor = args.ElementAtOrDefault(0) ?? "http://localhost:8080/api";
var relatorio = args.ElementAtOrDefault(1) ?? "artefatos/oraculo.md";
const int MinimoDeContas = 300;

var tabelas = TabelasEmbutidas.Carregar();
decimal[] valores = [1.00m, 25.00m, 1234.56m, 1_000_000.00m];
(string Id, string Data)[] periodos = [("2027-03", "2027-03-15"), ("2033", "2033-03-15")];
using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };

var iguais = 0;
var diferencas = new List<string>();
var fora = new SortedDictionary<string, string>(StringComparer.Ordinal);

foreach (var (id, data) in periodos)
{
    var periodo = tabelas.Periodos(Hipoteses.Marco).Single(p => p.Id == id);
    foreach (var classe in tabelas.Classificacoes.Where(c => c.TemConta).OrderBy(c => c.Codigo, StringComparer.Ordinal))
    {
        await Comparar(periodo, data, classe, ProdutosDe(classe.Codigo), null);
    }
    foreach (var (ncm, categoria) in new[] { ("22030000", "cerveja"), ("22021000", "refrigerante"), ("22042100", "vinho"), ("22084000", "cachaca"), ("24039100", "fumo") })
    {
        await Comparar(periodo, data, tabelas.Classificacao("000001"), [(ncm, null)], categoria);
    }
}

// Produtos na borda das listas com desconto: a oficial recusa os que ficaram de fora, e o programa precisa recusar os mesmos.
// Na carne de tilápia, o programa segue o texto da lei, e a base oficial tira o grupo inteiro: é o ponto A31.
var bordas = new List<string>();
foreach (var (classe, ncm, nome) in new[]
{
    ("200003", "02071411", "peito de frango"),
    ("200003", "02074300", "foie gras"),
    ("200003", "03021400", "salmão"),
    ("200003", "03045100", "carne de tilápia"),
    ("200014", "07108000", "hortaliça congelada"),
    ("200034", "03063100", "lagosta"),
    ("200034", "08140000", "casca de cítrico"),
    ("200004", "90213991", "prótese de membro"),
})
{
    var (_, recusa) = await Perguntar("2027-03-15", [new JsonObject
    {
        ["numero"] = 1,
        ["cst"] = classe[..3],
        ["cClassTrib"] = classe,
        ["ncm"] = ncm,
        ["quantidade"] = 1,
        ["unidade"] = "UN",
        ["baseCalculo"] = 100,
        ["aliquotasNominais"] = new JsonObject { ["cbs"] = 10.4m, ["ibsEstadual"] = 0.05m, ["ibsMunicipal"] = 0.05m },
    }]);
    var programa = tabelas.ClassificacoesDoProduto(ncm).Any(c => c.Codigo == classe);
    bordas.Add($"| {classe} | {ncm}, {nome} | {(programa ? "aceita" : "recusa")} | {(recusa is null ? "aceita" : "recusa: " + recusa)} |");
    if (programa != (recusa is null) && ncm != "03045100")
    {
        diferencas.Add($"| {classe} {ncm} | na lista | {programa} | {recusa is null} |");
    }
}

var texto = new StringBuilder($"# Comparação com a calculadora oficial\n\nContas iguais: **{iguais}**. Diferenças: **{diferencas.Count}**. Classificações que a oficial não aceitou neste formato: {fora.Count}.\n");
texto.Append("\n## Produtos na borda das listas\n\n| Classificação | Produto | Programa | Oficial |\n|---|---|---|---|\n").AppendJoin('\n', bordas).Append('\n');
if (diferencas.Count > 0)
{
    texto.Append("\n## Diferenças\n\n| Caso | Tributo | Programa | Oficial |\n|---|---|--:|--:|\n").AppendJoin('\n', diferencas).Append('\n');
}
if (fora.Count > 0)
{
    texto.Append("\n## Sem comparação\n\n").AppendJoin('\n', fora.Select(f => $"- `{f.Key}`: {f.Value}")).Append('\n');
}
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(relatorio))!);
File.WriteAllText(relatorio, texto.ToString());
Console.WriteLine(texto);
return diferencas.Count == 0 && iguais >= MinimoDeContas ? 0 : 1;

async Task Comparar(Periodo periodo, string data, Classificacao classe, IReadOnlyList<(string? Ncm, string? Nbs)> produtos, string? categoria)
{
    var hipoteses = new Hipoteses();
    var aliquotas = tabelas.Aliquotas(periodo, hipoteses);
    var seletivo = categoria is null ? null : tabelas.Seletivo(produtos[0].Ncm, categoria, periodo)!.Aliquota!;
    foreach (var produto in produtos)
    {
        var itens = new JsonArray();
        foreach (var valor in valores)
        {
            var item = new JsonObject
            {
                ["numero"] = itens.Count + 1,
                ["cst"] = classe.Codigo[..3],
                ["cClassTrib"] = classe.Codigo,
                ["quantidade"] = 1,
                ["unidade"] = "UN",
                ["aliquotasNominais"] = new JsonObject
                {
                    ["cbs"] = aliquotas.Cbs.Valor,
                    ["ibsEstadual"] = aliquotas.IbsEstado.Valor,
                    ["ibsMunicipal"] = aliquotas.IbsMunicipio.Valor,
                },
            };
            if (produto.Ncm is not null)
            {
                item["ncm"] = produto.Ncm;
            }
            if (produto.Nbs is not null)
            {
                item["nbs"] = produto.Nbs;
            }
            if (seletivo is null)
            {
                item["baseCalculo"] = valor;
            }
            else
            {
                item["impostoSeletivo"] = new JsonObject
                {
                    ["cst"] = "000",
                    ["cClassTrib"] = "000001",
                    ["baseCalculo"] = valor,
                    ["quantidade"] = 1,
                    ["unidade"] = "LT",
                    ["impostoInformado"] = Arredondamento.Dinheiro(valor * Arredondamento.Fracao(seletivo.Valor), MidpointRounding.ToEven),
                };
                item["aliquotasNominais"]!["impostoSeletivo"] = new JsonObject { ["adValorem"] = seletivo.Valor };
            }
            itens.Add(item);
        }
        var (objetos, recusa) = await Perguntar(data, itens);
        if (recusa is not null)
        {
            fora[classe.Codigo + (categoria is null ? "" : " " + categoria)] = recusa;
            continue;
        }
        for (var i = 0; i < valores.Length; i++)
        {
            var op = new Operacao
            {
                Tipo = produto.Nbs is null ? TipoOperacao.Mercadoria : TipoOperacao.Servico,
                Valor = valores[i],
                Vendedor = RegimeVendedor.LucroReal,
                Papel = seletivo is null ? PapelDoVendedor.Revende : PapelDoVendedor.Fabrica,
                Comprador = TipoComprador.ConsumidorFinal,
                Origem = "SP",
                Destino = "SP",
                Classificacao = classe.Codigo,
                Produto = produto.Ncm ?? produto.Nbs,
                CategoriaDoSeletivo = categoria,
                Hoje = new TributosDeHoje { Icms = 18, Iss = 5 },
            };
            var nossa = CalculoReforma.Calcular(valores[i], op, periodo, hipoteses, tabelas);
            var calculado = objetos[i]!["tribCalc"]!;
            var caso = $"{classe.Codigo} {categoria} {periodo.Id} {valores[i].ToString(CultureInfo.InvariantCulture)}".Replace("  ", " ");
            Conferir(caso, "CBS", nossa.Valor(Tributo.Cbs), Achar(calculado, "vCBS"));
            Conferir(caso, "IBS estado", nossa.Valor(Tributo.IbsEstado), Achar(calculado, "vIBSUF"));
            Conferir(caso, "IBS município", nossa.Valor(Tributo.IbsMunicipio), Achar(calculado, "vIBSMun"));
            if (seletivo is not null)
            {
                Conferir(caso, "Seletivo", nossa.Valor(Tributo.Seletivo), Achar(calculado, "vIS"));
            }
        }
        fora.Remove(classe.Codigo);
        return;
    }
}

// As contas de cada item ou, se a oficial não aceitar algum, o motivo.
async Task<(JsonArray Objetos, string? Recusa)> Perguntar(string data, JsonArray itens)
{
    var pedido = new JsonObject
    {
        ["id"] = "simulador",
        ["versao"] = "1.0.0",
        ["dhFatoGerador"] = data + "T10:00:00-03:00",
        ["municipio"] = 3550308,
        ["uf"] = "SP",
        ["itens"] = itens,
    };
    var resposta = await http.PostAsJsonAsync(servidor + "/calculadora/observabilidade/regime-geral", pedido);
    var corpo = await resposta.Content.ReadAsStringAsync();
    if (!resposta.IsSuccessStatusCode)
    {
        return ([], $"HTTP {(int)resposta.StatusCode}: {Curto(corpo)}");
    }
    var objetos = JsonNode.Parse(corpo)!["objetos"]!.AsArray();
    var recusado = objetos.FirstOrDefault(o => o!["erros"] is JsonArray { Count: > 0 });
    return (objetos, recusado is null ? null : Curto(recusado["erros"]![0]!["detail"]?.ToString() ?? recusado["erros"]!.ToJsonString()));
}

void Conferir(string caso, string tributo, decimal nossa, decimal? oficial)
{
    if (nossa == oficial)
    {
        iguais++;
    }
    else
    {
        diferencas.Add($"| {caso} | {tributo} | {nossa.ToString(CultureInfo.InvariantCulture)} | {oficial?.ToString(CultureInfo.InvariantCulture) ?? "não veio"} |");
    }
}

// A oficial confere se o produto cabe na classificação. Tenta um da lista dela e, depois, um genérico.
IReadOnlyList<(string? Ncm, string? Nbs)> ProdutosDe(string classe) =>
[
    .. tabelas.Ncm.Keys.Where(c => c.Length == 8 && tabelas.ClassificacoesDoProduto(c).Any(x => x.Codigo == classe)).Take(1).Select(c => ((string?)c, (string?)null)),
    .. tabelas.Nbs.Keys.Where(c => c.Length == 9 && tabelas.ClassificacoesDoProduto(c).Any(x => x.Codigo == classe)).Take(1).Select(c => ((string?)null, (string?)c)),
    ("84713012", null),
    (null, "109052100"),
];

static decimal? Achar(JsonNode no, string campo)
{
    if (no is JsonObject objeto)
    {
        if (objeto[campo] is JsonValue valor)
        {
            return decimal.Parse(valor.ToString(), CultureInfo.InvariantCulture);
        }
        return objeto.Select(p => p.Value is null ? null : Achar(p.Value, campo)).FirstOrDefault(v => v is not null);
    }
    return null;
}

static string Curto(string texto) => texto.ReplaceLineEndings(" ") is var t && t.Length > 200 ? t[..200] + "…" : t;
