using System.Text.Json;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Testes;

/// <summary>As listas de produtos com desconto, e o que a lei tira de cada uma.</summary>
public class ListasDaLeiTestes
{
    private static readonly JsonSerializerOptions Leitura = new(JsonSerializerDefaults.Web);
    private static readonly BuscaDeProdutos Busca = Casos.Tabelas.Busca;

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

    /// <summary>A lei tira da cesta só alguns filés do 0304. A base oficial tira grupos inteiros.</summary>
    [Fact]
    public void Files_em_que_a_lei_e_a_base_oficial_nao_batem()
    {
        var emDuvida = Casos.Tabelas.Ncm.Keys.Where(c => c.Length == 8 && Casos.Tabelas.DuvidaDoProduto(c) is not null).ToList();
        Assert.Equal(43, emDuvida.Count);
        Assert.All(emDuvida, c => Assert.Equal((new DuvidaDoProduto("200003", "A31"), "200003"), (Casos.Tabelas.DuvidaDoProduto(c), Tributacoes(c)[0])));
        Assert.Null(Casos.Tabelas.DuvidaDoProduto("03043100")); // filé de tilápia fresco: as duas dão zero
        Assert.Null(Casos.Tabelas.DuvidaDoProduto("03044100")); // filé de salmão: nenhuma dá
        Assert.Null(Casos.Tabelas.DuvidaDoProduto(null));
    }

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

    [Theory]
    [InlineData("49019900")] // livro
    [InlineData("49021000")] // jornal
    [InlineData("49030000")] // livro infantil
    public void Livro_jornal_e_revista_sao_imunes(string ncm)
    {
        var regra = Busca.Tributacoes(ncm)[0];
        Assert.Equal(("410008", false), (regra.Codigo, regra.TemConta));
        Assert.StartsWith("Livro, jornal e revista são imunes", regra.MotivoSemConta);
    }

    [Theory]
    [InlineData("110021000")] // casa
    [InlineData("110022000")] // loja
    [InlineData("110011210")] // passagem de cabos, postes e dutos
    public void Aluguel_de_imovel_tem_reducao_de_70(string nbs) => Assert.Equal("200027", Tributacoes(nbs)[0]);

    [Theory]
    [InlineData("101011100")] // casa
    [InlineData("101021100")] // estrada
    [InlineData("101061100")] // instalação elétrica
    [InlineData("110011100")] // administração de imóvel
    [InlineData("110012100")] // corretagem
    [InlineData("110015000")] // condomínio
    public void Obra_corretagem_e_administracao_de_imovel_tem_reducao_de_50(string nbs) => Assert.Equal("200046", Tributacoes(nbs)[0]);

    /// <summary>O código não diz quem vende nem de onde o avião sai. A pessoa escolhe.</summary>
    [Theory]
    [InlineData("104021110", "200049", "000001")] // ônibus entre cidades
    [InlineData("104022110", "200049", "000001")] // barco
    [InlineData("104023100", "200050", "000001")] // avião
    [InlineData("105031000", "200050", "000001")] // carga aérea
    [InlineData("11002", "200048", "200027")] // aluguel residencial de até 90 dias
    public void Regra_que_depende_do_caso_fica_como_opcao(string nbs, string opcao, string primeira)
    {
        Assert.Equal(primeira, Tributacoes(nbs)[0]);
        Assert.Contains(opcao, Tributacoes(nbs));
    }

    [Fact]
    public void Absorvente_e_fralda_tem_o_mesmo_codigo()
    {
        Assert.Equal(["200035", "200013"], Busca.Buscar("9619.00.00").Select(p => p.Classificacao.Codigo));
        Assert.Equal(("Absorvente higiênico", "200013"), Busca.Buscar("absorvente") is [var a, ..] ? (a.Nome, a.Classificacao.Codigo) : default);
        Assert.Equal("200035", Busca.Buscar("fralda")[0].Classificacao.Codigo);
    }

    [Fact]
    public void Absorvente_salvo_abre_como_absorvente()
    {
        var op = Casos.Mercadoria() with { Valor = 100, Produto = "96190000", Classificacao = "200013" };
        Assert.Equal("Absorvente higiênico", Busca.PorCodigo(op.Produto, null, op.Classificacao)!.Nome);
        Assert.Equal("200035", Busca.PorCodigo(op.Produto, null, "200035")!.Classificacao.Codigo);

        var periodos = Comparador.Comparar(op, new(), Casos.Tabelas).Periodos;
        Assert.Equal((90.76m, 74.42m), (periodos.Single(p => p.Periodo == "2027-03").PrecoFinal, periodos[^1].PrecoFinal));
    }

    /// <summary>A lei só dá o desconto a uma parte do que cabe no código: vale a regra do resto, e a parte aparece com o nome dela.</summary>
    [Theory]
    [InlineData("19059090", "000001", "Pão francês", "200003")]
    [InlineData("19012010", "000001", "Massa ou pré-mistura para pão francês", "200003")]
    [InlineData("19012090", "000001", "Massa ou pré-mistura para pão francês", "200003")]
    [InlineData("19019090", "000001", "Farinha com baixo teor de proteína", "200003")]
    [InlineData("21069090", "000001", "Fórmula infantil ou dietoterápica", "200003")]
    [InlineData("11029000", "200034", "Farinha de aveia", "200003")]
    [InlineData("11041900", "200034", "Milho esmagado ou em flocos", "200003")]
    [InlineData("02109990", "000001", "Carne de cabra salgada, seca ou defumada", "200003")]
    [InlineData("25010090", "000001", "Sal para consumo humano", "200003")]
    [InlineData("15153000", "000001", "Para consumo como alimento: óleo de rícino (mamona) e respectivas frações", "200034")]
    [InlineData("22029900", "000001", "Bebida láctea", "200034")]
    [InlineData("38089419", "000001", "Água sanitária", "200035")]
    [InlineData("08021200", "000001", "Se for fruta regional: amêndoas: sem casca", "200034")]
    [InlineData("20021000", "000001", "Sem sal nem outro ingrediente: tomates inteiros ou em pedaços", "200034")]
    [InlineData("20041000", "000001", "Sem sal nem outro ingrediente: batata pré-frita congelada", "200034")]
    [InlineData("20057000", "000001", "Sem sal nem outro ingrediente: azeitonas", "200034")]
    [InlineData("20081100", "000001", "Sem sal nem outro ingrediente: amendoins", "200034")]
    [InlineData("20088000", "000001", "Em polpa, sem açúcar nem conservante: morangos", "200034")]
    [InlineData("20095000", "000001", "Sem açúcar nem conservante: suco (sumo) de tomate", "200034")]
    public void Desconto_de_parte_do_codigo_tem_nome_proprio(string ncm, string resto, string nome, string classe)
    {
        Assert.Equal(resto, Tributacoes(ncm)[0]);
        Assert.Contains(classe, Tributacoes(ncm));
        var achados = Busca.Buscar(ncm);
        Assert.Equal([resto, classe], achados.Select(p => p.Classificacao.Codigo));
        Assert.NotEqual(nome, achados[0].Nome);
        Assert.Equal(nome, achados[1].Nome);
        Assert.Equal(nome, Busca.PorCodigo(ncm, null, classe)!.Nome);
        Assert.Equal(achados[0].Nome, Busca.PorCodigo(ncm, null, resto)!.Nome);
    }

    [Theory]
    [InlineData("20082010")] // abacaxi em calda
    [InlineData("20087010")] // pêssego em calda
    public void Fruta_em_calda_nao_tem_desconto(string ncm) => Assert.DoesNotContain("200034", Tributacoes(ncm));

    /// <summary>O que o programa muda na base oficial precisa dizer por quê.</summary>
    [Fact]
    public void Toda_correcao_diz_o_motivo()
    {
        using var arquivo = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repositorio.Raiz, "ferramentas", "Simulador.Importador", "Correcoes.json")));
        foreach (var bloco in new[] { "creditos", "excecoes", "produtos", "partes" })
        {
            Assert.All(arquivo.RootElement.GetProperty(bloco).EnumerateArray(), c => Assert.Contains("LC 214/2025", c.GetProperty("motivo").GetString()));
        }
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
