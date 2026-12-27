using System.Globalization;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Testes;

/// <summary>Quanto vale um ponto da régua e quantos cada período recebe.</summary>
public class PontosTestes
{
    private static readonly string[] Periodos = ["2026", "2027-01", "2027-03", "2028", "2029", "2030", "2031", "2032", "2033"];

    private static readonly Camada[] Ordem = [Camada.ImpostosDeHoje, Camada.Cbs, Camada.Ibs, Camada.Seletivo];

    // De baixo para cima em cada coluna: impostos de hoje, CBS, IBS e Seletivo.
    private const string Mercadoria = "255.85 255.85 180.50+77.39+0.74 180.50+77.39+0.74 159.80+68.54+13.91 141.40+68.54+27.83 123.18+68.54+41.74 105.14+68.54+55.66 0+68.54+139.16";
    private const string ARecolher = "10193 10193 8333.91+2943.43+28.32 8333.91+2943.43+28.32 7377.93+2606.63+529.25 6528.34+2606.63+1058.51 5687.28+2606.63+1587.76 4854.23+2606.63+2116.99 0+2606.63+5292.50";
    private const string Creditos = "10800 10800 10830.10+5273.30+50.68 10830.10+5273.30+50.68 9587.79+4669.91+948.18 8483.73+4669.91+1896.35 7390.75+4669.91+2844.53 6308.18+4669.91+3792.73 0+4669.91+9481.81";

    private static decimal N(string texto) => decimal.Parse(texto, CultureInfo.InvariantCulture);

    private static IReadOnlyList<SerieDoPeriodo> Series(string valores) =>
        [.. valores.Split(' ').Select((coluna, i) => new SerieDoPeriodo(Periodos[i], [.. coluna.Split('+').Select((v, j) => new ParteDaBarra(Ordem[j], N(v), false))]))];

    private static string Escrever(GeometriaDePontos g) =>
        string.Join(' ', g.Colunas.Select(c => c.Faixas.Count == 0 ? "0" : (c.AbaixoDaLinha ? "-" : "") + string.Join('+', c.Faixas.Select(f => f.Pontos))));

    private static Resultado Vender(Operacao op, Hipoteses? h = null) => Comparador.Comparar(op, h ?? new(), Casos.Tabelas);

    [Theory]
    [InlineData(Mercadoria, 22, "2", 6, "128 128 90+38+1 90+38+1 80+34+7 71+34+14 62+34+21 53+34+28 34+70")]
    [InlineData(Mercadoria, 14, "5", 4, "51 51 36+15+1 36+15+1 32+13+3 28+14+6 25+14+8 21+14+11 14+28")]
    [InlineData(ARecolher, 19, "100", 6, "102 102 83+29+1 83+29+1 74+26+5 65+26+11 57+26+16 49+26+21 26+53")]
    [InlineData(Creditos, 19, "200", 5, "54 54 54+26+1 54+26+1 48+23+5 42+23+10 37+24+14 32+23+19 23+48")]
    [InlineData("0.02+0.01+0.01", 22, "0.01", 4, "2+1+1")]
    [InlineData("999999999.99+1+1", 22, "10000000", 5, "99+1+1")]
    [InlineData("131.70+0.10+0.10+0.10", 22, "1", 6, "129+1+1+1")]
    [InlineData("0.01", 22, "0.01", 4, "1")]
    public void Empilhar_reparte_os_pontos(string valores, int linhas, string ponto, int largura, string esperado)
    {
        var series = Series(valores);
        var g = GeometriaDePontos.Empilhar(series, series[0].Partes.Sum(p => p.Valor), linhas);
        Assert.Equal((N(ponto), largura, esperado), (g.ValorDoPonto, g.PontosPorLinha, Escrever(g)));
        Assert.Equal(series.Select(s => s.Partes.Sum(p => p.Valor)), g.Colunas.Select(c => c.Valor));
    }

    [Theory]
    [InlineData("1000 1000 1002.78 1002.78 986.40 981.92 977.61 973.49 951.85", 22, "0.5", 5, 2, 20, "0 0 6 6 -27 -36 -45 -53 -96")]
    [InlineData("1000 1000 1002.78 1002.78 986.40 981.92 977.61 973.49 951.85", 14, "1", 4, 1, 12, "0 0 3 3 -14 -18 -22 -27 -48")]
    [InlineData("22807.00 22807.00 27675.56 27675.56 27743.54 27804.45 27865.63 27927.09 28302.20", 19, "50", 6, 19, 0, "0 0 97 97 99 100 101 102 110")]
    [InlineData("0 0 -0.09 -0.09 -1.82 -2.34 -2.85 -3.34 -5.97", 19, "0.1", 4, 0, 15, "0 0 -1 -1 -18 -23 -29 -33 -60")]
    public void Diferencas_sobem_e_descem_da_linha_de_hoje(string valores, int linhas, string ponto, int largura, int acima, int abaixo, string esperado)
    {
        ValorDoPeriodo[] serie = [.. valores.Split(' ').Select((v, i) => new ValorDoPeriodo(Periodos[i], N(v), false))];
        var g = GeometriaDePontos.Diferencas(serie, serie[0].Valor, linhas)!;
        Assert.Equal((N(ponto), largura, acima, abaixo, esperado), (g.ValorDoPonto, g.PontosPorLinha, g.LinhasAcima, g.LinhasAbaixo, Escrever(g)));
        Assert.Equal(serie.Select(v => v.Valor), g.Colunas.Select(c => c.Valor));
    }

    [Fact]
    public void Segurando_o_preco_a_sobra_desce_e_depois_sobe()
    {
        var r = Vender(Casos.Mercadoria(), new() { Preco = HipoteseDePreco.SegurarPreco });
        var g = GeometriaDePontos.Diferencas([.. r.Periodos.Select(p => new ValorDoPeriodo(p.Periodo, p.PrecoLiquido, false))], r.Hoje.PrecoLiquido, 22)!;
        Assert.Equal((0.5m, 4, 19, 1, "0 0 -4 -4 21 27 34 41 75"), (g.ValorDoPonto, g.PontosPorLinha, g.LinhasAcima, g.LinhasAbaixo, Escrever(g)));
    }

    [Fact]
    public void O_titulo_diz_quando_os_pontos_mostram_so_a_diferenca()
    {
        ValorDoPeriodo[] serie = [new("2026", 1000, false), new("2033", 951.85m, false)];
        var preco = new Indicador(Medida.PrecoFinal, "Preço final", 951.85m, -48.15m, 1000, serie);
        var impostos = preco with { Titulo = "Impostos", Partes = Series("1 1") };
        // Contra outra coisa, o título já diz a diferença, e o valor é ela.
        var entreDuas = preco with { Titulo = "Impostos de B menos os de A", Referencia = new("A", "igual a A", "que A") };

        Assert.Equal("Preço final: diferença contra hoje", preco.TituloDoGrafico);
        Assert.Equal("Impostos em cada período", impostos.TituloDoGrafico);
        Assert.Equal("Impostos de B menos os de A em cada período", entreDuas.TituloDoGrafico);
    }

    [Fact]
    public void Nada_muda_nao_tem_grafico() =>
        Assert.Null(GeometriaDePontos.Diferencas([.. Periodos.Select(p => new ValorDoPeriodo(p, 744.15m, false))], 744.15m, 22));

    [Fact]
    public void Venda_sem_imposto_tem_as_colunas_e_nenhum_ponto()
    {
        var g = GeometriaDePontos.Empilhar(Series("0 0+0+0"), 0, 22);
        Assert.Equal((2, "0 0"), (g.Colunas.Count, Escrever(g)));
    }

    /// <summary>As camadas da régua são os mesmos impostos da tabela, e o vazado segue a alíquota: a do ICMS está na lei até 2032, a do IBS de 2029 não.</summary>
    [Fact]
    public void Vazado_segue_a_aliquota()
    {
        var r = Vender(Casos.Mercadoria());
        var g = GeometriaDePontos.Empilhar(Camadas.DosImpostos(r), r.Hoje.TotalTributos, 22);
        Assert.Equal("128 128 90+38+1 90+38+1 80+34+7 71+34+14 62+34+21 53+34+28 34+70", Escrever(g));
        bool Vazado(string periodo, Camada camada) => g.Colunas.Single(c => c.Periodo == periodo).Faixas.Single(f => f.Camada == camada).Vazado;
        Assert.False(Vazado("2027-03", Camada.Cbs));
        Assert.True(Vazado("2028", Camada.Cbs));
        Assert.False(Vazado("2028", Camada.Ibs));
        Assert.True(Vazado("2029", Camada.Ibs));
        Assert.False(Vazado("2032", Camada.ImpostosDeHoje));
    }

    /// <summary>Em qualquer venda e altura: nenhuma coluna passa do alto, nenhum imposto some e nenhuma soma se perde.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(14)]
    [InlineData(19)]
    [InlineData(22)]
    public void Toda_venda_cabe_na_altura(int linhas)
    {
        Operacao[] vendas = [Casos.Mercadoria(), Casos.Servico(), Casos.Frete(), Casos.Internet(), Casos.Aluguel(), Casos.ParaBahia(), Casos.DoSimples(AnexoSimples.I, 600_000, 50_000)];
        foreach (var r in vendas.SelectMany(v => new[] { 0.01m, 0.37m, 1, 99.90m, 1_000, 123_456.78m, 999_999_999.99m }.Select(valor => Vender(v with { Valor = valor }))))
        {
            var series = Camadas.DosImpostos(r);
            var g = GeometriaDePontos.Empilhar(series, r.Hoje.TotalTributos, linhas);
            Assert.InRange(g.PontosPorLinha, 4, 6);
            foreach (var (coluna, serie, a) in g.Colunas.Zip(series, r.Periodos))
            {
                Assert.InRange(coluna.Faixas.Sum(f => f.Pontos), 0, g.LinhasAcima * g.PontosPorLinha);
                Assert.Equal(serie.Partes.Count(p => p.Valor > 0), coluna.Faixas.Count(f => f.Pontos >= 1));
                Assert.Equal(a.TotalTributos, coluna.Faixas.Sum(f => f.Valor));
            }
            Assert.InRange(g.LinhasAcima, 0, linhas);

            var diferencas = GeometriaDePontos.Diferencas([.. r.Periodos.Select(p => new ValorDoPeriodo(p.Periodo, p.PrecoFinal, false))], r.Hoje.PrecoFinal, linhas);
            Assert.True(diferencas is null || diferencas.LinhasAcima + diferencas.LinhasAbaixo <= linhas);
        }
    }
}
