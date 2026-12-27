using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Simulador.App.Controles;
using Simulador.App.Paginas;
using Simulador.App.Telas;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.App.Testes;

/// <summary>O formulário da venda, na janela de verdade.</summary>
public sealed class EntradaTestes
{
    internal static EntradaDaVenda Entrada(JanelaPrincipal janela) => Palco.Dentro<EntradaDaVenda>(janela.Conteudo).Single();

    private static Campo Linha(JanelaPrincipal janela, string nome) => Palco.Dentro<Campo>(janela.Conteudo).Single(c => c.Nome == nome && c.IsVisible);

    private static string Letras(DependencyObject onde) => string.Join(" | ", Palco.Dentro<TextBlock>(onde).Where(t => t.IsVisible).Select(t => t.Text));

    [Fact]
    public void Formulario_cabe_sem_rolar() => Palco.Abrir(1280, (_, janela) =>
        Assert.Equal(0, Entrada(janela).RolagemDoFormulario.ScrollableHeight));

    // No Simples saem os impostos de hoje e entram o anexo, as receitas e, na bebida, a revenda.
    [Theory]
    [InlineData("10063021", false)]
    [InlineData("22021000", true)]
    public void Formulario_do_Simples_cabe_sem_rolar_e_so_a_bebida_pergunta_a_revenda(string ncm, bool pergunta) => Palco.Abrir(1280, (vm, janela) =>
    {
        var f = vm.Venda.Formulario;
        f.TextoDaBusca = ncm;
        f.Produto = f.Achados[0];
        f.Vendedor = RegimeVendedor.SimplesNacional;
        Palco.Assentar();

        Assert.Equal(pergunta, f.VerRevendaNoSimples);
        Assert.Equal(0, Entrada(janela).RolagemDoFormulario.ScrollableHeight);
    });

    [Fact]
    public void No_Simples_o_produto_que_pede_confirmacao_pergunta_se_e_da_lista() => Palco.Abrir(1280, (vm, _) =>
    {
        var f = vm.Venda.Formulario;
        f.TextoDaBusca = "40169990";
        f.Produto = f.Achados[0];
        f.Vendedor = RegimeVendedor.SimplesNacional;
        vm.Venda.EmDia();
        Assert.Equal((true, EscolhaDaLista.NaoSei), (f.VerNaListaNoSimples, f.NaListaEscolhida));

        f.NaListaEscolhida = EscolhaDaLista.Sim;
        vm.Venda.EmDia();
        Assert.Equal("autopecasOutras", vm.Venda.Operacao!.Hoje.RegraDoPisCofins);

        f.NaListaEscolhida = EscolhaDaLista.Nao;
        vm.Venda.EmDia();
        Assert.Equal("manual", vm.Venda.Operacao!.Hoje.RegraDoPisCofins);
    });

    [Fact]
    public void No_Simples_o_fabricante_de_autopeca_diz_o_que_o_comprador_faz() => Palco.Abrir(1280, (vm, _) =>
    {
        var f = vm.Venda.Formulario;
        f.TextoDaBusca = "70071100";
        f.Produto = f.Achados[0];
        f.Vendedor = RegimeVendedor.SimplesNacional;
        f.Papel = PapelDoVendedor.Fabrica;
        f.Comprador = TipoComprador.LucroReal;
        f.CompradorRevende = true;
        Assert.True(f.VerAtividadeNoSimples);

        f.AtividadeEscolhida = EscolhaDaAtividade.Fabricante;
        vm.Venda.EmDia();

        Assert.Equal(AtividadeDoComprador.Fabricante, vm.Venda.Operacao!.AtividadeDoComprador);
    });

    [Fact]
    public void Os_nomes_do_relatorio_ficam_recolhidos_ate_serem_pedidos() => Palco.Abrir(1280, (vm, janela) =>
    {
        var entrada = Entrada(janela);
        var aoAbrir = entrada.CampoCliente.IsVisible;

        entrada.BotaoIdentificar.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Palco.Assentar();
        entrada.CampoCliente.Text = "Padaria Exemplo";
        Palco.Assentar();

        Assert.False(aoAbrir);
        Assert.True(entrada.CampoCliente.IsVisible && entrada.CampoResponsavel.IsVisible);
        Assert.Equal("Padaria Exemplo", vm.Venda.Relatorio.Cliente);
    });

    [Fact]
    public void No_Simples_a_tela_avisa_quando_o_PDF_vai_identificar_o_cliente() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Venda.Formulario.Vendedor = RegimeVendedor.SimplesNacional;
        vm.Venda.EmDia();
        Palco.Assentar();
        var tela = Palco.Dentro<ResultadoDaVenda>(janela.Conteudo).Single();
        var semCliente = tela.AvisoDaConta.IsVisible;

        vm.Venda.Relatorio.Cliente = "Padaria Exemplo";
        Palco.Assentar();

        Assert.False(semCliente);
        Assert.True(tela.AvisoDaConta.IsVisible);
    });

    [Fact]
    public void As_compras_so_aparecem_em_Comparar() => Palco.Abrir(1280, (vm, janela) =>
    {
        // Arrange
        bool Aparecem() => Palco.Dentro<Campo>(Entrada(janela)).Any(c => c.Nome == "Compras" && c.IsVisible);
        var naVenda = Aparecem();

        // Act
        vm.IrAPagina(Pagina.Comparar);
        Palco.Assentar();

        // Assert
        Assert.Equal((false, true), (naVenda, Aparecem()));
    });

    [Theory]
    [InlineData(1024)]
    [InlineData(1280)]
    public void Achados_flutuam_sem_empurrar_os_campos(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        List<Rect> Campos() => [.. Palco.Dentro<Campo>(janela.Conteudo).Select(c => Palco.Onde(c, janela))];
        var (antes, entrada) = (Campos(), Entrada(janela));
        Assert.False(entrada.Flutua.IsVisible);
        vm.Venda.Formulario.TextoDaBusca = "arroz";
        Palco.Assentar();
        Assert.Equal(antes, Campos());

        // Logo abaixo do campo, por cima de tudo e inteira dentro da janela.
        var (lista, busca) = (Palco.Onde(entrada.Achados, janela), Palco.Onde(entrada.Busca, janela));
        Assert.True(entrada.Achados.IsVisible);
        Assert.InRange(lista.Top - busca.Bottom, 0, 12);
        Assert.True(new Rect(janela.RenderSize).Contains(lista));
        foreach (var ponto in new[] { new Point(lista.Left + 20, lista.Top + 20), new Point(lista.Right - 20, lista.Bottom - 20) })
        {
            Assert.True(entrada.Achados.IsAncestorOf((DependencyObject)janela.InputHitTest(ponto)));
        }
    });

    /// <summary>A lista aberta taparia os campos de baixo de quem já foi para outro lugar.</summary>
    [Fact]
    public void Achados_somem_quando_a_pessoa_sai_da_busca() => Palco.Abrir(1280, (vm, janela) =>
    {
        var f = vm.Venda.Formulario;
        f.TextoDaBusca = "arroz";
        f.BuscaAberta = false;
        Palco.Assentar();
        Assert.Equal((false, "arroz"), (Entrada(janela).Flutua.IsVisible, f.TextoDaBusca));
        f.TextoDaBusca = "arroz b";
        Palco.Assentar();
        Assert.True(Entrada(janela).Achados.IsVisible);
    });

    /// <summary>Ao trocar de página, o formulário sai da janela antes de o campo da busca perder o foco.</summary>
    [Fact]
    public void Trocar_de_pagina_com_o_foco_na_busca_nao_derruba() => Palco.Abrir(1280, (vm, janela) =>
    {
        var busca = Entrada(janela).Busca;
        vm.Ir(Pagina.Tabelas);
        Palco.Assentar();
        busca.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, busca, janela) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
    });

    [Fact]
    public void Busca_sem_achado_diz_o_que_fazer() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Venda.Formulario.TextoDaBusca = "xyzw";
        Palco.Assentar();
        Assert.Contains("Não achei \"xyzw\". Tente o código NCM que está na nota de compra.", Letras(Entrada(janela)));
    });

    /// <summary>O maior nome da base tem mais de mil letras.</summary>
    [Fact]
    public void Produto_de_nome_longo_fica_em_uma_linha() => Palco.Abrir(1280, (vm, janela) =>
    {
        var f = vm.Venda.Formulario;
        double Escolher(ProdutoEncontrado p)
        {
            f.Produto = p;
            Palco.Assentar();
            return Linha(janela, "Produto").ActualHeight;
        }
        ProdutoEncontrado Achar(string texto)
        {
            f.TextoDaBusca = texto;
            return f.Achados[0];
        }
        var curto = Escolher(Achar("arroz"));
        Assert.Contains("NCM 1006", Letras(Entrada(janela)));
        var maior = Achar("arroz") with { Nome = string.Join(" ", Enumerable.Repeat("partes de máquinas", 60)) };
        Assert.Equal(curto, Escolher(maior));
        Assert.Contains(maior.Nome, $"{Entrada(janela).Busca.ToolTip}");
        Assert.Contains(maior.Nome, AutomationProperties.GetName(Entrada(janela).Busca));
    });

    /// <summary>"Sofá" é nome do programa. O que vale para a lei é o texto da tabela, e ele fica na dica.</summary>
    [Fact]
    public void Dica_traz_o_texto_da_tabela() => Palco.Abrir(1280, (vm, janela) =>
    {
        const string texto = "Sofá e poltrona de madeira, estofados\nNCM 9401.61.00: assentos";
        var f = vm.Venda.Formulario;
        f.TextoDaBusca = "sofá";
        Palco.Assentar();
        var linha = Palco.Dentro<ListBoxItem>(Entrada(janela).Achados).First();
        Assert.StartsWith(texto, Palco.Dentro<StackPanel>(linha).Select(p => p.ToolTip).OfType<string>().Single(), StringComparison.OrdinalIgnoreCase);

        f.Produto = f.Achados[0];
        Palco.Assentar();
        Assert.StartsWith(texto, $"{Entrada(janela).Busca.ToolTip}", StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Produto: Sofá e poltrona de madeira, estofados", AutomationProperties.GetName(Entrada(janela).Busca));
    });

    [Fact]
    public void Erro_marca_so_o_campo_errado() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Venda.Formulario.Fcp = "abc";
        vm.Venda.Calcular();
        Palco.Assentar();
        Assert.Equal((FormularioVM.NaoEntendi, ""), (Linha(janela, "FCP").Erro, Linha(janela, "ICMS").Erro));
        var caixa = Palco.Dentro<TextBox>(Linha(janela, "FCP")).Single();
        Assert.Equal((true, FormularioVM.NaoEntendi), (Campo.GetComErro(caixa), AutomationProperties.GetHelpText(caixa)));
        Assert.Contains(FormularioVM.NaoEntendi, Letras(Linha(janela, "FCP")));
    });

    [Fact]
    public void Tirar_o_frete_e_os_outros_zera_e_recolhe() => Palco.Abrir(1280, (vm, janela) =>
    {
        var f = vm.Venda.Formulario;
        var antes = vm.Venda.ParaSalvar();
        f.Detalhes = true;
        (f.Frete, f.Desconto) = ("100,00", "abc");
        vm.Venda.Calcular();
        Palco.Assentar();
        Assert.True(Linha(janela, "Frete").IsVisible);
        f.TirarDetalhes();
        vm.Venda.Calcular();
        Palco.Assentar();
        Assert.DoesNotContain(Palco.Dentro<Campo>(janela.Conteudo), c => c.Nome == "Frete" && c.IsVisible);
        Assert.Equal((false, antes), (vm.Venda.Desatualizado, vm.Venda.ParaSalvar()));
    });

    /// <summary>Cada caixa do formulário tem nome próprio para o leitor de tela, mesmo quando a linha tem duas.</summary>
    [Fact]
    public void Toda_caixa_tem_nome() => Palco.Abrir(1280, (vm, janela) =>
    {
        foreach (var arrumar in Situacoes(vm.Venda.Formulario))
        {
            arrumar();
            Palco.Assentar();
            var nomes = Palco.Dentro<Control>(Entrada(janela)).Where(c => c is TextBox or ComboBox or CheckBox or RadioButton && c.IsVisible).Select(AutomationProperties.GetName).ToList();
            Assert.DoesNotContain("", nomes);
            Assert.Equal(nomes.Distinct(), nomes);
        }
    });

    /// <summary>Só os nomes das duas receitas do Simples precisam de duas linhas.</summary>
    [Fact]
    public void Nome_e_dica_dos_campos_cabem_na_janela_estreita() => Palco.Abrir(1024, (vm, janela) =>
    {
        foreach (var arrumar in Situacoes(vm.Venda.Formulario))
        {
            arrumar();
            Palco.Assentar();
            foreach (var linha in Palco.Dentro<Campo>(Entrada(janela)).Where(c => c.IsVisible && c.Nota.Length == 0 && !c.Nome.StartsWith("Receita", StringComparison.Ordinal)))
            {
                Assert.True(linha.ActualHeight <= 30, $"{linha.Nome}: {linha.ActualHeight}");
            }
            Assert.All(Palco.Dentro<TextBlock>(Entrada(janela)).Where(t => t.Name == "dica" && t.IsVisible), Palco.Cabe);
        }
    });

    /// <summary>Na janela estreita, o que está escolhido aparece inteiro.</summary>
    [Fact]
    public void Opcao_escolhida_cabe_na_caixa_fechada() => Palco.Abrir(1024, (vm, janela) =>
    {
        foreach (var arrumar in Situacoes(vm.Venda.Formulario))
        {
            arrumar();
            Palco.Assentar();
            foreach (var caixa in Palco.Dentro<ComboBox>(Entrada(janela)).Where(c => c.IsVisible && c.Name != "Tributacao"))
            {
                var espaco = Palco.Dentro<ContentPresenter>(caixa).First(p => p.Content == caixa.SelectionBoxItem).ActualWidth;
                Assert.All(caixa.Items.Cast<object>(), opcao => Palco.Cabe($"{opcao}", caixa.FontFamily, caixa.FontSize, espaco));
            }
        }
    });

    [Fact]
    public void Toda_escolha_do_motor_tem_opcao_no_formulario()
    {
        Assert.Equal(Enum.GetValues<TipoComprador>(), FormularioVM.Compradores.Select(o => o.Valor));
        Assert.Equal(Enum.GetValues<PisCofinsHoje>().Order(), FormularioVM.OpcoesDePisCofins.Select(o => o.Valor).Order());
    }

    // As formas que o formulário toma, uma depois da outra.
    private static Action[] Situacoes(FormularioVM f) =>
    [
        () => f.Detalhes = true,
        () => (f.Papel, f.PisCofins, f.Destino) = (PapelDoVendedor.Fabrica, PisCofinsHoje.Informado, "BA"),
        () => f.Comprador = TipoComprador.LucroReal,
        () => f.Vendedor = RegimeVendedor.SimplesNacional,
        () => f.Servico = true,
        () => f.Vendedor = RegimeVendedor.LucroPresumido,
        () => f.PagaIcms = true,
    ];
}
