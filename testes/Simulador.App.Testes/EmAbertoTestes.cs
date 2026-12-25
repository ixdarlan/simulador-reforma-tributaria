using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Simulador.App.Controles;
using Simulador.App.Paginas;
using Simulador.App.Telas;

namespace Simulador.App.Testes;

/// <summary>O que a lei ainda não resolveu: na aba da venda e na página própria.</summary>
public sealed class EmAbertoTestes
{
    private static Aviso Aviso(JanelaPrincipal janela) => Palco.Dentro<Aviso>(janela.Conteudo).Single(a => a.IsVisible);

    private static Button Trocar(JanelaPrincipal janela) => Palco.Dentro<Button>(Aviso(janela)).Single();

    [Fact]
    public void Aviso_mostra_o_ponto_de_maior_efeito() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Venda.Aba = Aba.EmAberto;
        Palco.Assentar();
        Assert.Equal("CBS e IBS na base do ICMS estão em disputa", Aviso(janela).Titulo);
        Assert.EndsWith("Se ficarem fora, o preço de março de 2027 cai R$ 17,15.", Aviso(janela).Texto);

        // Em 2033, o que mais pesa é o tamanho da alíquota.
        vm.Venda.Periodo = "2033";
        Palco.Assentar();
        Assert.Equal("A alíquota de 2029 a 2033 não foi fixada", Aviso(janela).Titulo);
    });

    [Theory]
    [InlineData(Pagina.UmaVenda)]
    [InlineData(Pagina.EmAberto)]
    public void Trocar_muda_a_conta_e_devolve_o_foco(Pagina pagina) => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Ir(pagina);
        vm.Venda.Aba = Aba.EmAberto;
        Palco.Assentar();
        Trocar(janela).Focus();
        Trocar(janela).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Palco.Assentar();
        Assert.Contains("985,63", vm.Venda.Resposta);
        Assert.EndsWith("Se entrarem, o preço de março de 2027 sobe R$ 17,15.", Aviso(janela).Texto);
        Assert.Same(Trocar(janela), FocusManager.GetFocusedElement(janela));
    });

    /// <summary>A lista é refeita com a conta. Quem usa o teclado continua no ponto que acabou de trocar.</summary>
    [Fact]
    public void Foco_segue_o_ponto_trocado_na_lista() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Venda.Aba = Aba.EmAberto;
        Palco.Assentar();
        Button DoInicio() => Palco.Dentro<Button>(janela.Conteudo).Single(b => Equals(b.Tag, "A1"));
        var antes = DoInicio();
        antes.Focus();
        antes.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Palco.Assentar();
        Assert.True(vm.Venda.Hipoteses.EmJaneiro);
        Assert.NotSame(antes, DoInicio());
        Assert.Same(DoInicio(), FocusManager.GetFocusedElement(janela));
    });

    [Theory]
    [InlineData(1024)]
    [InlineData(1280)]
    public void Pagina_tem_todos_os_pontos(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        vm.Ir(Pagina.EmAberto);
        Palco.Assentar();
        var pagina = Palco.Dentro<PaginaDosPontos>(janela.Conteudo).Single();
        List<string> Letras() => [.. Palco.Dentro<TextBlock>(pagina).Where(t => t.IsVisible).Select(t => t.Text)];
        Assert.Equal((3, 31), (vm.Venda.Abertos.Count, vm.Pontos.Outros.Count));
        Assert.Contains("Mexem nesta venda", Letras());
        Assert.Contains("Os outros 31", Letras());
        Assert.All(vm.Pontos.Outros, p => Assert.All([p.Duvida, p.EnquantoIsso, p.Decide], t => Assert.Contains(t, Letras())));
        Assert.Equal("Em aberto", vm.Titulo);
        Assert.False(janela.BotaoExportar.IsVisible);
        foreach (var texto in Palco.Dentro<TextBlock>(pagina).Where(t => t.IsVisible))
        {
            Assert.True(Palco.Onde(texto, janela).Right <= Palco.Onde(pagina, janela).Right, texto.Text);
        }
    });

    [Fact]
    public void Menu_conta_os_pontos_que_mexem_na_venda() => Palco.Abrir(1280, (vm, janela) =>
    {
        var item = vm.Menu.Single(i => i.Pagina == Pagina.EmAberto);
        Assert.Equal((3, "3 mexem nesta venda"), (item.Contagem, item.Detalhe));
        vm.Venda.Formulario.Vendedor = Simulador.Motor.RegimeVendedor.SimplesNacional;
        vm.Venda.Calcular();
        Assert.Equal((0, ""), (item.Contagem, item.Detalhe));
        vm.Ir(Pagina.EmAberto);
        Palco.Assentar();
        Assert.Contains("Nenhum ponto em aberto muda o preço desta venda.", Palco.Dentro<TextBlock>(janela.Conteudo).Where(t => t.IsVisible).Select(t => t.Text));
        Assert.DoesNotContain(Palco.Dentro<Aviso>(janela.Conteudo), a => a.IsVisible);
    });

    [Fact]
    public void Hipoteses_abrem_ao_lado_da_pagina() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Ir(Pagina.EmAberto);
        vm.Ir(Pagina.Hipoteses);
        Palco.Assentar();
        Assert.Equal((Pagina.EmAberto, true), (vm.Pagina, janela.Hipoteses.IsVisible));
        Assert.True(Palco.Onde(janela.Hipoteses, janela).Right <= Palco.Onde(janela.Conteudo, janela).Left);
    });
}
