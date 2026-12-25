using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Testes;

/// <summary>Os números do alto da tela, que escolhem o que o gráfico mostra.</summary>
public class IndicadoresTestes
{
    private static IReadOnlyList<Indicador> Numeros(Operacao op, string periodo, Hipoteses? h = null) =>
        Indicadores.DaVenda(Comparador.Comparar(op, h ?? new(), Casos.Tabelas), op, periodo);

    private static Indicador Um(Operacao op, Medida medida, string periodo = "2027-03", Hipoteses? h = null) => Numeros(op, periodo, h).Single(i => i.Medida == medida);

    private static readonly Hipoteses Segurando = new() { Preco = HipoteseDePreco.SegurarPreco };

    [Fact]
    public void Mercadoria_para_consumidor_tem_tres_numeros() => Assert.Equal(
        [(Medida.Impostos, 258.63m, 2.78m), (Medida.PrecoFinal, 1002.78m, 2.78m), (Medida.Sobra, 744.15m, 0m)],
        Numeros(Casos.Mercadoria(), "2027-03").Select(i => (i.Medida, i.Valor, i.Diferenca)));

    [Fact]
    public void Venda_para_o_lucro_real_tem_o_custo_de_quem_compra()
    {
        var custo = Um(Casos.Mercadoria() with { Comprador = TipoComprador.LucroReal, CompradorRevende = true }, Medida.CustoDoComprador);
        Assert.Equal((744.15m, 0m), (custo.Valor, custo.Diferenca));
    }

    [Fact]
    public void Simples_mostra_a_queda_do_credito()
    {
        var custo = Um(Casos.DoSimples(AnexoSimples.I, 600_000, 50_000) with { Comprador = TipoComprador.LucroReal, CompradorRevende = true }, Medida.CustoDoComprador);
        Assert.Equal((883.41m, 964.77m, 81.36m), (custo.Hoje, custo.Valor, custo.Diferenca));
    }

    [Fact]
    public void Segurando_o_preco_a_sobra_muda()
    {
        var (em2027, em2033) = (Um(Casos.Mercadoria(), Medida.Sobra, "2027-03", Segurando), Um(Casos.Mercadoria(), Medida.Sobra, "2033", Segurando));
        Assert.Equal((742.08m, -2.07m, 781.80m, 37.65m), (em2027.Valor, em2027.Diferenca, em2033.Valor, em2033.Diferenca));
    }

    /// <summary>Quem não toma crédito paga o preço: o quarto número só repetiria o segundo.</summary>
    [Theory]
    [InlineData(TipoComprador.ConsumidorFinal)]
    [InlineData(TipoComprador.SimplesNacional)]
    [InlineData(TipoComprador.Governo)]
    public void Quem_nao_toma_credito_nao_tem_o_quarto_numero(TipoComprador comprador) =>
        Assert.DoesNotContain(Numeros(Casos.Mercadoria() with { Comprador = comprador }, "2028"), i => i.Medida == Medida.CustoDoComprador);

    [Fact]
    public void Impostos_empilha_e_os_outros_comparam_com_hoje()
    {
        Assert.Equal(128, Um(Casos.Mercadoria(), Medida.Impostos).Geometria(22)!.Colunas[0].Faixas.Sum(f => f.Pontos));
        Assert.Equal((2, 20), Um(Casos.Mercadoria(), Medida.PrecoFinal).Geometria(22) is { } g ? (g.LinhasAcima, g.LinhasAbaixo) : default);
    }

    /// <summary>No Simples, a sobra de 2032 difere em um centavo, que é só arredondamento.</summary>
    [Fact]
    public void Centavo_de_arredondamento_nao_vira_grafico()
    {
        var sobra = Um(Casos.DoSimples(AnexoSimples.I, 600_000, 50_000), Medida.Sobra);
        Assert.Contains(sobra.Serie, v => v.Valor != sobra.Hoje);
        Assert.Null(sobra.Geometria(22));
    }

    private static string SemGrafico(Operacao op, Medida medida, Hipoteses? h = null) => Textos.SemGrafico(Um(op, medida, h: h), Comparador.Comparar(op, h ?? new(), Casos.Tabelas), h ?? new());

    [Fact]
    public void Sem_grafico_a_mensagem_diz_por_que()
    {
        Assert.Equal("Repassando tudo, sobra sempre R$ 744,15. Escolha Segurar o preço para ver quanto dela iria embora.", SemGrafico(Casos.Mercadoria(), Medida.Sobra));
        Assert.Equal("Segurando o preço, ele fica em R$ 1.000,00. Escolha Repassar tudo para ver quanto ele mudaria.", SemGrafico(Casos.Mercadoria(), Medida.PrecoFinal, Segurando));
        Assert.Equal("O custo de quem compra fica em R$ 744,15 em todos os períodos.", SemGrafico(Casos.Mercadoria() with { Comprador = TipoComprador.LucroReal, CompradorRevende = true }, Medida.CustoDoComprador));
    }

    /// <summary>No Simples nada muda dos dois jeitos: sugerir a troca não levaria a lugar nenhum.</summary>
    [Fact]
    public void Quando_a_troca_nao_mudaria_nada_a_mensagem_nao_a_sugere()
    {
        var simples = Casos.DoSimples(AnexoSimples.I, 600_000, 50_000);
        Assert.Equal("Sobra sempre R$ 928,10.", SemGrafico(simples, Medida.Sobra));
        Assert.Equal("O preço fica em R$ 1.000,00 em todos os períodos.", SemGrafico(simples, Medida.PrecoFinal));
        Assert.Equal("O preço fica em R$ 1.000,00 em todos os períodos.", SemGrafico(simples, Medida.PrecoFinal, Segurando));
    }

    [Fact]
    public void Venda_sem_imposto_nenhum_nao_tem_grafico()
    {
        var aluguel = Casos.Aluguel() with { Hoje = new() { PisCofins = PisCofinsHoje.Zero }, Classificacao = "200003", SemIss = ServicoSemIss.Nenhum };
        Assert.Null(Um(aluguel, Medida.Impostos).Geometria(22));
        Assert.Equal("Esta venda não paga imposto hoje nem na reforma.", SemGrafico(aluguel, Medida.Impostos));
    }

    /// <summary>O leitor de tela fala a coluna inteira, na ordem em que os olhos leem.</summary>
    [Theory]
    [InlineData(Medida.Impostos, "2027-03", "Março a dezembro de 2027. Impostos 258,63: impostos de hoje 180,50, CBS 77,39, IBS 0,74. 2,78 a mais que hoje.")]
    [InlineData(Medida.Impostos, "2033", "2033. Impostos 207,70: CBS 68,54, IBS 139,16. 48,15 a menos que hoje. Projeção.")]
    [InlineData(Medida.Impostos, "2026", "2026. Impostos 255,85. Igual a hoje.")]
    [InlineData(Medida.PrecoFinal, "2027-03", "Março a dezembro de 2027. Preço final 1.002,78. 2,78 a mais que hoje.")]
    public void Nome_da_coluna_para_o_leitor(Medida medida, string periodo, string esperado) =>
        Assert.Equal(esperado, Textos.DaColuna(Um(Casos.Mercadoria(), medida), periodo));

    [Theory]
    [InlineData(0.01, "cada ponto vale R$ 0,01")]
    [InlineData(2, "cada ponto vale R$ 2,00")]
    [InlineData(2500, "cada ponto vale R$ 2.500,00")]
    [InlineData(1_000_000, "cada ponto vale R$ 1 milhão")]
    [InlineData(2_500_000, "cada ponto vale R$ 2,5 milhões")]
    [InlineData(10_000_000, "cada ponto vale R$ 10 milhões")]
    [InlineData(2, "ponto: R$ 2,00", true)]
    [InlineData(2_500_000, "ponto: R$ 2,5 milhões", true)]
    public void Quanto_vale_cada_ponto(double ponto, string esperado, bool curto = false) => Assert.Equal(esperado, Textos.CadaPonto((decimal)ponto, curto));

    [Theory]
    [InlineData(999.99, "999,99")]
    [InlineData(1000, "1 mil")]
    [InlineData(74_415, "74,4 mil")]
    [InlineData(999_949, "999,9 mil")]
    [InlineData(999_950, "1 mi")]
    [InlineData(255_850_000, "255,9 mi")]
    [InlineData(999_999_999.99, "1 bi")]
    [InlineData(-1_250_000, "−1,3 mi")]
    public void Valor_abreviado(double valor, string esperado) => Assert.Equal(esperado, FormatoBr.Abreviado((decimal)valor));

    [Theory]
    [InlineData("2026", "2026")]
    [InlineData("2027-01", "jan–fev/27")]
    [InlineData("2027-03", "mar–dez/27")]
    [InlineData("2027", "2027")]
    public void Periodo_embaixo_da_coluna(string periodo, string esperado) => Assert.Equal(esperado, Textos.NaRegua(periodo));
}
