using Simulador.Empresa;
using Simulador.Empresa.Planilha;
using Simulador.Relatorio;

namespace Simulador.Testes;

public class PrecoNaPlanilhaTestes
{
    private const string Motivo = "\"Preço de venda\" pode ser o preço de uma unidade, e entrou como o valor do mês. Confira.";

    private static (IReadOnlyList<decimal> Valores, IReadOnlyList<string> Avisos) Colar(string texto, OndeColar onde = OndeColar.Vendas)
    {
        var (linhas, avisos) = Colagem.Ler(texto.Replace(" | ", "\t", StringComparison.Ordinal), onde);
        return ([.. linhas.Select(l => l.Valor)], avisos);
    }

    [Theory]
    [InlineData("Preço de venda")]
    [InlineData("Preço venda (R$)")]
    public void Preco_de_venda_sem_total_pede_para_conferir_uma_vez_so(string titulo)
    {
        // Arrange
        var texto = $"Produto | NCM | {titulo}\nArroz | 1006.30.21 | 59,90\nPanela | 7323.93.00 | 29,90";

        // Act
        var (valores, avisos) = Colar(texto);

        // Assert
        Assert.Equal([59.90m, 29.90m], valores);
        Assert.Equal([Motivo.Replace("Preço de venda", titulo, StringComparison.Ordinal)], avisos);
    }

    [Fact]
    public void Cada_linha_que_entra_fica_para_conferir_com_o_motivo()
    {
        // Arrange
        var linhas = TextoEmLinhas.Ler("Produto\tNCM\tPreço de venda\nArroz\t1006.30.21\t59,90\nPanela\t7323.93.00\t29,90");

        // Act
        var conferidas = Conferidor.Conferir(linhas, Palpite.De(linhas, OndeColar.Vendas), OndeColar.Vendas);

        // Assert
        Assert.All(conferidas, l => Assert.Equal((SituacaoDaLinha.Aviso, Motivo), (l.Situacao, Assert.Single(l.Problemas))));
    }

    [Fact]
    public void Titulo_enorme_vem_cortado_no_motivo()
    {
        // Arrange
        var titulo = "Preço de venda " + new string('x', 32_000);
        var linhas = TextoEmLinhas.Ler($"Produto\tNCM\t{titulo}\nArroz\t1006.30.21\t59,90");

        // Act
        var linha = Assert.Single(Conferidor.Conferir(linhas, Palpite.De(linhas, OndeColar.Vendas), OndeColar.Vendas));

        // Assert
        Assert.Equal(Motivo.Replace("Preço de venda", titulo[..60] + "…", StringComparison.Ordinal), Assert.Single(linha.Problemas));
    }

    [Fact]
    public void Com_coluna_de_quantidade_o_preco_de_venda_nao_e_somado()
    {
        // Act
        var (valores, avisos) = Colar("Produto | Qtd | Preço de venda\nArroz | 100 | 5,00");

        // Assert
        Assert.Empty(valores);
        Assert.Equal(["\"Preço de venda\" parece o valor de uma unidade. Copie também a coluna do valor total."], avisos);
    }

    [Theory]
    [InlineData("Preço de venda | Valor total", "5,00 | 500,00")]
    [InlineData("Preço de venda | Valor", "5,00 | 500,00")]
    [InlineData("Preço total de venda | Situação", "500,00 | ok")]
    public void Com_a_coluna_do_total_nada_a_conferir(string titulos, string valores)
    {
        // Act
        var (lidos, avisos) = Colar($"Produto | NCM | {titulos}\nArroz | 1006.30.21 | {valores}");

        // Assert
        Assert.Equal([500m], lidos);
        Assert.Empty(avisos);
    }

    [Fact]
    public void Nas_compras_o_preco_de_compra_tambem_e_conferido()
    {
        // Act
        var (valores, avisos) = Colar("Produto | NCM | Preço de compra\nArroz | 1006.30.21 | 4,00", OndeColar.Compras);

        // Assert
        Assert.Equal([4m], valores);
        Assert.Equal([Motivo.Replace("venda", "compra", StringComparison.Ordinal)], avisos);
    }
}

public class PrecoSozinhoNaPlanilhaTestes
{
    private const string Aviso = "Li \"Preço\" como o valor do mês de cada linha. Se for o preço de uma unidade, troque pela coluna do total.";

    private static string Texto(string titulos, string valores) =>
        $"Produto | NCM | {titulos}\nArroz | 1006.30.21 | {valores}".Replace(" | ", "\t", StringComparison.Ordinal);

    [Fact]
    public void Preco_sozinho_avisa_que_e_lido_como_o_valor_do_mes() =>
        Assert.Equal(Aviso, Colagem.PrecoLidoComoValor(Texto("Preço", "500,00"), OndeColar.Vendas));

    [Theory]
    [InlineData("Valor", "500,00", OndeColar.Vendas)]
    [InlineData("Preço total", "500,00", OndeColar.Vendas)]
    [InlineData("Preço de venda", "500,00", OndeColar.Vendas)]
    [InlineData("Qtd | Preço", "100 | 5,00", OndeColar.Vendas)]
    [InlineData("Preço", "500,00", OndeColar.Estoque)]
    public void Fora_desse_caso_nao_ha_o_que_avisar(string titulos, string valores, OndeColar onde) =>
        Assert.Null(Colagem.PrecoLidoComoValor(Texto(titulos, valores), onde));

    [Fact]
    public void A_linha_continua_certa_e_a_coluna_leva_o_aviso()
    {
        // Arrange
        var linhas = TextoEmLinhas.Ler(Texto("Preço", "500,00"));

        // Act
        var linha = Assert.Single(Conferidor.Conferir(linhas, Palpite.De(linhas, OndeColar.Vendas), OndeColar.Vendas));

        // Assert
        Assert.Equal((SituacaoDaLinha.Certa, Aviso), (linha.Situacao, linha.AvisoDaColuna));
        Assert.Empty(linha.Problemas);
    }
}
