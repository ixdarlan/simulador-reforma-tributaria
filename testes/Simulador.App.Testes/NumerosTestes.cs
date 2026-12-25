using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Simulador.App.Base;
using Simulador.App.Controles;
using Simulador.App.Telas;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Testes;

public sealed class NumerosTestes
{
    private static readonly Operacao Venda = new()
    {
        Tipo = TipoOperacao.Mercadoria,
        Valor = 1000,
        Vendedor = RegimeVendedor.LucroReal,
        Comprador = TipoComprador.ConsumidorFinal,
        Origem = "SP",
        Destino = "SP",
        Hoje = new() { Icms = 18 },
    };

    private static readonly Operacao ParaEmpresa = Venda with { Comprador = TipoComprador.LucroReal };

    private static IReadOnlyList<Indicador> De(Operacao op, string periodo = "2027-03") =>
        Indicadores.DaVenda(Comparador.Comparar(op, new(), TabelasEmbutidas.Carregar()), op, periodo);

    private static Numeros Novo(Operacao? op = null, double largura = 720, bool estreita = false)
    {
        var numeros = new Numeros { Indicadores = De(op ?? Venda), Periodo = "2027-03" };
        var fundo = new Border { Child = numeros, VerticalAlignment = VerticalAlignment.Top };
        Grade.SetEstreita(fundo, estreita);
        Palco.Montar(fundo, largura, 200);
        return numeros;
    }

    private static List<ListBoxItem> Opcoes(Numeros numeros) => [.. Palco.Dentro<ListBoxItem>(numeros)];

    private static IEnumerable<string> Lidos(Numeros numeros) => Opcoes(numeros).Select(AutomationProperties.GetName);

    private static TextBlock Valor(Numeros numeros, int qual) => Palco.Dentro<TextBlock>(Opcoes(numeros)[qual]).Single(t => t.Name == "valor");

    [Fact]
    public void Cada_numero_diz_ao_leitor_o_que_mudou_e_qual_esta_no_grafico() => Palco.Rodar(() =>
    {
        var numeros = Novo();
        Assert.Equal(
            ["Impostos, 258,63, 2,78 a mais que hoje. Mostrado no gráfico.", "Preço final, 1.002,78, 2,78 a mais que hoje.", "Sobra para você, 744,15, igual a hoje."],
            Lidos(numeros));
        numeros.Medida = Medida.Sobra;
        Assert.Equal("Impostos, 258,63, 2,78 a mais que hoje.", Lidos(numeros).First());
        Assert.Equal("Sobra para você, 744,15, igual a hoje. Mostrado no gráfico.", Lidos(numeros).Last());
    });

    /// <summary>Segurando o preço, 2031 fica com 1.000,01. Um centavo sozinho, na escala dele mesmo, viraria a maior barra.</summary>
    [Fact]
    public void Sobra_do_arredondamento_nao_vira_barra()
    {
        var servico = Venda with { Tipo = TipoOperacao.Servico, Vendedor = RegimeVendedor.LucroPresumido, Hoje = new() { Iss = 5 } };
        var tabelas = TabelasEmbutidas.Carregar();
        var numeros = Indicadores.DaVenda(Comparador.Comparar(servico, new() { Preco = HipoteseDePreco.SegurarPreco }, tabelas), servico, "2033");
        var preco = numeros.Single(n => n.Medida == Medida.PrecoFinal);
        Assert.Contains(preco.Serie, v => v.Valor != preco.Hoje);
        Assert.All(new NumeroNaTela(preco, -1).Diferencas, d => Assert.Equal(0, d));
        Assert.Contains(new NumeroNaTela(numeros.Single(n => n.Medida == Medida.Sobra), -1).Diferencas, d => d < -100);
    }

    [Fact]
    public void Escolher_o_numero_muda_a_medida() => Palco.Rodar(() =>
    {
        var numeros = Novo();
        Opcoes(numeros)[1].IsSelected = true;
        Assert.Equal(Medida.PrecoFinal, numeros.Medida);
        numeros.Medida = Medida.Impostos;
        Assert.True(Opcoes(numeros)[0].IsSelected);
    });

    /// <summary>A lista e a escolha chegam em qualquer ordem, e nenhuma das duas pode apagar a outra.</summary>
    [Fact]
    public void Venda_nova_nao_apaga_a_escolha() => Palco.Rodar(() =>
    {
        var numeros = Novo(ParaEmpresa);
        numeros.Medida = Medida.CustoDoComprador;
        numeros.Indicadores = De(ParaEmpresa, "2033");
        Assert.Equal((Medida.CustoDoComprador, 3), (numeros.Medida, numeros.SelectedIndex));

        numeros.Indicadores = De(Venda);
        Assert.Equal((Medida.CustoDoComprador, -1), (numeros.Medida, numeros.SelectedIndex));
        numeros.Medida = Medida.Impostos;
        Assert.Equal(0, numeros.SelectedIndex);

        numeros.Medida = Medida.CustoDoComprador;
        numeros.Indicadores = De(ParaEmpresa);
        Assert.Equal((Medida.CustoDoComprador, 3), (numeros.Medida, numeros.SelectedIndex));
    });

    [Fact]
    public void Na_janela_estreita_somem_as_barrinhas_e_a_letra_diminui() => Palco.Rodar(() =>
    {
        Assert.Equal((3, 20.0), (Barras(Novo()), Valor(Novo(), 0).FontSize));
        Assert.Equal((0, 17.0), (Barras(Novo(estreita: true)), Valor(Novo(estreita: true), 0).FontSize));

        static int Barras(Numeros numeros) => Palco.Dentro<Barrinhas>(numeros).Count(b => b.Visibility == Visibility.Visible);
    });

    /// <summary>Primeiro a letra diminui. Se nem assim couber, o valor vai abreviado, com o inteiro na dica: número cortado engana.</summary>
    [Theory]
    [InlineData(720, 20, "1.002.787.499,99")]
    [InlineData(660, 17, "1.002.787.499,99")]
    [InlineData(560, 17, "1 bi")]
    public void Numero_enorme_nunca_sai_cortado(double largura, double corpo, string esperado) => Palco.Rodar(() =>
    {
        var numeros = Novo(ParaEmpresa with { Valor = 999_999_999.99m }, largura);
        Assert.Equal((corpo, esperado), (Valor(numeros, 1).FontSize, Valor(numeros, 1).Text));
        Assert.Equal(esperado == "1 bi" ? "1.002.787.499,99" : null, Valor(numeros, 1).ToolTip);
        foreach (var texto in Enumerable.Range(0, 4).Select(i => Valor(numeros, i)))
        {
            var inteiro = new TextBlock { Text = texto.Text, FontSize = texto.FontSize, FontFamily = texto.FontFamily, FontWeight = texto.FontWeight };
            inteiro.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
            Assert.InRange(inteiro.DesiredSize.Width, 1, texto.ActualWidth + 0.5);
        }
    });

    /// <summary>Cada barrinha é a diferença contra hoje: em cima da linha quando passa, embaixo quando falta, um traço quando é igual.</summary>
    [Fact]
    public void Barrinhas_giram_em_volta_de_hoje()
    {
        Assert.Equal([new(0, 10, 4, 1), new(7, 1, 4, 9), new(14, 10, 4, 5)], Barrinhas.Desenhar([0, 10, -5]));
        Assert.Equal([new(0, 1, 4, 1), new(7, 1, 4, 18)], Barrinhas.Desenhar([0, -10]));
        Assert.Equal([new(0, 19, 4, 1), new(7, 1, 4, 18), new(14, 18, 4, 1)], Barrinhas.Desenhar([0, 10, 0.01m]));
        Assert.Equal([new(0, 1, 4, 1), new(7, 1, 4, 1)], Barrinhas.Desenhar([0, 0]));
    }

    [Fact]
    public void Numero_que_nao_existe_na_venda_nova_volta_para_impostos()
    {
        var vm = new SimuladorVM(TabelasEmbutidas.Carregar());
        vm.Formulario.Comprador = TipoComprador.LucroReal;
        vm.Calcular();
        Assert.Equal(4, vm.Numeros.Count);
        vm.Medida = Medida.CustoDoComprador;
        Assert.Equal(Medida.CustoDoComprador, vm.Indicador!.Medida);
        vm.Periodo = "2033";
        Assert.Equal((Medida.CustoDoComprador, "2033"), (vm.Indicador!.Medida, vm.Periodo));

        vm.Formulario.Comprador = TipoComprador.ConsumidorFinal;
        vm.Calcular();
        Assert.Equal((3, Medida.Impostos), (vm.Numeros.Count, vm.Indicador!.Medida));
    }
}
