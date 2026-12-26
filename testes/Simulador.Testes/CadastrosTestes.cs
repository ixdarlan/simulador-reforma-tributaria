using System.Diagnostics;
using Simulador.Empresa;

namespace Simulador.Testes;

public class CadastrosTestes
{
    private static IReadOnlyList<ProdutoClassificado> Classificar(params (string Nome, string? Codigo)[] itens) =>
        ClassificacaoEmLote.Classificar(itens.Select(i => new ItemDoCadastro(i.Nome, i.Codigo)), Casos.Tabelas.Busca);

    [Theory]
    [InlineData("39241000", "000001", "Regra geral")]
    [InlineData("34011190", "200035", "Redução de 60% da alíquota")]
    [InlineData("49019900", "410008", "Regra própria")]
    [InlineData("22030000", "000001", "Regra geral e Seletivo")]
    [InlineData("10063021", "200003", "Alíquota zero")]
    [InlineData("105011210", "000001", "Regra geral")]
    public void Codigo_com_uma_resposta_ja_vem_pronto(string codigo, string classificacao, string regra)
    {
        var p = Assert.Single(Classificar(("Produto", codigo)));
        Assert.Equal((SituacaoDoCadastro.Pronto, classificacao, regra), (p.Situacao, p.Escolhido!.Classificacao.Codigo, ClassificacaoEmLote.Regra(p.Escolhido)));
    }

    [Fact]
    public void Fralda_e_absorvente_tem_o_mesmo_codigo_e_o_programa_pergunta()
    {
        var p = Assert.Single(Classificar(("Pacote", "96190000")));
        Assert.Equal(SituacaoDoCadastro.PedeEscolha, p.Situacao);
        Assert.Equal([("Fralda", "200035"), ("Absorvente higiênico", "200013")], p.Opcoes.Select(o => (o.Nome, o.Classificacao.Codigo)));
        Assert.Contains("200038", ClassificacaoEmLote.ConformeOUso(Classificar(("Arroz", "10063021"))[0], Casos.Tabelas.Busca));
        Assert.Empty(ClassificacaoEmLote.ConformeOUso(p, Casos.Tabelas.Busca));
    }

    [Fact]
    public void O_resumo_conta_cada_situacao()
    {
        Assert.Equal("5 produtos: 2 prontos, 1 pede escolha, 1 sem NCM, 1 com NCM que não existe.", ClassificacaoEmLote.Resumo(
            Classificar(("Tigela", "39241000"), ("Sabonete", "34011190"), ("Pacote", "96190000"), ("Caixa", null), ("Erro", "99999999"))));
        Assert.Equal("2 produtos: todos com a regra geral.", ClassificacaoEmLote.Resumo(Classificar(("Tigela", "39241000"), ("Prato", "39241000"))));
        // Cerveja paga a regra geral e mais o Seletivo.
        Assert.Equal("1 produto: 1 pronto.", ClassificacaoEmLote.Resumo(Classificar(("Cerveja", "22030000"))));
    }

    [Theory]
    [InlineData("Produto\tNCM\nTigela\t3924.10.00\nCarne\t2012020\nCaixa\t\nErro\t1234")]
    [InlineData("Tigela\t3924.10.00\r\nCarne\t2012020\r\nCaixa\t\r\nErro\t1234")]
    [InlineData("Código;Descrição;NCM;Preço\n1;Tigela;39241000;10,00\n2;Carne;2012020;5\n3;Caixa;;5\n4;Erro;1234;5")]
    public void Cadastro_colado_so_precisa_do_nome_e_do_codigo(string texto) =>
        Assert.Equal([new("Tigela", "39241000"), new("Carne", "02012020"), new("Caixa", null), new("Erro", "1234")], Colagem.LerCadastro(texto));

    [Fact]
    public void Lista_so_de_codigos_ou_vazia()
    {
        Assert.Equal([new("", "39241000"), new("", "34011190")], Colagem.LerCadastro("39241000\n34011190"));
        Assert.Empty(Colagem.LerCadastro(" \n"));
        Assert.Empty(Colagem.LerCadastro("Produto\tNCM"));
        Assert.Equal("Sabonete em barra", Classificar(("", "34011190"))[0].Nome);
    }

    [Fact]
    public void O_CSV_diz_a_regra_a_lei_e_a_data()
    {
        var csv = ClassificacaoEmLote.Csv(Classificar(("Sabonete; \"em barra\"", "34011190"), ("=SOMA(A1)", "96190000")), "26/12/2026").Split("\r\n");
        Assert.StartsWith("\"Sabonete; \"\"em barra\"\"\";3401.11.90;200035;60;60;não;", csv[1]);
        Assert.EndsWith(";Pronto;26/12/2026", csv[1]);
        Assert.Equal("'=SOMA(A1);9619.00.00;;;;;;Escolha qual é;26/12/2026", csv[2]);
        Assert.Equal(ClassificacaoEmLote.Aviso, csv[3]);
    }

    /// <summary>O Excel executa o que começa com estes sinais.</summary>
    [Theory]
    [InlineData("=1+1")]
    [InlineData("+1+1")]
    [InlineData("-1+1")]
    [InlineData("@SOMA(A1)")]
    public void Nome_que_o_Excel_leria_como_formula_vai_como_texto(string nome) =>
        Assert.StartsWith($"'{nome};", ClassificacaoEmLote.Csv(Classificar((nome, "34011190")), "26/12/2026").Split("\r\n")[1]);

    [Fact]
    public void Cinco_mil_produtos_em_menos_de_cinco_segundos()
    {
        var codigos = Casos.Tabelas.Ncm.Keys.Where(c => c.Length == 8).Take(5_000).ToArray();
        Assert.Equal(5_000, codigos.Length);
        Casos.Tabelas.Busca.Preparar();
        var relogio = Stopwatch.StartNew();
        var lidos = Classificar([.. codigos.Select(c => ("Item", (string?)c))]);
        Assert.InRange(relogio.Elapsed.TotalSeconds, 0, 5);
        Assert.DoesNotContain(lidos, p => p.Situacao == SituacaoDoCadastro.CodigoNaoExiste);
    }
}
