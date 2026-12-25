using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Automation;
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
    /// <summary>Nome de imposto e de arquivo a pessoa já conhece, ou está na própria nota.</summary>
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

    /// <summary>Os quinze da lista do plano. As outras chaves são o jeito como eles aparecem na tela.</summary>
    [Fact]
    public void Sao_quinze_termos_de_uma_ou_duas_frases()
    {
        Assert.Equal(15, Termos.Todos.Values.Distinct().Count());
        Assert.All(Termos.Todos.Values, v => Assert.True(v.Length <= 100 && !v.EndsWith('.')));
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
        var preco = Palco.Dentro<TextBlock>(janela.Conteudo).First(t => t.Text == "ICMS");
        Assert.Null(preco.ToolTip);
        Assert.Empty(preco.TextDecorations);
        vm.Venda.Formulario.TextoDaBusca = "arroz";
        vm.Venda.Formulario.Produto = vm.Venda.Formulario.Achados[0];
        Palco.Assentar();
        var codigo = Palco.Dentro<TextBlock>(janela.Conteudo).First(t => t.Text.StartsWith("NCM "));
        Assert.Equal(Termos.De("NCM"), codigo.ToolTip);
        Assert.EndsWith(Termos.De("NCM")!, AutomationProperties.GetHelpText(EntradaTestes.Entrada(janela).Busca));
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
