using Simulador.Empresa;
using Simulador.Relatorio;

namespace Simulador.Testes;

/// <summary>A lista de produtos em arquivo: o que a pessoa trouxe e o que escolheu.</summary>
public class ArquivoDoCadastroTestes
{
    private static IReadOnlyList<ProdutoClassificado> Classificar(params (string Nome, string? Codigo)[] itens) =>
        ClassificacaoEmLote.Classificar(itens.Select(i => new ItemDoCadastro(i.Nome, i.Codigo)), Casos.Tabelas.Busca);

    private static string Escrever(IReadOnlyList<ProdutoClassificado> produtos) => ArquivoDoCadastro.Escrever(produtos, "2026-12-24");

    private static CadastroSalvo? Ler(string json) => ArquivoDoCadastro.Ler(json, Casos.Tabelas.Busca);

    [Fact]
    public void Ida_e_volta_com_5000_produtos_guarda_nome_codigo_e_escolha()
    {
        // Arrange: um quarto de cada tipo, e metade dos que pedem escolha já escolhida.
        var produtos = Classificar([.. Enumerable.Range(0, ArquivoDoCadastro.Maximo).Select(i => ($"Produto {i}", (i % 4) switch { 0 => "39241000", 1 => "96190000", 2 => "99999999", _ => null }))]).ToArray();
        for (var i = 1; i < produtos.Length; i += 8)
        {
            produtos[i] = produtos[i] with { Escolhido = produtos[i].Opcoes[1] };
        }

        // Act
        var lida = Ler(Escrever(produtos))!;

        // Assert
        Assert.Equal(0, lida.EscolhasPerdidas);
        Assert.Equal(produtos.Select(p => (p.Item, p.Situacao, p.Escolhido?.Classificacao.Codigo)), lida.Produtos.Select(p => (p.Item, p.Situacao, p.Escolhido?.Classificacao.Codigo)));
    }

    [Fact]
    public void Formula_escondida_por_tab_no_arquivo_nao_chega_ao_CSV()
    {
        // Arrange
        const string json = """{ "formato": 2, "tipo": "cadastro", "itens": [ { "nome": "\t=1+1", "codigo": "\t=2+2" }, { "nome": "\r\n@SOMA", "codigo": null } ] }""";

        // Act
        var produtos = Ler(json)!.Produtos;
        var csv = ClassificacaoEmLote.Csv(produtos, "24/12/2026");

        // Assert
        Assert.Equal([("=1+1", "=2+2"), ("@SOMA", null)], produtos.Select(p => (p.Item.Nome, (string?)p.Item.Codigo)));
        Assert.DoesNotContain('\t', csv);
        Assert.Contains("'=1+1", csv);
        Assert.Contains("'=2+2", csv);
        Assert.Contains("'@SOMA", csv);
    }

    [Fact]
    public void So_a_escolha_de_quem_tinha_mais_de_uma_opcao_vai_ao_arquivo()
    {
        // Arrange
        var produtos = Classificar(("Tigela", "39241000"), ("Pacote", "96190000"));

        // Act
        var json = Escrever(produtos);

        // Assert
        Assert.DoesNotContain("\"escolha\"", json);
        Assert.Contains("\"formato\": 2", json);
        Assert.Contains("\"tipo\": \"cadastro\"", json);
    }

    [Theory]
    [InlineData("96190000", SituacaoDoCadastro.PedeEscolha)]
    [InlineData("39241000", SituacaoDoCadastro.Pronto)]
    public void Escolha_que_saiu_das_tabelas_e_contada_sem_erro(string codigo, SituacaoDoCadastro situacao)
    {
        // Arrange
        var json = $$"""{ "formato": 2, "tipo": "cadastro", "itens": [ { "nome": "Pacote", "codigo": "{{codigo}}", "escolha": "999999/" } ] }""";

        // Act
        var lida = Ler(json)!;

        // Assert
        Assert.Equal((1, situacao), (lida.EscolhasPerdidas, lida.Produtos[0].Situacao));
    }

    [Theory]
    [InlineData("""{ "formato": 2, "tipo": "cadastro", "itens": [] }""")]
    [InlineData("""{ "formato": 2, "tipo": "cadastro" }""")]
    [InlineData("""{ "formato": 2, "tipo": "cadastro", "itens": [ null ] }""")]
    [InlineData("""{ "formato": 2, "tipo": "cadastro", "itens": [ { "codigo": "39241000" } ] }""")]
    [InlineData("""{ "formato": 2, "tipo": "empresa", "itens": [ { "nome": "A" } ] }""")]
    [InlineData("""{ "formato": 1, "tipo": "cadastro", "itens": [ { "nome": "A" } ] }""")]
    public void Lista_estragada_nao_abre_e_nao_pede_para_atualizar(string json)
    {
        // Act
        var lida = Ler(json);

        // Assert
        Assert.Null(lida);
        Assert.Equal(ArquivoDeCaso.NaoAbriu, ArquivoDeCaso.PorQueNao(json.Replace("\"empresa\"", "\"cadastro\"", StringComparison.Ordinal)));
    }

    [Fact]
    public void Lista_com_produtos_demais_nao_abre()
    {
        // Arrange
        var produtos = Classificar([.. Enumerable.Range(0, ArquivoDoCadastro.Maximo + 1).Select(i => ($"Produto {i}", (string?)null))]);

        // Act
        var lida = Ler(Escrever(produtos));

        // Assert
        Assert.Null(lida);
    }

    [Fact]
    public void Lista_de_versao_mais_nova_pede_para_atualizar()
    {
        // Act
        var motivo = ArquivoDeCaso.PorQueNao("""{ "formato": 3, "tipo": "cadastro", "itens": [] }""");

        // Assert
        Assert.Equal(ArquivoDeCaso.VersaoNova, motivo);
    }

    [Fact]
    public void Lista_nao_abre_como_venda_comparacao_ou_empresa_nem_o_contrario()
    {
        // Arrange
        var lista = Escrever(Classificar(("Tigela", "39241000")));
        var venda = ArquivoDeCaso.Escrever(new(Casos.Mercadoria(), new()));
        var empresa = ArquivoDaEmpresa.Escrever(new(Loja.Presumido, new()));

        // Act
        var comoOutra = (ArquivoDeCaso.Ler(lista, Casos.Tabelas), ArquivoDeCaso.LerComparacao(lista, Casos.Tabelas), ArquivoDaEmpresa.Ler(lista, Casos.Tabelas));

        // Assert
        Assert.Equal((null, null, null), comoOutra);
        Assert.Null(Ler(venda));
        Assert.Null(Ler(empresa));
    }
}
