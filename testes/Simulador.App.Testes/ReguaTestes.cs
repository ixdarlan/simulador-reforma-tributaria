using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Simulador.App.Controles;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Testes;

public sealed class ReguaTestes
{
    private const double Largura = 712, Altura = 252;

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

    private static Indicador Numero(Medida medida, Operacao? op = null) =>
        Indicadores.DaVenda(Comparador.Comparar(op ?? Venda, new(), TabelasEmbutidas.Carregar()), op ?? Venda, "2027-03").Single(i => i.Medida == medida);

    private static Regua Nova(Medida medida = Medida.Impostos, Operacao? op = null, double largura = Largura, double altura = Altura)
    {
        var regua = new Regua { Indicador = Numero(medida, op), Periodo = "2027-03", Mensagem = "Nada muda." };
        Palco.Montar(new Border { Child = regua }, largura, altura);
        return regua;
    }

    private static List<ListBoxItem> Colunas(Regua regua) => [.. Palco.Dentro<ListBoxItem>(regua)];

    private static IEnumerable<string> Textos(Regua regua) => Palco.Dentro<TextBlock>(regua).Where(t => t.Visibility == Visibility.Visible).Select(t => t.Text);

    [Fact]
    public void Setas_home_e_end_mudam_o_periodo() => Palco.Rodar(() =>
    {
        var regua = Nova();
        string? Depois(Key tecla) => regua.Andar(tecla) ? regua.Periodo : null;
        Assert.Equal(["2028", "2029", "2028", "2026", "2026", "2033", "2033"], new[] { Key.Right, Key.Right, Key.Left, Key.Home, Key.Left, Key.End, Key.Right }.Select(Depois));
        Assert.False(regua.Andar(Key.A));
    });

    [Fact]
    public void Escolher_a_coluna_muda_o_periodo_e_o_contrario_tambem() => Palco.Rodar(() =>
    {
        var regua = Nova();
        Assert.Equal("2027-03", Periodo(Colunas(regua).Single(c => c.IsSelected)));
        var peer = UIElementAutomationPeer.CreatePeerForElement(Palco.Dentro<ListBox>(regua).Single()).GetChildren()[5];
        ((ISelectionItemProvider)peer.GetPattern(PatternInterface.SelectionItem)).Select();
        Assert.Equal("2030", regua.Periodo);
        regua.Periodo = "2033";
        Assert.Equal("2033", Periodo(Colunas(regua).Single(c => c.IsSelected)));

        static string Periodo(ListBoxItem coluna) => (string)coluna.Content;
    });

    [Fact]
    public void Nome_da_coluna_para_o_leitor() => Palco.Rodar(() =>
    {
        var regua = Nova();
        Assert.Equal("Março a dezembro de 2027. Impostos 258,63: impostos de hoje 180,50, CBS 77,39, IBS 0,74. 2,78 a mais que hoje.", AutomationProperties.GetName(Colunas(regua)[2]));
        regua.Indicador = Numero(Medida.PrecoFinal);
        Assert.Equal("Março a dezembro de 2027. Preço final 1.002,78. 2,78 a mais que hoje.", AutomationProperties.GetName(Colunas(regua)[2]));
    });

    [Fact]
    public void Sem_o_que_mostrar_aparece_a_mensagem() => Palco.Rodar(() =>
    {
        var regua = Nova(Medida.Sobra);
        Assert.Contains("Nada muda.", Textos(regua));
        Assert.DoesNotContain(Textos(regua), t => t.StartsWith("cada ponto", StringComparison.Ordinal));
        // A escolha do período continua valendo.
        Assert.Equal(9, Colunas(regua).Count);
        // A coluna acesa fica só atrás do valor, e não atrás da frase.
        Assert.InRange(Acesa(regua).Height, 1, 30);

        regua.Indicador = Numero(Medida.Impostos);
        regua.UpdateLayout();
        Assert.DoesNotContain("Nada muda.", Textos(regua));
        Assert.InRange(Acesa(regua).Height, 100, 200);

        static FrameworkElement Acesa(Regua regua) => Palco.Dentro<Border>(regua).Single(b => b.Name == "PART_Acesa");
    });

    /// <summary>A quantidade de linhas vem da altura, e dela o valor do ponto. São as duas primeiras linhas da tabela do plano.</summary>
    [Theory]
    [InlineData(252, "cada ponto vale R$ 2,00")]
    [InlineData(186, "cada ponto vale R$ 5,00")]
    public void Valor_do_ponto_segue_a_altura(double altura, string esperado) => Palco.Rodar(() =>
        Assert.Contains(esperado, Textos(Nova(altura: altura))));

    [Fact]
    public void Legenda_so_tem_o_que_existe_na_venda() => Palco.Rodar(() =>
    {
        Assert.Equal(["Impostos de hoje", "CBS", "IBS"], Legenda(Nova()));
        // Baixa, a régua não tem lugar para o colchete da projeção, e a legenda diz.
        Assert.Equal(["Impostos de hoje", "CBS", "IBS", "projeção"], Legenda(Nova(altura: 186)));
        Assert.Equal(["Impostos de hoje"], Legenda(Nova(op: Venda with { Classificacao = "200003" })));
        Assert.Equal([], Legenda(Nova(Medida.PrecoFinal)));
        Assert.Equal(["projeção"], Legenda(Nova(Medida.PrecoFinal, altura: 186)));

        static IEnumerable<string> Legenda(Regua regua) => regua.Legenda.Select(i => i.Nome);
    });

    /// <summary>
    /// Em toda escala do Windows, cada ponto cai em pixels inteiros: na coluna de 2033 só há a cor do fundo, a da CBS e a do IBS.
    /// Uma borda borrada daria mais uma cor.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(1.75)]
    [InlineData(2)]
    public void Ponto_sem_borda_borrada(double escala) => Palco.Rodar(() =>
    {
        foreach (var medida in new[] { Medida.Impostos, Medida.PrecoFinal })
        {
            var regua = new Regua { Indicador = Numero(medida), Periodo = "2026" };
            var fundo = new Border { Background = (Brush)Application.Current.FindResource("Painel"), Child = regua };
            Palco.Montar(fundo, Largura, Altura);
            // Só depois de montado: quem nasce depois só herda a escala em um programa que diz entendê-la, e o dos testes não diz.
            VisualTreeHelper.SetRootDpi(fundo, new DpiScale(escala, escala));
            fundo.UpdateLayout();
            var imagem = new RenderTargetBitmap((int)Math.Ceiling(Largura * escala), (int)Math.Ceiling(Altura * escala), 96 * escala, 96 * escala, PixelFormats.Pbgra32);
            imagem.Render(fundo);
            // A coluna de 2033, da linha de baixo até a metade: longe do texto e da linha de hoje.
            var (x, y, l, a) = ((int)(8.1 * Largura / 9 * escala), (int)(130 * escala), (int)(0.8 * Largura / 9 * escala), (int)(60 * escala));
            var pontos = new uint[l * a];
            imagem.CopyPixels(new Int32Rect(x, y, l, a), pontos, l * 4, 0);
            Assert.InRange(pontos.Distinct().Count(), 2, medida == Medida.Impostos ? 3 : 2);
        }
    });

    /// <summary>A palavra fica à direita quando a última barra não chega à linha. Senão, no vão entre as duas primeiras, onde nunca há ponto.</summary>
    [Fact]
    public void Palavra_hoje_nao_encosta_nos_pontos() => Palco.Rodar(() =>
    {
        const double coluna = Largura / 9;
        var desce = Nova();
        Assert.InRange(LinhasComTinta(desce, Largura - 15, Largura), 6, 20);
        Assert.InRange(LinhasComTinta(desce, coluna - 8, coluna + 8), 1, 2);

        var servico = Venda with { Tipo = TipoOperacao.Servico, Vendedor = RegimeVendedor.LucroPresumido, Hoje = new() { Iss = 5 } };
        var noSimples = Venda with { Valor = 1030, Vendedor = RegimeVendedor.SimplesNacional, Simples = new(AnexoSimples.I, 600_000, 50_000) };
        // No Simples o imposto não muda, mas a última linha de pontos, incompleta, passa um pouco da linha de hoje.
        foreach (var op in new[] { servico, noSimples })
        {
            var regua = Nova(op: op);
            Assert.InRange(LinhasComTinta(regua, coluna - 8, coluna + 8), 6, 20);
            // Antes da primeira coluna e depois da última só passam a linha de hoje e a da base.
            Assert.InRange(LinhasComTinta(regua, 0, 18), 1, 2);
            Assert.InRange(LinhasComTinta(regua, Largura - 15, Largura), 1, 2);
        }

        // Quantas linhas de pixels têm algo pintado naquela faixa, do valor até a base.
        static int LinhasComTinta(Regua regua, double de, double ate)
        {
            var imagem = new RenderTargetBitmap((int)Largura, (int)Altura, 96, 96, PixelFormats.Pbgra32);
            imagem.Render(regua);
            var (x, l) = ((int)de, (int)(ate - de));
            var linhas = 0;
            for (var y = 65; y < Altura - 30; y++)
            {
                var pontos = new uint[l];
                imagem.CopyPixels(new Int32Rect(x, y, l, 1), pontos, l * 4, 0);
                linhas += pontos.Any(p => p >> 24 > 90) ? 1 : 0;
            }
            return linhas;
        }
    });

    [Fact]
    public void Grafico_de_diferenca_diz_o_que_mostra_e_nao_deixa_ano_vazio() => Palco.Rodar(() =>
    {
        var preco = Nova(Medida.PrecoFinal);
        Assert.Contains("Preço final: diferença contra hoje", Textos(preco));
        // 2026 e janeiro de 2027 custam o mesmo que hoje: em vez de coluna vazia, a palavra.
        Assert.Equal([0, 1], preco.Iguais);

        var impostos = Nova();
        Assert.Contains("Impostos em cada período", Textos(impostos));
        Assert.Empty(impostos.Iguais);
    });

    [Fact]
    public void Valor_que_nao_cabe_na_coluna_vai_abreviado() => Palco.Rodar(() =>
    {
        Assert.Equal("255,85", Nova().Valores[0]);
        Assert.Equal("255,9 mi", Nova(op: Venda with { Valor = 999_999_999.99m }).Valores[0]);
    });
}
