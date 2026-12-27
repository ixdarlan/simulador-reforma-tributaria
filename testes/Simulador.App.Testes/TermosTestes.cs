using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Xml.Linq;
using Simulador.App.Base;
using Simulador.App.Controles;
using Simulador.App.Telas;
using Simulador.Relatorio;

namespace Simulador.App.Testes;

public partial class TermosTestes
{
    /// <summary>Nome de imposto, que tem a própria dica, e de arquivo, que a pessoa já conhece.</summary>
    private static readonly string[] _conhecidas = ["ICMS", "ISS", "IPI", "PIS", "CBS", "IBS", "PDF", "CSV"];

    [Fact]
    public void Nenhuma_dica_usa_sigla_sem_explicar()
    {
        var pasta = Path.Combine(TelasTestes.Raiz(), "src", "Simulador.App");
        var dicas = Directory.EnumerateFiles(pasta, "*.xaml", SearchOption.AllDirectories)
            .Where(a => !a.Split(Path.DirectorySeparatorChar).Any(p => p is "obj" or "bin"))
            .SelectMany(a => XDocument.Load(a).Descendants().Attributes("ToolTip")).Select(a => a.Value).Where(d => !d.StartsWith('{')).ToList();
        Assert.True(dicas.Count > 8);
        dicas.AddRange(Termos.Todos.Values);
        dicas.AddRange(FormularioVM.OpcoesDePisCofins.Select(o => o.Detalhe));
        Assert.All(dicas, d => Assert.DoesNotContain(Sigla().Matches(d).Select(m => m.Value), s => !_conhecidas.Contains(s)));
    }

    [Theory]
    [InlineData("Sobra para você", "O que fica com quem vende")]
    [InlineData("NCM 1006.30.21", "O código da mercadoria")]
    [InlineData("NBS 1.1401.11.00", "O código do serviço")]
    [InlineData("projeção", "Estimativa")]
    [InlineData("Saldo credor", "Crédito que passa do imposto do mês")]
    [InlineData("Parcial", "Algum valor ficou de fora")]
    [InlineData("em disputa", "Há discussão sobre esta cobrança")]
    [InlineData("Split, no máximo", "O banco separa o imposto")]
    [InlineData("PIS/Cofins", "PIS e Cofins são contribuições")]
    [InlineData("jan–fev/2027", "Janeiro e fevereiro de 2027")]
    [InlineData("mar–dez/2027", "De março a dezembro")]
    [InlineData("Situação", "Diz quão firme")]
    [InlineData("Compras que empatam", "A fatia da receita")]
    [InlineData("Compras com crédito que empatam", "A fatia da receita")]
    [InlineData("Reajuste que empata (estimativa)", "Quanto subir o preço")]
    [InlineData("Proposta B empata por", "O preço na nota")]
    [InlineData("Por fora menos no DAS", "O que CBS e IBS custam")]
    [InlineData("Preço", null)]
    [InlineData("", null)]
    public void Termo_e_achado_pelo_que_esta_na_tela(string texto, string? comeco)
    {
        if (comeco is null)
        {
            Assert.Null(Termos.De(texto));
        }
        else
        {
            Assert.StartsWith(comeco, Termos.De(texto));
        }
    }

    /// <summary>Os quinze da lista do plano, seis dos impostos, dois do resultado e dezessete das legendas. As outras chaves são o jeito como eles aparecem na tela.</summary>
    [Fact]
    public void Sao_quarenta_termos_de_uma_ou_duas_frases()
    {
        Assert.Equal(40, Termos.Todos.Values.Distinct().Count());
        Assert.All(Termos.Todos.Values, v => Assert.True(v.Length <= 100 && !v.EndsWith('.')));
    }

    [Theory]
    [InlineData("LC 214/2025, art. 12", "LC: Lei Complementar")]
    [InlineData("EC 132/2023 (ADCT, art. 125)", "EC: Emenda Constitucional")]
    [InlineData("STF, Tema 118 (ISS na base do PIS e da Cofins)", "STF: Supremo Tribunal Federal")]
    [InlineData("Comunicado conjunto RFB/CGIBS de 23/12/2026", "RFB: Receita Federal do Brasil\nCGIBS: Comitê Gestor do IBS")]
    [InlineData("Lei 10.833/2003", null)]
    public void As_siglas_de_uma_norma_sao_explicadas(string norma, string? comeco)
    {
        if (comeco is null)
        {
            Assert.Null(Termos.DaNorma(norma));
        }
        else
        {
            Assert.StartsWith(comeco, Termos.DaNorma(norma));
        }
    }

    [Fact]
    public void Na_tela_o_termo_e_sublinhado_e_tem_a_dica() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Arquivo.Abrir(ResultadoTestes.Caminho("mercadoria-entre-estados"));
        vm.Venda.Periodo = "2033";
        Palco.Assentar();
        foreach (var termo in new[] { "Sobra para você", "projeção", "DIFAL do destino", "FCP" })
        {
            var bloco = Palco.Dentro<TextBlock>(janela.Conteudo).FirstOrDefault(t => t.Text == termo);
            Assert.True(bloco is not null, termo);
            Assert.Equal(Termos.De(termo), bloco.ToolTip);
            Assert.Equal(Termos.De(termo), AutomationProperties.GetHelpText(bloco));
            Assert.Same(janela.FindResource("Apoio"), Assert.Single(bloco.TextDecorations).Pen.Brush);
        }
        var preco = Palco.Dentro<TextBlock>(janela.Conteudo).First(t => t.Text == "Preço final");
        Assert.Null(preco.ToolTip);
        Assert.Empty(preco.TextDecorations);
        vm.Venda.Formulario.TextoDaBusca = "arroz";
        vm.Venda.Formulario.Produto = vm.Venda.Formulario.Achados[0];
        Palco.Assentar();
        var codigo = Palco.Dentro<TextBlock>(janela.Conteudo).First(t => t.Text.StartsWith("NCM "));
        Assert.Equal(Termos.De("NCM"), codigo.ToolTip);
        Assert.EndsWith(Termos.De("NCM")!, AutomationProperties.GetHelpText(EntradaTestes.Entrada(janela).Busca));
    });

    [Theory]
    [InlineData("CBS", "Tributo federal novo que toma o lugar do PIS e da Cofins")]
    [InlineData("IBS", "Tributo novo dos estados e municípios: toma o lugar do ICMS e do ISS, aos poucos, até 2033")]
    [InlineData("CBS e IBS", "Os dois tributos novos: a CBS é federal, o IBS é dos estados e municípios")]
    [InlineData("ICMS", "Imposto do estado sobre mercadoria, e também sobre transporte e comunicação")]
    [InlineData("ISS", "Imposto da cidade sobre serviço")]
    [InlineData("PIS", "PIS e Cofins são contribuições federais sobre a receita, e acabam quando a CBS começa")]
    [InlineData("Cofins", "PIS e Cofins são contribuições federais sobre a receita, e acabam quando a CBS começa")]
    [InlineData("PIS e Cofins", "PIS e Cofins são contribuições federais sobre a receita, e acabam quando a CBS começa")]
    public void Sigla_de_imposto_tem_explicacao(string sigla, string frase) => Assert.Equal(frase, Termos.De(sigla));

    [Theory]
    [InlineData(Pagina.UmaVenda)]
    [InlineData(Pagina.Fiscal)]
    public void Sigla_de_imposto_ganha_a_dica_sem_mudar_o_nome(Pagina pagina) => Palco.Abrir(1280, (vm, janela) =>
    {
        if (pagina == Pagina.Fiscal)
        {
            vm.Arquivo.Abrir(Exemplo.Loja);
        }
        else
        {
            vm.Arquivo.Abrir(ResultadoTestes.Caminho("mercadoria"));
        }
        vm.IrAPagina(pagina);
        Palco.Assentar();

        var siglas = Palco.Dentro<TextBlock>(janela.Conteudo).Where(t => t.IsVisible && t.Text is "CBS" or "IBS" or "ICMS" or "PIS e Cofins").ToList();

        Assert.NotEmpty(siglas);
        Assert.Contains(siglas, t => t.ToolTip is not null);
        Assert.All(siglas.Where(t => t.ToolTip is not null), t =>
        {
            Assert.NotEmpty(t.TextDecorations);
            Assert.Equal(t.Text, UIElementAutomationPeer.CreatePeerForElement(t).GetName());
        });
    });

    [Fact]
    public void Das_e_explicado_no_titulo_da_divisao() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Arquivo.Abrir(ResultadoTestes.Caminho("simples-comercio"));
        vm.Venda.Aba = Aba.QuemCompra;
        Palco.Assentar();
        var trechos = Palco.Dentro<TextBlock>(janela.Conteudo).SelectMany(t => t.Inlines.OfType<Run>());
        Assert.Equal(Termos.De("DAS"), trechos.First(r => Explicacao.GetTermo(r) == "DAS").ToolTip);
    });

    /// <summary>O sublinhado é um pincel guardado: trocado o tema, ele tem de vir junto.</summary>
    [Fact]
    public void Sublinhado_acompanha_o_tema_e_o_texto() => Palco.Abrir(1280, (_, janela) =>
    {
        Palco.Assentar();
        var bloco = Palco.Dentro<TextBlock>(janela.Conteudo).First(t => t.Text == "Sobra para você");
        var claro = Assert.Single(bloco.TextDecorations).Pen.Brush;
        try
        {
            Tema.Aplicar(Tema.Ler(true));
            Assert.NotEqual(claro.ToString(), Assert.Single(bloco.TextDecorations).Pen.Brush.ToString());
        }
        finally
        {
            Tema.Aplicar(Tema.Ler(false));
        }
        Explicacao.SetTermo(bloco, "Preço");
        Assert.Empty(bloco.TextDecorations);
        Assert.Null(bloco.ToolTip);
    });

    [GeneratedRegex(@"\b[A-Z]{2,}\b")]
    private static partial Regex Sigla();
}
