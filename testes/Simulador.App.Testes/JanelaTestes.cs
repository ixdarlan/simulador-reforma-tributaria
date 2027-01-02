using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Simulador.App.Base;
using Simulador.App.Controles;
using Simulador.App.Paginas;
using Simulador.App.Telas;
using Simulador.Relatorio;

namespace Simulador.App.Testes;

/// <summary>A janela de verdade, aberta longe da tela: o menu, a troca de página e as larguras.</summary>
public sealed class JanelaTestes
{
    private static void Ir(JanelaVM vm, Pagina pagina)
    {
        vm.Ir(pagina);
        Palco.Assentar();
    }

    private static List<string> Letras(DependencyObject onde) => [.. Palco.Dentro<TextBlock>(onde).Where(t => t.IsVisible).Select(t => t.Text)];

    /// <summary>Sem o desenho da página, o WPF escreveria o nome da classe no lugar dela.</summary>
    [Fact]
    public void Menu_so_tem_pagina_que_existe() => Palco.Abrir(1280, (vm, janela) =>
    {
        // Importar abre pelo menu do alto, pelo Ctrl+I e soltando o arquivo. Nota fiscal, pelo menu do alto e soltando o XML. Clientes e fornecedores, pelo Importar.
        Assert.Equal(Enum.GetValues<Pagina>().Where(p => p is not (Pagina.Importar or Pagina.Nota or Pagina.Carteira or Pagina.RaioX or Pagina.Precos)), vm.Menu.Select(i => i.Pagina).Order());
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
    public void Periodo_continua_ao_trocar_de_pagina() => Palco.Abrir(1280, (vm, janela) =>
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
    public void Janela_estreita_mostra_so_icones(double largura, double menu, bool comNome) => Palco.Abrir(largura, (vm, janela) =>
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
    public void Hipoteses_ficam_no_lugar_da_entrada(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        var entrada = Palco.Dentro<EntradaDaVenda>(janela.Conteudo).Single();
        var conta = Palco.Dentro<ResultadoDaVenda>(janela.Conteudo).Single();
        Rect Onde(FrameworkElement e) => Palco.Onde(e, janela);
        var (antes, lugar) = (Onde(conta), Onde(entrada));
        Ir(vm, Pagina.Hipoteses);
        Assert.False(entrada.IsVisible);
        Assert.Equal((antes, lugar), (Onde(conta), Onde(janela.Hipoteses)));
        Ir(vm, Pagina.Hipoteses);
        Assert.Equal((true, false), (entrada.IsVisible, janela.Hipoteses.IsVisible));
        Assert.Equal((antes, lugar), (Onde(conta), Onde(entrada)));
    });

    /// <summary>O defeito que motivou a coluna: a pessoa trocava a hipótese e não via o efeito.</summary>
    [Theory]
    [InlineData(1024)]
    [InlineData(1280)]
    [InlineData(1600)]
    public void Trocar_hipotese_muda_a_frase_sem_fechar_a_coluna(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        vm.Venda.Periodo = "2033";
        Ir(vm, Pagina.Hipoteses);
        var resposta = Palco.Dentro<ResultadoDaVenda>(janela.Conteudo).Single().Resposta;
        Assert.Contains("951,85", resposta.Text);
        Palco.Dentro<RadioButton>(janela.Hipoteses).Single(r => r.Content is string texto && texto.StartsWith("26,5%", StringComparison.Ordinal)).IsChecked = true;
        vm.Venda.Calcular();
        Palco.Assentar();
        Assert.True(janela.Hipoteses.IsVisible && resposta.IsVisible);
        Assert.Contains("941,36", resposta.Text);
        Assert.Equal("Hipóteses trocadas: alíquota de 2029 a 2033: 26,5%.", vm.Venda.Complemento);
        Assert.Equal(1, vm.Menu.Single(i => i.Pagina == Pagina.Hipoteses).Contagem);
    });

    /// <summary>Em 1024, "27,91%, a estimativa do Comitê Gestor" terminava em "Comitê".</summary>
    [Theory]
    [InlineData(1024)]
    [InlineData(1280)]
    public void Texto_das_hipoteses_aparece_inteiro(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        vm.Venda.Hipoteses.Outra = true;
        Ir(vm, Pagina.Hipoteses);
        var limite = Palco.Onde(janela.Hipoteses, janela).Right - 12;
        var textos = Palco.Dentro<TextBlock>(janela.Hipoteses).Where(t => t.IsVisible).ToList();
        Assert.Contains(textos, t => t.Text == "27,91%, a estimativa do Comitê Gestor");
        Assert.All(textos, t => Assert.True(Palco.Onde(t, janela).Right <= limite, $"\"{t.Text}\" passa da coluna"));
    });

    [Fact]
    public void Menu_marca_um_lugar_so() => Palco.Abrir(1280, (vm, janela) =>
    {
        string Marcado() => Assert.Single(vm.Menu, i => i.Aberta).Nome;
        Assert.Equal("Uma venda", Marcado());
        Ir(vm, Pagina.Hipoteses);
        Assert.Equal("Hipóteses", Marcado());
        // O nome da página de baixo volta para ela.
        Ir(vm, Pagina.UmaVenda);
        Assert.Equal(("Uma venda", false), (Marcado(), janela.Hipoteses.IsVisible));
        Ir(vm, Pagina.Tabelas);
        Assert.Equal("Tabelas", Marcado());
        // Nas tabelas nada muda com a hipótese: a conta volta junto.
        Ir(vm, Pagina.Hipoteses);
        Assert.Equal(("Hipóteses", Pagina.UmaVenda), (Marcado(), vm.Pagina));
        Ir(vm, Pagina.Tabelas);
        Assert.Equal(("Tabelas", false), (Marcado(), janela.Hipoteses.IsVisible));
    });

    [Fact]
    public void Fechar_as_hipoteses_devolve_o_foco() => Palco.Abrir(1280, (vm, janela) =>
    {
        var valor = Palco.Dentro<EntradaDaVenda>(janela.Conteudo).Single().CampoValor;
        valor.Focus();
        Ir(vm, Pagina.Hipoteses);
        Assert.Same(janela.Hipoteses.Voltar, FocusManager.GetFocusedElement(janela));
        janela.Hipoteses.Voltar.RaiseEvent(new(ButtonBase.ClickEvent));
        Palco.Assentar();
        Assert.False(janela.Hipoteses.IsVisible);
        Assert.Same(valor, FocusManager.GetFocusedElement(janela));
    });

    [Fact]
    public void Coluna_so_entra_andando_com_as_animacoes_ligadas() => Palco.Rodar(() =>
    {
        var coluna = new Border();
        Movimento.Entrar(coluna);
        Assert.Equal(SystemParameters.ClientAreaAnimation, coluna.HasAnimatedProperties);
        Movimento.Parado = true;
        coluna = new();
        Movimento.Entrar(coluna);
        Movimento.Parado = false;
        Assert.False(coluna.HasAnimatedProperties);
    });

    /// <summary>No último período, "IBS em 2033" e "projeção para 2033" diriam o mesmo número duas vezes.</summary>
    [Fact]
    public void Cartao_da_transicao_nao_repete_o_ultimo_ano() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Venda.Periodo = "2031";
        Palco.Assentar();
        Assert.Equal(("IBS em 2031 (projeção)", "5,61%", "projeção para 2033", "18,7%"), Cartao(vm));
        Assert.Contains("projeção para 2033", Letras(janela.Lateral));
        vm.Venda.Periodo = "2033";
        Palco.Assentar();
        Assert.Equal(("IBS em 2033 (projeção)", "18,7%", "cobrado por inteiro", ""), Cartao(vm));
        Assert.Contains("cobrado por inteiro", Letras(janela.Lateral));
        static (string, string, string, string) Cartao(JanelaVM vm) => (vm.Venda.Transicao.Titulo, vm.Venda.Transicao.Valor, vm.Venda.Transicao.Destino, vm.Venda.Transicao.Fim);
    });

    [Fact]
    public void Topo_diz_onde_a_pessoa_esta() => Palco.Abrir(1280, (vm, janela) =>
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
