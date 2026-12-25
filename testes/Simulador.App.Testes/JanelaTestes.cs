using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Simulador.App.Controles;
using Simulador.App.Paginas;
using Simulador.App.Telas;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Testes;

/// <summary>A janela de verdade, aberta longe da tela: o menu, a troca de página e as larguras.</summary>
public sealed class JanelaTestes
{
    private static readonly TabelasEmbutidas Tabelas = TabelasEmbutidas.Carregar();

    private static void Abrir(double largura, Action<JanelaVM, JanelaPrincipal> teste) => Palco.Rodar(() =>
    {
        var vm = new JanelaVM(Tabelas);
        var janela = new JanelaPrincipal(vm)
        {
            Width = largura,
            Height = largura > 1100 ? 760 : 640,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -4000,
            ShowInTaskbar = false,
            ShowActivated = false,
        };
        janela.Show();
        try
        {
            Palco.Assentar();
            teste(vm, janela);
        }
        finally
        {
            janela.Close();
        }
    });

    private static void Ir(JanelaVM vm, Pagina pagina)
    {
        vm.Ir(pagina);
        Palco.Assentar();
    }

    private static List<string> Letras(DependencyObject onde) => [.. Palco.Dentro<TextBlock>(onde).Where(t => t.IsVisible).Select(t => t.Text)];

    /// <summary>Sem o desenho da página, o WPF escreveria o nome da classe no lugar dela.</summary>
    [Fact]
    public void Menu_so_tem_pagina_que_existe() => Abrir(1280, (vm, janela) =>
    {
        Assert.Equal(Enum.GetValues<Pagina>(), vm.Menu.Select(i => i.Pagina).Order());
        foreach (var item in vm.Menu)
        {
            var antes = vm.Pagina;
            Ir(vm, item.Pagina);
            Assert.IsAssignableFrom<Geometry>(janela.FindResource(item.Icone));
            Assert.True(item.Aberta, item.Nome);
            if (item.Pagina == Pagina.Hipoteses)
            {
                // Abre ao lado: quem troca uma hipótese precisa ver a conta mudar.
                Assert.Equal((antes, true), (vm.Pagina, vm.Venda.Hipoteses.Aberta));
                continue;
            }
            Assert.Equal(item.Pagina, vm.Pagina);
            var paginas = Palco.Dentro<UserControl>(janela.Conteudo).ToList();
            Assert.NotEmpty(paginas);
            Assert.All(paginas, p => Assert.Equal("Simulador.App.Paginas", p.GetType().Namespace));
        }
    });

    [Fact]
    public void Periodo_continua_ao_trocar_de_pagina() => Abrir(1280, (vm, janela) =>
    {
        var antes = vm.Venda.ParaSalvar();
        (vm.Venda.Periodo, vm.Venda.Medida, vm.Venda.Aba) = ("2031", Medida.PrecoFinal, Aba.Conta);
        Palco.Assentar();
        Ir(vm, Pagina.Tabelas);
        Assert.Empty(Palco.Dentro<Regua>(janela.Conteudo));
        Ir(vm, Pagina.UmaVenda);
        Assert.Equal(("2031", Medida.PrecoFinal, Aba.Conta), (vm.Venda.Periodo, vm.Venda.Medida, vm.Venda.Aba));
        var regua = Assert.Single(Palco.Dentro<Regua>(janela.Conteudo));
        Assert.Equal(("2031", "Preço final"), (regua.Periodo, regua.Indicador?.Titulo));
        // Desmontar e montar o formulário não pode mexer na venda.
        vm.Venda.Calcular();
        Assert.Equal(antes, vm.Venda.ParaSalvar());
    });

    [Theory]
    [InlineData(1024, 52, false)]
    [InlineData(1280, 216, true)]
    public void Janela_estreita_mostra_so_icones(double largura, double menu, bool comNome) => Abrir(largura, (vm, janela) =>
    {
        Assert.Equal((menu, !comNome), (janela.Lateral.ActualWidth, vm.Estreita));
        var letras = Letras(janela.Lateral);
        Assert.All(new[] { "Venda avulsa", "Uma venda", "Regras", "Tabelas" }, nome => Assert.Equal(comNome, letras.Contains(nome)));
        // O nome continua na dica e no leitor de tela.
        var botoes = Palco.Dentro<ButtonBase>(janela.Itens).ToList();
        Assert.Equal(vm.Menu.Select(i => i.Nome), botoes.Select(AutomationProperties.GetName));
        Assert.All(botoes, b => Assert.Equal(!comNome, ToolTipService.GetIsEnabled(b) && b.ToolTip is not null));
    });

    /// <summary>A conta não muda de lugar nem de tamanho: quem troca uma hipótese olha para ela.</summary>
    [Theory]
    [InlineData(1024)]
    [InlineData(1280)]
    public void Hipoteses_ficam_no_lugar_da_entrada(double largura) => Abrir(largura, (vm, janela) =>
    {
        var entrada = Palco.Dentro<EntradaDaVenda>(janela.Conteudo).Single();
        var conta = Palco.Dentro<ResultadoDaVenda>(janela.Conteudo).Single();
        Rect Onde(FrameworkElement e) => e.TransformToAncestor(janela).TransformBounds(new(e.RenderSize));
        var (antes, lugar) = (Onde(conta), Onde(entrada));
        Ir(vm, Pagina.Hipoteses);
        Assert.False(entrada.IsVisible);
        Assert.Equal((antes, lugar), (Onde(conta), Onde(janela.Hipoteses)));
        Ir(vm, Pagina.Hipoteses);
        Assert.Equal((true, false), (entrada.IsVisible, janela.Hipoteses.IsVisible));
        Assert.Equal((antes, lugar), (Onde(conta), Onde(entrada)));
    });

    [Fact]
    public void Topo_diz_onde_a_pessoa_esta() => Abrir(1280, (vm, janela) =>
    {
        Assert.Equal(("Uma venda / ", "Mercadoria de R$ 1.000,00"), (vm.Caminho, vm.Titulo));
        vm.Venda.Formulario.Servico = true;
        vm.Venda.Formulario.Valor = "2.500,00";
        vm.Venda.Calcular();
        Assert.Equal("Serviço de R$ 2.500,00", vm.Titulo);
        Ir(vm, Pagina.Tabelas);
        Assert.Equal(("", "Tabelas"), (vm.Caminho, vm.Titulo));
        Assert.Contains("Tabelas", Letras(janela.Topo));
        // A página de consulta não tem o que exportar.
        Assert.False(janela.BotaoExportar.IsVisible);
    });
}
