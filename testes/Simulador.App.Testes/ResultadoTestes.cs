using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Simulador.App.Controles;
using Simulador.App.Paginas;
using Simulador.App.Telas;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Testes;

/// <summary>A resposta da venda: a frase, os números, a régua e as tabelas.</summary>
public sealed class ResultadoTestes
{
    private static string Exemplos([CallerFilePath] string aqui = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(aqui)!, "..", "..", "exemplos"));

    internal static string Caminho(string exemplo) => Path.Combine(Exemplos(), exemplo + ".json");

    internal static string Ler(string exemplo) => File.ReadAllText(Caminho(exemplo));

    private static void Abrir(JanelaVM vm, string exemplo, string? periodo = null)
    {
        Assert.True(vm.Venda.Abrir(Ler(exemplo)), exemplo);
        vm.Venda.Periodo = periodo ?? vm.Venda.Periodo;
        Palco.Assentar();
    }

    private static ResultadoDaVenda Resultado(JanelaPrincipal janela) => Palco.Dentro<ResultadoDaVenda>(janela.Conteudo).Single();

    internal static TabelaNaTela Tabela(JanelaPrincipal janela) => Palco.Dentro<TabelaNaTela>(janela.Conteudo).First(t => t.IsVisible);

    private static ScrollViewer Rolagem(DependencyObject de)
    {
        while (de is not ScrollViewer)
        {
            de = VisualTreeHelper.GetParent(de);
        }
        return (ScrollViewer)de;
    }

    private static TextBlock Celula(TabelaNaTela tabela, string texto) => Palco.Dentro<TextBlock>(tabela).First(t => t.Text == texto);

    internal static string Escrito(TextBlock t) => t.Inlines.Count == 0 ? t.Text : string.Concat(t.Inlines.OfType<Run>().Select(r => r.Text).DefaultIfEmpty(t.Text));

    private static Quadro DoPeriodo(string exemplo, string periodo)
    {
        var tabelas = TabelasEmbutidas.Carregar();
        var caso = ArquivoDeCaso.Ler(Ler(exemplo), tabelas)!;
        return Quadro.DosImpostos(Comparador.Comparar(caso.Operacao, caso.Hipoteses, tabelas), periodo);
    }

    [Fact]
    public void Tabela_do_periodo_mostra_a_diferenca()
    {
        var q = DoPeriodo("mercadoria", "2027-03");
        Assert.Equal(["Hoje", "mar–dez/27", "Diferença"], q.Colunas);
        Assert.Equal(
            [
                "ICMS: 180,00 | 180,50 | +0,50 | EmDisputa",
                "PIS e Cofins: 75,85 | — | −75,85 | ",
                "CBS: — | 77,39 | +77,39 | Oficial",
                "IBS: — | 0,74 | +0,74 | Oficial",
                "Total de impostos: 255,85 | 258,63 | +2,78 | ",
            ],
            q.Linhas.Select(l => $"{l.Titulo}: {string.Join(" | ", l.Celulas)} | {l.Situacao}"));
        Assert.True(q.Linhas[^1] is { Fixa: true, Forte: true });
    }

    /// <summary>O teste não entra no preço: somado ao total, pareceria imposto novo.</summary>
    [Fact]
    public void Periodo_de_teste_mostra_o_que_fica_fora_do_preco()
    {
        var q = DoPeriodo("mercadoria", "2026");
        Assert.Equal(["ICMS", "PIS e Cofins", "Total de impostos", "CBS e IBS de teste, fora do preço"], q.Linhas.Select(l => l.Titulo));
        Assert.Equal(["—", "7,44", ""], q.Linhas[^1].Celulas);
        Assert.Equal("0,00", q.Linhas[0].Celulas[2]);
    }

    [Theory]
    [InlineData(1024, false)]
    [InlineData(1024, true)]
    [InlineData(1280, true)]
    public void Total_e_cabecalho_ficam_a_vista_quando_a_tabela_rola(double largura, bool todos) => Palco.Abrir(largura, (vm, janela) =>
    {
        vm.Venda.TodosOsPeriodos = todos;
        Abrir(vm, "cerveja-de-fabrica");
        var tabela = Tabela(janela);
        var rolagem = Rolagem(tabela);
        Assert.True(rolagem.ScrollableHeight > 0, "Com sete tributos, a tabela rola.");
        var caixa = Palco.Onde(rolagem, janela);
        caixa.Inflate(0.5, 0.5);
        // Antes de rolar, o total já está embaixo. No meio do caminho, o cabeçalho continua em cima.
        Assert.True(caixa.Contains(Palco.Onde(Celula(tabela, "Total de impostos"), janela)));
        var cabecalho = Palco.Onde(Celula(tabela, "Hoje"), janela);
        rolagem.ScrollToVerticalOffset(40);
        Palco.Assentar();
        Assert.Equal(cabecalho, Palco.Onde(Celula(tabela, "Hoje"), janela));
        Assert.True(caixa.Contains(Palco.Onde(Celula(tabela, "Total de impostos"), janela)));
        // O que passa por trás do cabeçalho não aparece através dele.
        Assert.Equal(((SolidColorBrush)janela.FindResource("Painel")).Color, (Fundo(tabela, "Hoje") as SolidColorBrush)?.Color);
    });

    private static Brush? Fundo(TabelaNaTela tabela, string celula) => (VisualTreeHelper.GetParent(Celula(tabela, celula)) as Border)?.Background;

    /// <summary>A primeira tela que a pessoa vê mostra a tabela inteira.</summary>
    [Fact]
    public void Venda_mais_comum_cabe_sem_rolar() => Palco.Abrir(1280, (_, janela) =>
    {
        Assert.Equal((0, 0), (Rolagem(Tabela(janela)).ScrollableHeight, Rolagem(Tabela(janela)).ScrollableWidth));
        Assert.Equal("cada ponto vale R$ 2,00", Palco.Dentro<Regua>(janela.Conteudo).Single().Ponto);
    });

    /// <summary>Quanto vale cada ponto é a escala do gráfico. Sem lugar para a frase, entra a forma curta.</summary>
    [Theory]
    [InlineData("mercadoria", "cada ponto vale R$ 5,00")]
    [InlineData("cerveja-de-fabrica", "ponto: R$ 1,00")]
    public void Escala_do_grafico_esta_sempre_a_vista(string exemplo, string esperado) => Palco.Abrir(1024, (vm, janela) =>
    {
        Abrir(vm, exemplo);
        Palco.Assentar();
        var regua = Palco.Dentro<Regua>(janela.Conteudo).Single();
        var visivel = Assert.Single(Palco.Dentro<TextBlock>(regua), t => t.Text.Contains("ponto") && t.Opacity > 0);
        Assert.Equal(esperado, visivel.Text);
        var legenda = Palco.Dentro<ItemsControl>(regua).First(l => l.ItemsSource == regua.Legenda);
        Assert.True(Palco.Onde(visivel, janela).Right + 8 <= Palco.Onde(legenda, janela).Left);
    });

    [Fact]
    public void Titulo_fica_a_vista_quando_a_tabela_anda_para_o_lado() => Palco.Abrir(1024, (vm, janela) =>
    {
        vm.Venda.TodosOsPeriodos = true;
        vm.Venda.Formulario.Valor = "999.999.999,99";
        vm.Venda.Calcular();
        Palco.Assentar();
        var tabela = Tabela(janela);
        var rolagem = Rolagem(tabela);
        Assert.True(rolagem.ScrollableWidth > 0);
        var antes = Palco.Onde(Celula(tabela, "ICMS"), janela);
        rolagem.ScrollToRightEnd();
        Palco.Assentar();
        Assert.Equal(antes, Palco.Onde(Celula(tabela, "ICMS"), janela));
        var fim = Palco.Onde(Celula(tabela, "2033"), janela);
        Assert.True(fim.Left > antes.Right && fim.Right <= Palco.Onde(rolagem, janela).Right + 0.5, $"{fim}");
    });

    /// <summary>A segunda letra é a do Windows 10, um pouco mais larga.</summary>
    [Theory]
    [InlineData("Segoe UI Variable Text")]
    [InlineData("Segoe UI")]
    public void Todos_os_periodos_cabem_sem_andar_para_o_lado(string letra) => Palco.Abrir(1280, (vm, janela) =>
    {
        janela.FontFamily = new(letra);
        vm.Venda.TodosOsPeriodos = true;
        Palco.Assentar();
        Assert.Equal(["Hoje", "2026", "jan–fev/27", "mar–dez/27", "2028", "2029", "2030", "2031", "2032", "2033"], vm.Venda.Impostos!.Colunas);
        Assert.Equal(0, Rolagem(Tabela(janela)).ScrollableWidth);
    });

    [Fact]
    public void Escolher_um_numero_troca_o_grafico() => Palco.Abrir(1280, (vm, janela) =>
    {
        var numeros = Assert.Single(Palco.Dentro<Numeros>(janela.Conteudo));
        Assert.True(numeros.IsVisible);
        numeros.SelectedIndex = 1;
        Palco.Assentar();
        Assert.Equal(Medida.PrecoFinal, vm.Venda.Medida);
        Assert.Equal("Preço final", Palco.Dentro<Regua>(janela.Conteudo).Single().Indicador!.Titulo);
    });

    /// <summary>Todos os exemplos, com o texto mais comprido de cada período: nada sai da janela nem se sobrepõe.</summary>
    [Theory]
    [InlineData(1024)]
    [InlineData(1280)]
    [InlineData(1600)]
    public void Resultado_cabe_na_janela(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        foreach (var arquivo in Directory.GetFiles(Exemplos(), "*.json"))
        {
            Abrir(vm, Path.GetFileNameWithoutExtension(arquivo));
            Conferir(Path.GetFileNameWithoutExtension(arquivo));
        }
        vm.Venda.Formulario.Valor = "999.999.999,99";
        vm.Venda.Calcular();
        Palco.Assentar();
        Conferir("o maior valor");

        void Conferir(string qual)
        {
            var resultado = Resultado(janela);
            var limite = Palco.Onde(janela.Conteudo, janela);
            limite.Inflate(0.5, 0.5);
            double chao = 0;
            foreach (var parte in new FrameworkElement[] { resultado.Resposta, resultado.Complemento, resultado.Numeros, resultado.PainelDoGrafico, resultado.PainelDasAbas }.Where(p => p.IsVisible))
            {
                var onde = Palco.Onde(parte, janela);
                Assert.True(limite.Contains(onde), $"{qual}, {parte.Name}: {onde} fora de {limite}");
                Assert.True(onde.Top >= chao - 0.5, $"{qual}, {parte.Name} por cima do anterior: {onde.Top} < {chao}");
                chao = onde.Bottom;
            }
            Assert.InRange(resultado.Resposta.ActualHeight, 1, 3 * resultado.Resposta.LineHeight + 0.5);
        }
    });

    [Fact]
    public void Avisos_da_venda_ficam_embaixo_da_resposta()
    {
        var vm = new SimuladorVM(TabelasEmbutidas.Carregar());
        Assert.Equal("Em 2033, R$ 951,85 (projeção).", SemMarcas(vm.Complemento));
        Assert.StartsWith("Repassando todo o imposto", vm.Resposta);
        Assert.EndsWith("em março de 2027.", vm.Resposta);
        Assert.True(vm.Abrir(Ler("cerveja-de-fabrica")));
        Assert.StartsWith("Em 2033, R$ 185,53 (projeção). O IPI vai a zero quando a CBS começa", SemMarcas(vm.Complemento));
        vm.Hipoteses.Mantida = true;
        vm.Calcular();
        Assert.EndsWith("Hipóteses trocadas: alíquota de 2029 a 2033: 29,2%.", vm.Complemento);
    }

    /// <summary>Com a resposta de uma linha só, o complemento sobe junto, e os números ficam onde estavam.</summary>
    [Theory]
    [InlineData(1024)]
    [InlineData(1280)]
    public void Complemento_fica_junto_da_resposta(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        var resultado = Resultado(janela);
        var numeros = Palco.Onde(resultado.Numeros, janela).Top;
        Abrir(vm, "arroz");
        Assert.InRange(Palco.Onde(resultado.Complemento, janela).Top - Palco.Onde(resultado.Resposta, janela).Bottom, 2, 12);
        Assert.Equal(numeros, Palco.Onde(resultado.Numeros, janela).Top, 0.5);
    });

    [Fact]
    public void Conta_nao_quebra_no_meio_do_parentese()
    {
        var vm = new SimuladorVM(TabelasEmbutidas.Carregar());
        Assert.True(vm.Abrir(Ler("aluguel-de-imovel")));
        var conta = vm.Memoria.First(l => l.Titulo == "CBS").Conta;
        Assert.Equal("4.817,50 × 3,12%, que é 10,4% × (1 − 70%)", SemMarcas(conta));
        Assert.Contains("(1\u00A0−\u00A070%)", conta);
    }

    // A marca impede o WPF de separar o R do $ no fim da linha.
    private static string SemMarcas(string texto) => texto.Replace("\u2060", "").Replace('\u00A0', ' ');

    [Fact]
    public void Campo_errado_apaga_o_resultado_e_diz_qual_e() => Palco.Abrir(1280, (vm, janela) =>
    {
        var resultado = Resultado(janela);
        Assert.Equal((1, 1), (resultado.Resposta.Opacity, resultado.Partes.Opacity));
        vm.Venda.Formulario.Valor = "mil";
        vm.Venda.Calcular();
        Palco.Assentar();
        Assert.Equal("Mostrando a última conta certa. Corrija o campo Valor.", vm.Venda.Complemento);
        Assert.Contains("1.002,78", vm.Venda.Resposta);
        Assert.Equal((0.5, 0.5, 1), (resultado.Resposta.Opacity, resultado.Partes.Opacity, resultado.Complemento.Opacity));
        vm.Venda.Formulario.Icms = "abc";
        vm.Venda.Calcular();
        Assert.Equal("Mostrando a última conta certa. Corrija os campos Valor e ICMS.", vm.Venda.Complemento);
        (vm.Venda.Formulario.Valor, vm.Venda.Formulario.Icms) = ("1.000,00", "18");
        vm.Venda.Calcular();
        Palco.Assentar();
        Assert.Equal(1, resultado.Partes.Opacity);
    });

    /// <summary>Todo campo que pode dar erro tem um nome para a frase: sem ele, ela sairia pela metade.</summary>
    [Fact]
    public void Todo_campo_com_erro_tem_nome()
    {
        var vm = new SimuladorVM(TabelasEmbutidas.Carregar());
        vm.Hipoteses.Outra = true;
        vm.Hipoteses.Cbs = "oito";
        vm.Calcular();
        Assert.Equal("Mostrando a última conta certa. Corrija a CBS e o IBS em Hipóteses.", vm.Complemento);
        Assert.All(FormularioVM.NomesDosCampos, c => Assert.NotEqual("", c.Value));
        var validados = File.ReadAllText(Path.Combine(Exemplos(), "..", "src", "Simulador.Motor", "Validador.cs"));
        foreach (var campo in new[] { "Valor", "Frete", "Seguro", "Outras", "Desconto", "Receita12Meses", "ReceitaDoMes", "Iss", "Icms", "ReducaoDaBase", "Ipi", "PisCofins" })
        {
            Assert.Contains($"\"{campo}\"", validados);
            Assert.Contains(campo, FormularioVM.NomesDosCampos.Keys);
        }
    }

    [Fact]
    public void Contagem_da_aba_some_quando_nao_ha_ponto_em_aberto() => Palco.Abrir(1280, (vm, janela) =>
    {
        string Contagem() => Segmento.GetContagem(Palco.Dentro<TabItem>(janela.Conteudo).Single(t => Equals(t.Tag, Aba.EmAberto)));
        Assert.Equal("3", Contagem());
        Abrir(vm, "simples-comercio");
        Assert.Equal((0, ""), (vm.Venda.Abertos.Count, Contagem()));
    });

    [Fact]
    public void Janela_larga_mostra_a_conta_ao_lado() => Palco.Abrir(1600, (vm, janela) =>
    {
        var resultado = Resultado(janela);
        TabItem DaConta() => Palco.Dentro<TabItem>(resultado).Single(t => Equals(t.Tag, Aba.Conta));
        Assert.Equal((true, true, 320), (vm.Larga, resultado.Lado.IsVisible, resultado.Lado.ActualWidth));
        Assert.False(DaConta().IsVisible);
        Assert.Contains("744,15 × 10,4%", Palco.Dentro<TextBlock>(resultado.Lado).Select(t => t.Text));
        janela.Width = 1280;
        Palco.Assentar();
        Assert.Equal((false, false, true), (vm.Larga, resultado.Lado.IsVisible, DaConta().IsVisible));

        // Com a conta escolhida na aba, crescer a janela não pode deixar a aba sem dono.
        vm.Venda.Aba = Aba.Conta;
        Palco.Assentar();
        janela.Width = 1600;
        Palco.Assentar();
        Assert.True(resultado.Lado.IsVisible);
        Assert.Equal(Aba.Impostos, vm.Venda.Aba);
    });

    [Fact]
    public void Nada_na_tela_junta_informacoes_com_ponto_no_meio() => Palco.Abrir(1280, (vm, janela) =>
    {
        foreach (var pagina in Enum.GetValues<Pagina>())
        {
            vm.Ir(pagina);
            foreach (var aba in Enum.GetValues<Aba>())
            {
                vm.Venda.Aba = aba;
                Palco.Assentar();
                foreach (var lista in Palco.Dentro<ListBox>(janela.Conteudo).Where(l => l.Name == "ListaDaMemoria"))
                {
                    lista.SelectedIndex = 1;
                }
                Palco.Assentar();
                Assert.All(Palco.Dentro<TextBlock>(janela.Raiz), t => Assert.DoesNotContain("·", Escrito(t)));
            }
        }
    });

    [Fact]
    public void Tabelas_vem_em_grupos_na_ordem_da_tela() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Ir(Pagina.Tabelas);
        Palco.Assentar();
        string[] Grupos() => [.. vm.Tabelas.Parametros.Select(p => p.Assunto).Distinct()];
        Assert.Equal(["CBS, IBS e transição", "Cenários de 2029 a 2033", "ICMS", "PIS e Cofins", "Simples Nacional", "Imposto Seletivo", "IRPJ, CSLL e folha", "Governo"], Grupos());
        // O título do grupo está na tela, uma vez, e o de cada coluna em cima do que ela mostra.
        Assert.Single(Palco.Dentro<TextBlock>(janela.Conteudo), t => t.Text == "CBS, IBS e transição");
        Rect Onde(string texto) => Palco.Onde(Palco.Dentro<TextBlock>(janela.Conteudo).First(t => t.Text == texto), janela);
        Assert.Equal(Onde("Imposto").Left, Onde("CBS").Left, 0.5);
        Assert.Equal(Onde("CBS, IBS e transição").Left, Onde("CBS").Left, 0.5);
        Assert.Equal(Onde("Alíquota").Right, Onde("0,9%").Right, 0.5);
        Assert.Equal(Onde("Vale de").Left, Onde("01/01/2026 a 28/02/2027").Left, 0.5);
        Assert.Equal(Onde("Regra e norma").Left, Onde("Alíquota de teste. Não soma ao preço").Left, 0.5);
        vm.Tabelas.Busca = "anexo III";
        Palco.Assentar();
        Assert.Equal(["Simples Nacional"], Grupos());
        Assert.Contains(vm.Tabelas.Parametros, p => p is { Nome: "Anexo III, faixa 1", Valor: "6%" });
        vm.Tabelas.Busca = "xyz";
        Palco.Assentar();
        Assert.Contains("Não achei \"xyz\" nas tabelas. Tente o nome do imposto, a sigla do estado ou o número da lei.", Palco.Dentro<TextBlock>(janela.Conteudo).Where(t => t.IsVisible).Select(t => t.Text));
    });
}
