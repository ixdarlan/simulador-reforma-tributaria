using Simulador.Empresa;
using Simulador.Empresa.Planilha;
using Simulador.Relatorio;

namespace Simulador.Testes;

public class ColagemTestes
{
    private static readonly LinhaColada Potes = new("Potes", "39241000", 18_000m, 18m);

    [Theory]
    [InlineData("Produto\tNCM\tValor\tICMS\nPotes\t39241000\t18.000,00\t18%")]
    [InlineData("Valor da venda;Código;Alíquota;Descrição\r\nR$ 18.000,00;3924.10.00;18;Potes\r\n")]
    [InlineData("Potes\t3924.10.00\t18.000,00\t18%")]
    [InlineData("18%;18000;Potes;39241000")]
    [InlineData("\n\nR$\u00a018.000,00\t18,00%\t39241000\tPotes\n\n")]
    public void Le_em_qualquer_ordem(string texto)
    {
        var (linhas, problemas) = Colagem.Ler(texto);
        Assert.Equal(Potes, Assert.Single(linhas));
        Assert.Empty(problemas);
    }

    [Fact]
    public void Linha_vazia_no_meio_nao_atrapalha()
    {
        var (linhas, problemas) = Colagem.Ler("Potes\t18000\n\n\t\nCopos\t10500,5");
        Assert.Equal([new("Potes", null, 18_000m, null), new("Copos", null, 10_500.50m, null)], linhas);
        Assert.Equal([Colagem.SemColunaDeCodigo], problemas);
    }

    [Fact]
    public void Devolve_o_zero_que_o_Excel_apagou_e_conta()
    {
        var (linhas, problemas) = Colagem.Ler("Produto\tNCM\tValor\nCenoura\t7129090\t500");
        Assert.Equal("07129090", Assert.Single(linhas).Codigo);
        Assert.Equal("Linha 2: li o código 7129090 como 07129090. O Excel apaga o zero da frente.", Assert.Single(problemas));
    }

    [Fact]
    public void Um_numero_sozinho_de_sete_casas_e_o_valor() =>
        Assert.Equal([new("Vendas", null, 1_250_000m, null)], Colagem.Ler("Vendas\t1250000").Linhas);

    [Fact]
    public void O_que_nao_da_para_ler_fica_de_fora_com_o_numero_da_linha()
    {
        var (linhas, problemas) = Colagem.Ler("Nome;Valor;NCM;ICMS\nA;10;;\nB;mil;;\nC;;;\nD;-5;;\nE;7;123;99\nTotal;17;;\nF;0;;");
        Assert.Equal(["A", "E"], linhas.Select(l => l.Nome));
        Assert.Equal((null, null), (linhas[1].Codigo, linhas[1].Aliquota));
        Assert.Equal(
        [
            "R$ 5,00 em linhas negativas, como devolução ou desconto, não foram descontados.",
            "A linha 7 é um total, e ficou de fora.",
            "Linha 2: sem código: entra com a tributação integral.",
            "Linha 3: não entendi o valor \"mil\".",
            "Linha 4: está sem valor.",
            "Linha 5: o valor é negativo, e o programa não desconta.",
            "Linha 6: não usei a alíquota \"99\".",
            "Linha 6: não entendi o código \"123\". O NCM tem 8 números, e a NBS, 9.",
            "Linha 8: o valor precisa ser maior que zero.",
        ], problemas);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \n\t\n")]
    public void Nada_colado_nada_lido(string texto)
    {
        var (linhas, problemas) = Colagem.Ler(texto);
        Assert.Empty(linhas);
        Assert.Empty(problemas);
    }

    [Theory]
    [InlineData("Potes\nCopos")]
    [InlineData("Produto\tNCM\nPotes\t39241000")]
    public void Sem_coluna_de_valor_explica(string texto)
    {
        var (linhas, problemas) = Colagem.Ler(texto);
        Assert.Empty(linhas);
        Assert.StartsWith("Não achei a coluna do valor.", Assert.Single(problemas), StringComparison.Ordinal);
    }

    private static string Em(OndeColar onde, string texto)
    {
        var (linhas, avisos) = Colagem.Ler(texto.Replace(" | ", "\t", StringComparison.Ordinal), onde);
        return string.Join('\n', linhas.Select(l => $"{l.Nome};{l.Codigo};{FormatoBr.Numero(l.Valor)};{(l.Aliquota is { } a ? FormatoBr.Aliquota(a) : "")}").Concat(avisos));
    }

    /// <summary>Planilhas como os sistemas de loja exportam: cada uma já entrou errada, sem aviso.</summary>
    [Theory]
    [InlineData("Código | Descrição | NCM | Valor\n101 | Arroz | 1006.30.21 | 1.000,00", "Arroz;10063021;1.000,00;")]
    [InlineData("Código | Descrição | NCM | Valor\n10010001 | Arroz | 1006.30.21 | 1.000,00", "Arroz;10063021;1.000,00;")]
    [InlineData("Produto | Descrição | NCM | Valor\nA-1 | Arroz | 1006.30.21 | 1.000,00", "Arroz;10063021;1.000,00;")]
    [InlineData("Item | Produto | NCM | Valor\n1 | Arroz | 1006.30.21 | 1.000,00", "Arroz;10063021;1.000,00;")]
    [InlineData("Produto | NCM | Qtd | Valor unitário | Valor total\nArroz | 1006.30.21 | 100 | 5,00 | 500,00", "Arroz;10063021;500,00;")]
    [InlineData("Produto | NCM | Preço\nArroz | 1006.30.21 | 500,00", "Arroz;10063021;500,00;")]
    [InlineData("Produto | Compra em | Custo\nArroz | 01/02/2026 | 500,00", "Arroz;;500,00;" + "\n" + Colagem.SemColunaDeCodigo)]
    [InlineData("Produto | Valor do ICMS | Valor\nArroz | 70,00 | 1.000,00", "Arroz;;1.000,00;" + "\n" + Colagem.SemColunaDeCodigo)]
    [InlineData("Produto | Vlr. Total\nArroz | 100,00", "Arroz;;100,00;" + "\n" + Colagem.SemColunaDeCodigo)]
    [InlineData("Produto | Venda (un) | Venda (R$)\nArroz | 10 | 100,00", "Arroz;;100,00;" + "\n" + Colagem.SemColunaDeCodigo)]
    [InlineData("Produto | % do total | Faturamento\nArroz | 60% | 100,00", "Arroz;;100,00;" + "\n" + Colagem.SemColunaDeCodigo)]
    [InlineData("Produto | Código de barras | NCM | Valor\nArroz | 7891234567895 | 1006.30.21 | 100,00", "Arroz;10063021;100,00;")]
    [InlineData("Produto | CST | NCM | Valor | ICMS\nArroz | 000 | 1006.30.21 | 100,00 | 18", "Arroz;10063021;100,00;18,00")]
    [InlineData("Relatório de vendas |  | \nLoja Centro\nProduto | NCM | Valor\nArroz | 1006.30.21 | 100,00", "Arroz;10063021;100,00;")]
    [InlineData("Produto | Valor\n\"Arroz\nbranco\" | 100,00\nPanela | 50,00", "Arroz branco;;100,00;\nPanela;;50,00;" + "\n" + Colagem.SemColunaDeCodigo)]
    [InlineData("Produto | Valor\nTV 32\" | 100,00\n\"Kit \"\"A\"\"\" | 5,00", "TV 32\";;100,00;\nKit \"A\";;5,00;" + "\n" + Colagem.SemColunaDeCodigo)]
    [InlineData("Produto,NCM,Valor\nArroz,1006.30.21,1000.00", "Arroz;10063021;1.000,00;")]
    [InlineData("Produto | NCM | Valor\nArroz | 10063021.0 | 10,00", "Arroz;10063021;10,00;")]
    public void Planilhas_de_loja(string texto, string esperado) => Assert.Equal(esperado, Em(OndeColar.Vendas, texto));

    [Theory]
    [InlineData("Produto | Valor | Alíquota\nArroz | 100,00 | 0,18\nPão | 50,00 | 0", "Arroz;;100,00;18,00\nPão;;50,00;0,00\nLi as alíquotas como fração: 0,18 é 18%.\n" + Colagem.SemColunaDeCodigo + "\nLinha 3: alíquota zero. Se for substituição tributária, o programa não calcula.")]
    [InlineData("Produto | Valor\nArroz | 100,00\nPanela | 200,00\nSubtotal | 300,00\nTotal: | 300,00\nTotal do mês | 300,00", "Arroz;;100,00;\nPanela;;200,00;\nAs linhas 4, 5 e 6 são totais, e ficaram de fora." + "\n" + Colagem.SemColunaDeCodigo)]
    [InlineData("Código | Produto | Valor\n1006.30.21 | Arroz | 100,00\nTotal |  | 100,00", "Arroz;10063021;100,00;\nA linha 3 é um total, e ficou de fora.")]
    [InlineData("Produto | Valor\nArroz | 100,00\nPanela | 200,00\n | 300,00", "Arroz;;100,00;\nPanela;;200,00;\nA linha 4 é um total, e ficou de fora." + "\n" + Colagem.SemColunaDeCodigo)]
    [InlineData("Produto | Valor\nTotal Flex óleo | 100,00\nSomas de madeira | 20,00", "Total Flex óleo;;100,00;\nSomas de madeira;;20,00;" + "\n" + Colagem.SemColunaDeCodigo)]
    [InlineData("Produto | Valor\nTotal Flex do mês | 100,00\nTotal do mês | 100,00", "Total Flex do mês;;100,00;\nA linha 3 é um total, e ficou de fora." + "\n" + Colagem.SemColunaDeCodigo)]
    [InlineData("Código | Descrição | Valor\n101 | Arroz | 100,00", "Arroz;;100,00;\nNão usei a coluna \"Código\": não parece NCM nem NBS." + "\n" + Colagem.SemColunaDeCodigo)]
    [InlineData("Produto | Qtd | Valor unitário\nArroz | 100 | 5,00", "\"Valor unitário\" parece o valor de uma unidade. Copie também a coluna do valor total.")]
    [InlineData("Produto | Qtd | Preço\nArroz | 100 | 5,00", "\"Preço\" parece o valor de uma unidade. Copie também a coluna do valor total.")]
    [InlineData("Produto | Qtd | Valor\nArroz | 100 | 500,00", "Arroz;;500,00;\nUsei \"Valor\" como o total da linha, e não o de uma unidade." + "\n" + Colagem.SemColunaDeCodigo)]
    [InlineData("Produto | Custo | Venda\nArroz | 70,00 | 100,00", "Arroz;;70,00;\nHá \"Custo\" e \"Venda\". Usei \"Custo\"." + "\n" + Colagem.SemColunaDeCodigo)]
    [InlineData("Arroz | 12 | 1.000,00\nPanela | 30 | 900,00", "Há mais de uma coluna de números, e não sei qual é o valor. Copie também a linha dos títulos.")]
    public void O_que_foi_escolhido_ou_ficou_de_fora_e_dito(string texto, string esperado) => Assert.Equal(esperado, Em(OndeColar.Vendas, texto));

    /// <summary>ICMS zero não quer dizer que a compra não teve PIS e Cofins.</summary>
    [Theory]
    [InlineData("Item | Custo | ICMS\nArroz | 100,00 | 0", "Arroz;;100,00;")]
    [InlineData("Item | Custo | ICMS | PIS/Cofins\nArroz | 100,00 | 18 | 0", "Arroz;;100,00;0,00")]
    [InlineData("Item | Custo | Alíquota\nArroz | 100,00 | 0\nPanela | 10,00 | 9,25", "Arroz;;100,00;0,00\nPanela;;10,00;9,25")]
    [InlineData("Item | Custo | Alíquota\nArroz | 100,00 | 0\nPanela | 10,00 | 18", "Arroz;;100,00;\nPanela;;10,00;\nNão usei a coluna \"Alíquota\": no estoque, ela precisa ser a de PIS e Cofins.")]
    public void No_estoque_so_PIS_e_Cofins_tiram_o_credito(string texto, string esperado) => Assert.Equal(esperado, Em(OndeColar.Estoque, texto));

    [Fact]
    public void Folha_juros_e_impostos_nao_sao_compras()
    {
        var (linhas, avisos) = Colagem.Ler("Conta\tValor\nSalários\t10.000,00\nINSS e FGTS\t3.000,00\nEnergia elétrica\t800,00\nTecido\t5.000,00\nTotal\t18.800,00", OndeColar.Compras);
        Assert.Equal([("Energia elétrica", true), ("Tecido", false)], linhas.Select(l => (l.Nome, l.Despesa)));
        Assert.Equal(["Ficou de fora o que não dá crédito, R$ 13.000,00: Salários, INSS e FGTS. Some em Outras despesas, na Visão geral.", "A linha 6 é um total, e ficou de fora.", Colagem.SemColunaDeCodigo], avisos);
        // Nas vendas, a palavra pode ser o nome do produto.
        Assert.Equal(2, Colagem.Ler("Produto\tValor\nFolha A4\t10,00\nTecido\t5,00").Linhas.Count);
    }

    [Theory]
    [InlineData("Compra\tTipo\tValor\nLimpeza\tServiço\t10,00\nTecido\tMercadoria\t10,00", "True,False")]
    [InlineData("Despesa\tValor\nLimpeza\t10,00\nTecido\t10,00", "True,True")]
    public void A_planilha_diz_o_que_e_despesa(string texto, string esperado) =>
        Assert.Equal(esperado, string.Join(',', Colagem.Ler(texto, OndeColar.Compras).Linhas.Select(l => l.Despesa)));

    [Fact]
    public void Contratos_com_as_datas_da_planilha()
    {
        var (linhas, avisos) = Colagem.Ler("Contrato\tValor mensal\tInício\tTérmino\nA\t10,00\t01/03/2027\t28/02/2029\nB\t10,00\t\t\nC\t10,00\t05/2028\t01/2028", OndeColar.Contratos);
        Assert.Equal([new Vigencia(new(2027, 3, 1), new(2029, 2, 28)), null, null], linhas.Select(l => l.Vigencia));
        Assert.Equal("Linha 4: não entendi as datas \"05/2028\" e \"01/2028\".", Assert.Single(avisos));
    }

    [Fact]
    public void O_recado_diz_o_total_e_no_maximo_tres_avisos()
    {
        Assert.Equal("12 linhas, R$ 48.300,00.", Colagem.Recado(12, 48_300));
        Assert.Equal("1 linha, R$ 5,00. a b c E mais 2 avisos.", Colagem.Juntar(Colagem.Recado(1, 5), ["a", "b", "c", "d", "e"]));
    }

    [Theory]
    [InlineData("03/2027", 2027, 3)]
    [InlineData("3-27", 2027, 3)]
    [InlineData("15/03/2027 00:00:00", 2027, 3)]
    [InlineData("2027-03-15", 2027, 3)]
    [InlineData("13/2027", 0, 0)]
    [InlineData("03/2150", 0, 0)]
    [InlineData("março", 0, 0)]
    public void Mes_do_contrato(string texto, int ano, int mes) =>
        Assert.Equal(ano == 0 ? null : new DateOnly(ano, mes, 1), Datas.LerMes(texto));
}
