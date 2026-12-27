using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Simulador.App.Telas;

namespace Simulador.App.Testes;

/// <summary>O menu inteiro à vista nas duas menores telas, e os nomes a um clique quando ele é só de ícones.</summary>
public sealed class MenuTestes
{
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1024, 640)]
    public void Menu_inteiro_a_vista(double largura, double altura) => Palco.Abrir(largura, (vm, janela) =>
    {
        janela.Height = altura;
        Palco.Assentar();
        var rolagem = janela.RolagemDoMenu;
        Assert.True(rolagem.ScrollableHeight == 0, $"menu pede {rolagem.ExtentHeight} e tem {rolagem.ViewportHeight}");
        Assert.All(Palco.Dentro<ButtonBase>(janela.Itens), b =>
        {
            Assert.InRange(b.TransformToAncestor(rolagem).Transform(new Point(0, b.ActualHeight)).Y, 0, rolagem.ActualHeight + 0.5);
            Assert.True(b.ActualHeight >= 24);
        });
    });

    [Fact]
    public void Cartao_da_transicao_so_aparece_quando_cabe() => Palco.Abrir(1280, (_, janela) =>
    {
        janela.Height = 900;
        Palco.Assentar();
        Assert.True(janela.CartaoDoMenu.IsVisible);
        janela.Height = 640;
        Palco.Assentar();
        Assert.False(janela.CartaoDoMenu.IsVisible);
        janela.Height = 900;
        Palco.Assentar();
        Assert.True(janela.CartaoDoMenu.IsVisible);
    });

    [Fact]
    public void Menu_estreito_abre_com_nomes_por_cima_sem_mexer_na_pagina() => Palco.Abrir(1024, (vm, janela) =>
    {
        var antes = Palco.Onde(janela.Conteudo, janela);
        Assert.Equal("Abrir o menu", AutomationProperties.GetName(janela.BotaoDoMenu));
        Abrir(janela);
        Assert.Equal(216, janela.Lateral.ActualWidth);
        Assert.Equal(antes, Palco.Onde(janela.Conteudo, janela));
        var nomes = Palco.Dentro<TextBlock>(janela.Itens).Where(t => t.IsVisible).Select(t => t.Text).ToHashSet();
        Assert.All(vm.Menu, i => Assert.Contains(i.Nome, nomes));
    });

    [Fact]
    public void Escolher_uma_pagina_fecha_o_menu() => Palco.Abrir(1024, (vm, janela) =>
    {
        Abrir(janela);
        var tabelas = Palco.Dentro<ButtonBase>(janela.Itens).Single(b => AutomationProperties.GetName(b) == "Tabelas");
        tabelas.RaiseEvent(new(ButtonBase.ClickEvent));
        Palco.Assentar();
        Assert.Equal((Pagina.Tabelas, false, 52d), (vm.Pagina, vm.MenuAberto, janela.Lateral.ActualWidth));
    });

    [Fact]
    public void Esc_e_alargar_a_janela_fecham_o_menu() => Palco.Abrir(1024, (vm, janela) =>
    {
        Abrir(janela);
        Palco.Teclar(janela.Itens, Key.Escape);
        Assert.False(vm.MenuAberto);
        Abrir(janela);
        janela.Width = 1280;
        Palco.Assentar();
        Assert.Equal((false, Visibility.Collapsed), (vm.MenuAberto, janela.BotaoDoMenu.Visibility));
    });

    private static void Abrir(JanelaPrincipal janela)
    {
        janela.BotaoDoMenu.RaiseEvent(new(ButtonBase.ClickEvent));
        Palco.Assentar();
    }
}
