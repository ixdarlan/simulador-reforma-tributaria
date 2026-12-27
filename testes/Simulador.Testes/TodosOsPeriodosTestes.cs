using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Testes;

/// <summary>A transição inteira da empresa, na tela e no arquivo.</summary>
public class TodosOsPeriodosTestes
{
    private static readonly Hipoteses H = new();

    private static ContasDaEmpresa Contas(DadosDaEmpresa e) => new(e, H, Casos.Tabelas);

    [Fact]
    public void A_tabela_tem_hoje_e_cada_periodo_com_os_numeros_da_visao_geral()
    {
        // Arrange
        var c = Contas(Loja.Presumido);

        // Act
        var p = PaginasDaEmpresa.Transicao(c, "2027-03");

        // Assert
        Assert.Equal(1 + c.Resultado.Periodos.Count, p.Tabela.Colunas.Count);
        var marco = 1 + c.Resultado.Periodos.ToList().FindIndex(m => m.Periodo == "2027-03");
        var visao = PaginasDaEmpresa.VisaoGeral(c, "2027-03").Tabela.Linhas.Single(l => l.Titulo == "Vendas");
        Assert.Equal(visao.Celulas[1].Texto, p.Tabela.Linhas.Single(l => l.Titulo == "Vendas").Celulas[marco].Texto);
        Assert.False(PaginasDaEmpresa.Parcial(c));
        Assert.StartsWith("De hoje a 2033", p.Resposta);
    }

    [Theory]
    [InlineData("2026", "Em 2026: ")]
    [InlineData("2027-03", "Em março de 2027: ")]
    public void A_frase_do_preco_diz_de_que_periodo_fala(string periodo, string comeco) =>
        Assert.StartsWith(comeco, PaginasDaEmpresa.Transicao(Contas(Loja.Presumido), periodo).Complemento);

    [Fact]
    public void O_arquivo_leva_a_empresa_as_premissas_e_uma_coluna_por_periodo()
    {
        // Arrange
        var c = Contas(Loja.Presumido with { Nome = "=Loja; \"nova\"" });

        // Act
        var linhas = PaginasDaEmpresa.TransicaoEmCsv(c, "2.7.0", "26/12/2026").Split("\r\n");

        // Assert
        Assert.Equal("Todos os períodos", linhas[0]);
        Assert.Equal("empresa;\"'=Loja; \"\"nova\"\"\"", linhas[1]);
        Assert.Contains("tabelas de;26/12/2026", linhas);
        Assert.Contains("Premissas", linhas);
        var cabecalho = linhas.Single(l => l.StartsWith("R$ por mês;Hoje;", StringComparison.Ordinal));
        Assert.Equal(2 + c.Resultado.Periodos.Count, cabecalho.Split(';').Length);
        var vendas = linhas.Single(l => l.StartsWith("Vendas;", StringComparison.Ordinal));
        Assert.StartsWith("Vendas;100000,00;", vendas);
        Assert.DoesNotContain("Fora da conta;área;R$ por mês;motivo", linhas);
        Assert.Contains(PaginasDaEmpresa.Estimativa, linhas);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void No_Simples_o_arquivo_diz_que_o_preco_de_compra_e_o_de_hoje(bool porFora)
    {
        // Arrange: o repasse de 100% fica guardado no arquivo da empresa, mas não entra na conta.
        var c = Contas(Loja.NoSimples with { PorForaDoDas = porFora });

        // Act
        var csv = PaginasDaEmpresa.TransicaoEmCsv(c, "2.7.0", "26/12/2026");

        // Assert
        Assert.Contains("\r\nA conta mantém o preço de compra de hoje.\r\n", csv);
        Assert.DoesNotContain("chega ao preço de compra", csv);
    }

    [Fact]
    public void Nome_com_tab_antes_do_sinal_nao_vira_formula_no_arquivo()
    {
        // Arrange
        var semConta = Loja.Venda(1_000, "avulso") with { Nome = "\t=1+1", Operacao = Casos.Mercadoria() with { Valor = 1_000, Classificacao = "410008", Produto = "49019900" } };
        var c = Contas(Loja.Presumido with { Nome = "\t=1+1", Grupos = [.. Loja.Presumido.Grupos, semConta] });

        // Act
        var csv = PaginasDaEmpresa.TransicaoEmCsv(c, "2.7.0", "26/12/2026");

        // Assert
        Assert.DoesNotContain('\t', csv);
        Assert.Contains("\r\nempresa;'=1+1\r\n", csv);
        Assert.Contains("\r\n'=1+1;vendas;1000,00;", csv);
    }

    [Fact]
    public void Com_item_fora_o_titulo_diz_parcial_e_o_arquivo_diz_qual_e_por_que()
    {
        // Arrange
        var semConta = Loja.Venda(1_000, "avulso") with { Nome = "Item sem conta", Operacao = Casos.Mercadoria() with { Valor = 1_000, Classificacao = "410008", Produto = "49019900" } };
        var c = Contas(Loja.Presumido with { Grupos = [.. Loja.Presumido.Grupos, semConta] });
        Assert.Single(c.Resultado.ForaDaConta);

        // Act
        var csv = PaginasDaEmpresa.TransicaoEmCsv(c, "2.7.0", "26/12/2026");

        // Assert
        Assert.StartsWith("Todos os períodos (parcial)\r\n", csv);
        Assert.Contains("\r\nFora da conta;área;R$ por mês;motivo\r\nItem sem conta;vendas;1000,00;", csv);
        Assert.StartsWith("Parcial: em ", PaginasDaEmpresa.VisaoGeral(c, "2027-03").Resposta);
        Assert.StartsWith("Parcial: de hoje a ", PaginasDaEmpresa.Transicao(c, "2027-03").Resposta);
    }
}
