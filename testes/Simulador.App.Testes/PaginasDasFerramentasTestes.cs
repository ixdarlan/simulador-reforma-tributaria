using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Simulador.App.Base;
using Simulador.App.Controles;
using Simulador.App.Paginas;
using Simulador.App.Telas;
using Simulador.Motor;

namespace Simulador.App.Testes;

/// <summary>As quatro ferramentas na janela de verdade.</summary>
public sealed class PaginasDasFerramentasTestes
{
    public static TheoryData<Pagina> Todas => [Pagina.Comparar, Pagina.Preco, Pagina.Fornecedores, Pagina.Simples];

    private static T Ir<T>(JanelaVM vm, Pagina pagina)
        where T : FerramentaVM
    {
        vm.Ir(pagina);
        Palco.Assentar();
        return (T)vm.Ferramenta!;
    }

    private static ResultadoDaFerramenta Resultado(JanelaPrincipal janela) => Palco.Dentro<ResultadoDaFerramenta>(janela.Conteudo).Single();

    private static CompararVM ComB(JanelaVM vm)
    {
        var comparar = Ir<CompararVM>(vm, Pagina.Comparar);
        comparar.Formulario.Vendedor = RegimeVendedor.LucroPresumido;
        comparar.EmDia();
        Palco.Assentar();
        return comparar;
    }

    private static PastaDoPrograma Pasta(out string caminho)
    {
        caminho = Directory.CreateTempSubdirectory("simulador-").FullName;
        return new(Path.Combine(caminho, "programa"));
    }

    [Theory]
    [MemberData(nameof(Todas))]
    public void Pagina_mostra_a_resposta_e_nao_muda_a_venda(Pagina pagina) => Palco.Abrir(1280, (vm, janela) =>
    {
        var antes = vm.Venda.ParaSalvar();
        var ferramenta = Ir<FerramentaVM>(vm, pagina);
        var resultado = Resultado(janela);
        Assert.Equal(ferramenta.Resposta, resultado.Resposta.Text);
        Assert.NotEmpty(resultado.Resposta.Text);
        Assert.True(resultado.Partes.IsVisible);
        vm.Ir(Pagina.UmaVenda);
        Palco.Assentar();
        vm.Venda.Calcular();
        Assert.Equal((antes, false), (vm.Venda.ParaSalvar(), vm.Arquivo.TemMudancas));
    });

    [Theory]
    [MemberData(nameof(Todas))]
    public void Numero_da_tabela_abre_a_conta_e_o_Esc_volta(Pagina pagina) => Palco.Abrir(1600, (vm, janela) =>
    {
        var ferramenta = Ir<FerramentaVM>(vm, pagina);
        var tabela = Palco.Dentro<TabelaNaTela>(Resultado(janela)).Single();
        var numero = Palco.Dentro<Button>(tabela).Last();
        numero.Focus();
        numero.RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Palco.Assentar();
        Assert.Equal(AbaDaFerramenta.Conta, ferramenta.Aba);
        var linha = Assert.IsType<ListBoxItem>(FocusManager.GetFocusedElement(janela));
        Assert.Equal(ferramenta.LinhaDaConta, ((LinhaNaTela)linha.DataContext).Id);
        Palco.Teclar(linha, Key.Escape);
        Palco.Assentar();
        Assert.Equal(AbaDaFerramenta.Tabela, ferramenta.Aba);
        Assert.Same(tabela.Parada, FocusManager.GetFocusedElement(janela));
    });

    [Fact]
    public void Periodo_e_o_mesmo_na_venda_e_nas_ferramentas() => Palco.Abrir(1280, (vm, _) =>
    {
        vm.Venda.Periodo = "2031";
        var preco = Ir<PrecoParaSobrarVM>(vm, Pagina.Preco);
        Assert.Equal("2031", preco.Periodo);
        preco.Periodo = "2033";
        Assert.Equal("2033", vm.Venda.Periodo);
        Assert.Equal("2033", Ir<CompararVM>(vm, Pagina.Comparar).Periodo);
        vm.IrAoPeriodo("2029");
        Assert.Equal((Pagina.Comparar, "2029", "2029"), (vm.Pagina, vm.Comparar.Periodo, vm.Venda.Periodo));
    });

    /// <summary>O Simples não tem 2026. Passar por lá não pode mexer no período da venda.</summary>
    [Fact]
    public void Visitar_uma_ferramenta_nao_troca_o_periodo_da_venda() => Palco.Abrir(1280, (vm, _) =>
    {
        vm.Venda.Periodo = "2026";
        Assert.Equal("2027-03", Ir<SimplesVM>(vm, Pagina.Simples).Periodo);
        Assert.Equal("2026", vm.Venda.Periodo);
    });

    [Fact]
    public void Hipotese_trocada_ao_lado_muda_a_conta_da_ferramenta() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Venda.Periodo = "2033";
        var preco = Ir<PrecoParaSobrarVM>(vm, Pagina.Preco);
        var antes = preco.Resposta;
        vm.Ir(Pagina.Hipoteses);
        Palco.Assentar();
        Assert.True(janela.Hipoteses.IsVisible && Resultado(janela).IsVisible);
        Assert.DoesNotContain(Palco.Dentro<EntradaDaVenda>(janela.Conteudo), e => e.IsVisible);
        vm.Hipoteses.Teto = true;
        vm.Venda.EmDia();
        Palco.Assentar();
        Assert.NotEqual(antes, preco.Resposta);
        Assert.Equal(preco.Resposta, Resultado(janela).Resposta.Text);
    });

    [Fact]
    public void Em_Comparar_a_coluna_e_a_de_B_e_nao_pergunta_o_inicio() => Palco.Abrir(1280, (vm, janela) =>
    {
        var comparar = Ir<CompararVM>(vm, Pagina.Comparar);
        vm.Ir(Pagina.Hipoteses);
        Palco.Assentar();
        var textos = Palco.Dentro<TextBlock>(janela.Hipoteses).Where(t => t.IsVisible).Select(t => t.Text).ToList();
        Assert.Contains("Hipóteses de B", textos);
        Assert.DoesNotContain("Início da cobrança", textos);
        Assert.DoesNotContain("Março de 2027, como no acordo do STF", textos);
        Assert.DoesNotContain(vm.IrPara.Buscar("início da cobrança"), d => d.Grupo == "Hipóteses");
        Palco.Dentro<RadioButton>(janela.Hipoteses).Single(r => r.Content is string t && t.StartsWith("26,5%", StringComparison.Ordinal)).IsChecked = true;
        comparar.EmDia();
        Assert.Equal((1, 0), (comparar.Mudancas.Count, vm.Venda.Hipoteses.Trocadas));
        Assert.Equal(1, vm.Menu.Single(i => i.Pagina == Pagina.Hipoteses).Contagem);
        vm.Ir(Pagina.Preco);
        Assert.False(comparar.Hipoteses.Aberta || vm.Venda.Hipoteses.Aberta);
    });

    [Fact]
    public void Abrir_como_venda_leva_o_preco_e_volta_a_pagina() => Palco.Abrir(1280, (vm, janela) =>
    {
        var preco = Ir<PrecoParaSobrarVM>(vm, Pagina.Preco);
        preco.Formulario.Valor = "800,00";
        Palco.Assentar();
        Resultado(janela).Acao.RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Palco.Assentar();
        Assert.Equal((Pagina.UmaVenda, 1075.06m, true), (vm.Pagina, vm.Venda.Caso.Operacao.Valor, vm.PodeDesfazer));
        Ir<PrecoParaSobrarVM>(vm, Pagina.Preco);
        Assert.Equal("800,00", preco.Formulario.Valor);
        vm.Ir(Pagina.UmaVenda);
        vm.Arquivo.Desfazer();
        Assert.Equal(1000m, vm.Venda.Caso.Operacao.Valor);
    });

    [Fact]
    public void Abrir_como_venda_com_campo_errado_fica_onde_esta() => Palco.Abrir(1280, (vm, janela) =>
    {
        var preco = Ir<PrecoParaSobrarVM>(vm, Pagina.Preco);
        preco.Formulario.Valor = "mil";
        vm.Agir();
        Palco.Assentar();
        Assert.Equal((Pagina.Preco, false), (vm.Pagina, Resultado(janela).Acao.IsVisible));
    });

    [Fact]
    public void Desfazer_nao_mexe_na_venda_que_nao_esta_na_tela() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Venda.Formulario.Valor = "2.000,00";
        vm.Venda.Calcular();
        Assert.True(vm.PodeDesfazer && janela.BotaoDesfazer.IsEnabled);
        Ir<PrecoParaSobrarVM>(vm, Pagina.Preco);
        Assert.False(vm.PodeDesfazer || janela.BotaoDesfazer.IsEnabled);
        Assert.False(ApplicationCommands.Undo.CanExecute(null, janela));
        Assert.DoesNotContain(vm.IrPara.Buscar("desfazer"), d => d.Titulo == "Desfazer");
        vm.Ir(Pagina.UmaVenda);
        Assert.True(vm.PodeDesfazer);
    });

    [Fact]
    public void Fornecedores_na_tela_acrescentam_e_tiram_propostas() => Palco.Abrir(1280, (vm, janela) =>
    {
        var compra = Ir<FornecedoresVM>(vm, Pagina.Fornecedores);
        var entrada = Palco.Dentro<EntradaDosFornecedores>(janela.Conteudo).Single();
        Button[] Tirar() => [.. Palco.Dentro<Button>(entrada.Lista).Where(b => b.IsVisible && (string)b.Content == "Tirar")];
        Assert.Empty(Tirar());
        for (var i = 0; i < 2; i++)
        {
            entrada.BotaoAdicionar.RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Palco.Assentar();
        }
        Assert.Equal((4, false), (compra.Propostas.Count, entrada.BotaoAdicionar.IsVisible));
        Assert.Equal("Proposta D: nome", AutomationProperties.GetName((TextBox)FocusManager.GetFocusedElement(janela)));
        Tirar()[3].RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Palco.Assentar();
        Assert.Equal((3, "Proposta C: nome"), (compra.Propostas.Count, AutomationProperties.GetName((TextBox)FocusManager.GetFocusedElement(janela))));
    });

    [Fact]
    public void A_conta_e_da_proposta_marcada() => Palco.Abrir(1280, (vm, janela) =>
    {
        var compra = Ir<FornecedoresVM>(vm, Pagina.Fornecedores);
        compra.Aba = AbaDaFerramenta.Conta;
        Palco.Assentar();
        var opcoes = Palco.Dentro<Segmento>(Resultado(janela)).First(s => AutomationProperties.GetName(s) == "De quem é a conta");
        var botoes = Palco.Dentro<RadioButton>(opcoes).ToList();
        Assert.Equal([true, false], botoes.Select(b => b.IsChecked == true));
        var antes = compra.ContaParaColar();
        botoes[1].IsChecked = true;
        Palco.Assentar();
        Assert.Equal([false, true], botoes.Select(b => b.IsChecked == true));
        Assert.NotEqual(antes, compra.ContaParaColar());
    });

    [Fact]
    public void O_que_muda_aparece_so_quando_ha_diferenca() => Palco.Abrir(1280, (vm, janela) =>
    {
        TabItem Aba() => Palco.Dentro<TabItem>(Resultado(janela)).Single(a => (string)a.Header == "O que muda");
        Ir<CompararVM>(vm, Pagina.Comparar);
        Assert.Contains("O que você vende em B", Palco.Dentro<TextBlock>(janela.Conteudo).Where(t => t.IsVisible).Select(t => t.Text));
        Assert.Equal(0, Palco.Dentro<ScrollViewer>(Resultado(janela)).Where(r => Palco.Dentro<TabelaNaTela>(r).Any()).Max(r => r.ScrollableWidth));
        Assert.False(Aba().IsVisible);
        var comparar = ComB(vm);
        Assert.Equal((true, "1"), (Aba().IsVisible, Segmento.GetContagem(Aba())));
        comparar.Aba = AbaDaFerramenta.Mudancas;
        Palco.Assentar();
        var textos = Palco.Dentro<TextBlock>(Resultado(janela).ListaDasMudancas).Select(ResultadoTestes.Escrito).ToList();
        Assert.Contains("A: Lucro Real", textos);
        Assert.Contains("B: Lucro Presumido", textos);
        vm.Agir();
        Palco.Assentar();
        Assert.Equal((false, AbaDaFerramenta.Tabela), (Aba().IsVisible, comparar.Aba));
    });

    [Fact]
    public void Comparacao_salva_abre_de_novo_com_as_duas_vendas()
    {
        var pasta = Pasta(out var lugar);
        var arquivo = Path.Combine(lugar, "Real ou Presumido.json");
        var resposta = "";
        Palco.Abrir(1280, (vm, _) =>
        {
            vm.Venda.Formulario.Valor = "2.000,00";
            vm.Venda.Calcular();
            var comparar = ComB(vm);
            Assert.Equal("Alterações não salvas", vm.Situacao);
            Assert.True(vm.Arquivo.Salvar(comparar, arquivo));
            resposta = comparar.Resposta;
            Assert.Equal(("", "Salvar em Real ou Presumido.json (Ctrl+S)", "Salvo em Real ou Presumido.json."), (vm.Situacao, vm.DicaDeSalvar, vm.Arquivo.Recado));
            // A venda A não foi salva em arquivo dela.
            Assert.Equal((true, (string?)null), (vm.Arquivo.TemMudancas, vm.Arquivo.Caminho));
        }, pasta);
        Palco.Abrir(1280, (vm, _) =>
        {
            Assert.True(vm.Arquivo.Abrir(arquivo));
            Palco.Assentar();
            Assert.Equal((Pagina.Comparar, resposta, 2000m), (vm.Pagina, vm.Resposta, vm.Venda.Caso.Operacao.Valor));
            Assert.Equal((false, false, arquivo), (vm.Comparar.FaltaSalvar, vm.Arquivo.TemMudancas, vm.Comparar.Caminho));
            Assert.Null(vm.Arquivo.Caminho);
            Assert.Contains(arquivo, vm.Arquivo.Recentes.Caminhos);
        }, pasta);
        Directory.Delete(lugar, recursive: true);
    }

    [Fact]
    public void Fechar_com_B_por_salvar_pergunta() => Palco.Abrir(1280, (vm, janela) =>
    {
        var perguntas = new List<string>();
        janela.Perguntar = p =>
        {
            perguntas.Add(p);
            return perguntas.Count == 1 ? null : false;
        };
        ComB(vm);
        janela.Close();
        Assert.Equal(["Salvar a comparação antes de fechar?"], perguntas);
        Assert.True(janela.IsVisible);
    });

    [Fact]
    public void Exportar_vale_para_a_ferramenta_e_PDF_so_para_a_venda() => Palco.Abrir(1280, (vm, janela) =>
    {
        string[] Itens() => [.. janela.BotaoExportar.ContextMenu!.Items.OfType<MenuItem>().Where(i => i.Visibility == Visibility.Visible).Select(i => (string)i.Header)];
        // O menu só recebe os dados da janela quando abre.
        janela.BotaoExportar.ContextMenu!.DataContext = vm;
        Palco.Assentar();
        Assert.Contains("Relatório em PDF", Itens());
        Ir<SimplesVM>(vm, Pagina.Simples);
        Assert.Equal(["Planilha em CSV", "Imagem do gráfico", "Copiar a tabela"], Itens());
        Assert.Equal(["Copiar a tabela"], vm.IrPara.Buscar("copiar a tabela").Where(d => d.Grupo == "Ações").Select(d => d.Titulo));
        Assert.DoesNotContain(vm.IrPara.Buscar("relatório em pdf"), d => d.Grupo == "Ações");
        var imagem = Saidas.Grafico(vm, 1);
        Assert.True(imagem.Length > 5_000);
        ((SimplesVM)vm.Ferramenta!).Receita12Meses = "4.000.000,00";
        vm.Ferramenta!.EmDia();
        Palco.Assentar();
        Assert.False(vm.TemOQueExportar || janela.BotaoExportar.IsVisible);
    });

    [Theory]
    [MemberData(nameof(Todas))]
    public void Resposta_nova_e_dita_em_voz_alta(Pagina pagina) => Palco.Abrir(1280, (vm, janela) =>
    {
        var ditas = new List<string>();
        void Ouvir(string frase) => ditas.Add(frase);
        var ferramenta = Ir<FerramentaVM>(vm, pagina);
        ferramenta.Periodo = "2033";
        Leitor.Disse += Ouvir;
        try
        {
            Esperar(() => ditas.Contains(ferramenta.Resposta));
        }
        finally
        {
            Leitor.Disse -= Ouvir;
        }
        Assert.Contains(ferramenta.Resposta, ditas);
    });

    private static void Esperar(Func<bool> pronto)
    {
        var fim = DateTime.UtcNow.AddSeconds(8);
        while (!pronto() && DateTime.UtcNow < fim)
        {
            Thread.Sleep(20);
            Palco.Assentar();
        }
    }
}
