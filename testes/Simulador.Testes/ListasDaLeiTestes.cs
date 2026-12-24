using System.Text.Json;
using Simulador.Parametros;

namespace Simulador.Testes;

/// <summary>As listas de produtos com desconto, e o que a lei tira de cada uma.</summary>
public class ListasDaLeiTestes
{
    private static readonly JsonSerializerOptions Leitura = new(JsonSerializerDefaults.Web);
    private static readonly BuscaDeProdutos Busca = new(Casos.Tabelas);

    private sealed record Lei(List<Anexo> Anexos, Dictionary<string, string> Diferencas);

    private sealed record Anexo(string Nome, string Classe, List<Grupo> Grupos);

    private sealed record Grupo(List<string> Inclui, List<string>? Exceto, List<string>? ForaDe);

    private static List<string> Tributacoes(string codigo) => [.. Busca.Tributacoes(codigo).Select(c => c.Codigo)];

    [Theory]
    [InlineData("03021400", "000001")] // salmão
    [InlineData("03047100", "000001")] // filé de bacalhau
    [InlineData("03048700", "000001")] // filé de atum
    [InlineData("02074300", "000001")] // foie gras
    [InlineData("03063100", "000001")] // lagosta
    [InlineData("08140000", "000001")] // casca de cítrico
    [InlineData("03048990", "200003")] // outro filé de peixe
    [InlineData("03045100", "200003")] // tilápia
    [InlineData("02071411", "200003")] // peito de frango
    public void Excecao_da_lei_vale(string ncm, string primeiraOpcao) => Assert.Equal(primeiraOpcao, Tributacoes(ncm)[0]);

    [Fact]
    public void Tomate_nao_oferece_60()
    {
        Assert.Equal("200014", Tributacoes("07020000")[0]);
        Assert.DoesNotContain("200034", Tributacoes("07020000"));
    }

    [Theory]
    [InlineData("90213991")]
    [InlineData("90213999")]
    public void Protese_de_membro_fica_de_fora(string ncm) => Assert.DoesNotContain("200004", Tributacoes(ncm));

    [Fact]
    public void Cada_classe_cita_o_codigo_uma_vez()
    {
        using var arquivo = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repositorio.Raiz, "dados", "parametros", "classificacao.json")));
        var repetidos =
            from classe in arquivo.RootElement.GetProperty("classificacoes").EnumerateArray()
            from tipo in new[] { "ncm", "nbs" }
            from codigo in classe.GetProperty(tipo).EnumerateArray().Select(a => a.GetProperty("codigo").GetString()).GroupBy(c => c)
            where codigo.Count() > 1
            select $"{classe.GetProperty("codigo").GetString()}: {codigo.Key}";
        Assert.Empty(repetidos);
    }

    /// <summary>Produto por produto. O que sobra está no arquivo, com o motivo.</summary>
    [Fact]
    public void Anexos_da_lei_batem_com_a_tabela()
    {
        var lei = JsonSerializer.Deserialize<Lei>(File.ReadAllText(Path.Combine(Repositorio.Raiz, "testes", "Simulador.Testes", "anexos-lc214.json")), Leitura)!;
        bool Cita(List<string>? codigos, string ncm) => codigos?.Any(c => ncm.StartsWith(c, StringComparison.Ordinal)) == true;
        bool Inclui(Anexo anexo, string ncm) => anexo.Grupos.Any(g =>
            Cita(g.Inclui, ncm) && !Cita(g.Exceto, ncm) && g.ForaDe?.Any(outro => Inclui(lei.Anexos.Single(a => a.Nome == outro), ncm)) != true);

        var diferencas =
            from ncm in Casos.Tabelas.Ncm.Keys
            where ncm.Length == 8
            let classes = Casos.Tabelas.ClassificacoesDoProduto(ncm)
            from anexo in lei.Anexos
            where Inclui(anexo, ncm) != classes.Any(c => c.Codigo == anexo.Classe)
            select ncm;
        Assert.Equal(lei.Diferencas.Keys.Order(), diferencas.Order());
    }
}
