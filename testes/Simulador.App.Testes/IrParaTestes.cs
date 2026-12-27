using System.IO;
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
using Simulador.Parametros;

namespace Simulador.App.Testes;

/// <summary>Achar pelo nome qualquer coisa do programa, sem tirar a mão do teclado.</summary>
public sealed class IrParaTestes
{
    private static readonly TabelasEmbutidas Tabelas = TabelasEmbutidas.Carregar();

    private static JanelaVM Nova() => new(Tabelas);

    private static List<string> Nomes(JanelaVM vm, string texto) => [.. vm.IrPara.Buscar(texto).Select(d => $"{d.Grupo}: {d.Titulo}")];

    private static Destino Achar(JanelaVM vm, string texto, string grupo) => vm.IrPara.Buscar(texto).First(d => d.Grupo == grupo);

    [Theory]
    [InlineData("tab", "Páginas: Tabelas")]
    [InlineData("HIPOTESES", "Páginas: Hipóteses")]
    [InlineData("em aberto", "Páginas: Em aberto")]
    [InlineData("2033", "Períodos: 2033")]
    [InlineData("março", "Períodos: Março a dezembro de 2027")]
    [InlineData("a9", "Em aberto: Se CBS e IBS entram na base do ICMS e do ISS até 2032")]
    [InlineData("A1", "Em aberto: Se a cobrança começa mesmo em março de 2027")]
    [InlineData("início", "Hipóteses: Início da cobrança")]
    [InlineData("teto", "Hipóteses: CBS e IBS somados, de 2029 a 2033")]
    [InlineData("tema escuro", "Ações: Tema escuro")]
    [InlineData("nova", "Ações: Nova venda")]
    [InlineData("como", "Em aberto: Como ficam o Simples, o cashback e o split payment em janeiro e fevereiro de 2027")]
    [InlineData("entram", "Hipóteses: CBS e IBS na base do ICMS e do ISS")]
    public void Primeiro_achado(string texto, string esperado) => Assert.Equal(esperado, Nomes(Nova(), texto).FirstOrDefault());

    [Fact]
    public void Palavras_do_meio_tambem_acham()
    {
        var achados = Nomes(Nova(), "base do icms");
        Assert.Contains("Em aberto: Se CBS e IBS entram na base do ICMS e do ISS até 2032", achados);
        Assert.Contains("Hipóteses: CBS e IBS na base do ICMS e do ISS", achados);
    }

    /// <summary>As ações são de um grupo anterior ao das hipóteses. Mesmo assim, vem antes o nome que começa com o que a pessoa escreveu.</summary>
    [Fact]
    public void Nome_que_comeca_com_o_texto_vem_antes()
    {
        var vm = Nova();
        vm.IrPara.DaJanela = () => [Destino.Acao("Voltar ao início", null, () => { })];
        Assert.Equal(["Início da cobrança", "Voltar ao início"], vm.IrPara.Buscar("início").Where(d => d.Grupo != "Produtos").Select(d => d.Titulo).Take(2));
    }

    /// <summary>Quem digita "tab" quer a página. O tabaco vem depois.</summary>
    [Fact]
    public void Produto_vem_depois_do_resto_e_sempre_tem_lugar()
    {
        var vm = Nova();
        var grupos = vm.IrPara.Buscar("tab").Select(d => d.Grupo).ToList();
        Assert.Equal(("Páginas", "Produtos"), (grupos[0], grupos[^1]));
        foreach (var texto in new[] { "tab", "cbs", "de", "imposto", "3401", "e" })
        {
            var achados = vm.IrPara.Buscar(texto);
            Assert.InRange(achados.Count, 0, IrParaVM.Maximo);
            Assert.Equal(achados.OrderBy(d => d.Grupo == "Produtos"), achados);
        }
        // Muitos pontos começam com "Se", e muitos produtos também.
        Assert.Equal(3, vm.IrPara.Buscar("se").Count(d => d.Grupo == "Produtos"));
    }

    [Fact]
    public void Vazio_mostra_os_tres_ultimos_arquivos_e_as_paginas()
    {
        var pasta = Directory.CreateTempSubdirectory("simulador-");
        var vm = Nova();
        foreach (var nome in new[] { "A.json", "B.json", "C.json", "D.json" })
        {
            var caminho = Path.Combine(pasta.FullName, nome);
            File.WriteAllText(caminho, vm.Venda.ParaSalvar());
            Assert.True(vm.Arquivo.Abrir(caminho));
        }
        Assert.Equal(
            ["Arquivos: D.json", "Arquivos: C.json", "Arquivos: B.json", "Páginas: Uma venda", "Páginas: Comparar",
                "Páginas: Visão geral", "Páginas: Vendas", "Páginas: Compras e despesas", "Páginas: Fiscal", "Páginas: Caixa", "Páginas: Resultado", "Páginas: Regimes ano a ano",
                "Páginas: Estoque e máquinas", "Páginas: Contratos", "Páginas: Cadastros", "Páginas: Preço para sobrar",
                "Páginas: Fornecedores", "Páginas: Simples", "Páginas: Em aberto", "Páginas: Hipóteses", "Páginas: Tabelas"],
            Nomes(vm, " "));
        // O arquivo abre de qualquer página, e a venda dele aparece.
        vm.Ir(Pagina.Tabelas);
        vm.IrPara.Buscar("")[1].Ir();
        Assert.Equal(("C.json", Pagina.UmaVenda), (vm.Arquivo.Nome, vm.Pagina));
        pasta.Delete(recursive: true);
    }

    [Fact]
    public void Nada_achado_diz_o_que_fazer()
    {
        var vm = Nova();
        vm.IrPara.Texto = "xyz";
        Assert.Empty(vm.IrPara.Achados);
        Assert.Equal("Não achei \"xyz\". Tente o nome de uma página, um ano ou o código NCM.", vm.IrPara.NadaAchado);
        vm.IrPara.Texto = "tab";
        Assert.Equal((0, ""), (vm.IrPara.Escolhido, vm.IrPara.NadaAchado));
    }

    [Theory]
    [InlineData("cerveja")]
    [InlineData("2203")]
    [InlineData("sabonete")]
    public void Produto_entra_na_venda_e_se_desfaz(string texto)
    {
        var vm = Nova();
        vm.Ir(Pagina.Hipoteses);
        var antes = vm.Venda.Caso;
        var achado = Achar(vm, texto, "Produtos");
        achado.Ir();
        vm.Venda.EmDia();
        Assert.Equal(achado.Titulo, vm.Venda.Formulario.Produto!.Nome);
        Assert.Equal(achado.Detalhe!.Split(',')[0].Replace(".", ""), vm.Venda.Operacao!.Produto);
        // O formulário volta ao lugar: é nele que se vê o produto.
        Assert.Equal((Pagina.UmaVenda, false), (vm.Pagina, vm.Venda.Hipoteses.Aberta));
        vm.Arquivo.Desfazer();
        Assert.Equal(antes, vm.Venda.Caso);
    }

    [Fact]
    public void Periodo_escolhe_a_coluna_sem_fechar_as_hipoteses()
    {
        var vm = Nova();
        vm.Ir(Pagina.Hipoteses);
        Achar(vm, "2031", "Períodos").Ir();
        Assert.Equal(("2031", true), (vm.Venda.Periodo, vm.Venda.Hipoteses.Aberta));
        vm.Ir(Pagina.Tabelas);
        Achar(vm, "2033", "Períodos").Ir();
        Assert.Equal(("2033", Pagina.UmaVenda), (vm.Venda.Periodo, vm.Pagina));
    }

    [Fact]
    public void Venda_sem_conta_nao_oferece_periodo()
    {
        var vm = Nova();
        Assert.True(vm.Venda.Abrir(ResultadoTestes.Ler("combustivel")));
        Assert.DoesNotContain(vm.IrPara.Buscar("2033"), d => d.Grupo == "Períodos");
    }

    [Fact]
    public void Hipotese_abre_a_coluna_e_nao_fecha_a_que_ja_esta_aberta()
    {
        var vm = Nova();
        for (var vez = 0; vez < 2; vez++)
        {
            Achar(vm, "teto", "Hipóteses").Ir();
            Assert.True(vm.Venda.Hipoteses.Aberta);
            Achar(vm, "hipóteses", "Páginas").Ir();
            Assert.True(vm.Venda.Hipoteses.Aberta);
        }
        // O detalhe é a escolha de agora.
        Assert.Equal("27,91%, a estimativa do Comitê Gestor", Achar(vm, "teto", "Hipóteses").Detalhe);
        vm.Venda.Hipoteses.Teto = true;
        Assert.Equal("26,5%, o limite que a lei quer respeitar", Achar(vm, "teto", "Hipóteses").Detalhe);
    }

    [Fact]
    public void Acoes_fazem_o_que_dizem()
    {
        var vm = Nova();
        Achar(vm, "tema escuro", "Ações").Ir();
        Assert.Equal(TemaEscolhido.Escuro, vm.Preferencias.Tema);
        // A escolha de agora não se oferece.
        Assert.DoesNotContain("Ações: Tema escuro", Nomes(vm, "tema"));
        Assert.Contains("Ações: Tema claro", Nomes(vm, "tema"));

        Assert.DoesNotContain("Ações: Desfazer", Nomes(vm, "desfazer"));
        vm.Venda.Formulario.Valor = "3.000,00";
        vm.Venda.EmDia();
        Achar(vm, "desfazer", "Ações").Ir();
        Assert.Equal("1.000,00", vm.Venda.Formulario.Valor);

        vm.Venda.Hipoteses.Teto = true;
        Achar(vm, "padrão", "Ações").Ir();
        Assert.False(vm.Venda.Hipoteses.TemMudanca);
    }

    [Fact]
    public void Janela_acrescenta_o_que_so_ela_faz() => Palco.Abrir(1280, (vm, _) =>
    {
        foreach (var (texto, acao) in new[]
        {
            ("pdf", "Relatório em PDF"), ("excel", "Planilha em CSV"), ("imagem", "Imagem do gráfico"), ("copiar", "Copiar a tabela"),
            ("abrir", "Abrir…"), ("salvar", "Salvar"), ("salvar como", "Salvar como…"), ("preferências", "Preferências"), ("atalhos", "Sobre o programa"),
        })
        {
            Assert.Contains($"Ações: {acao}", Nomes(vm, texto));
        }
    });

    /// <summary>A lista cresce e encolhe para baixo: a caixa onde se digita não sai do lugar.</summary>
    [Theory]
    [InlineData(1024)]
    [InlineData(1280)]
    [InlineData(1600)]
    public void Caixa_abre_no_centro_por_cima_de_tudo(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        Assert.False(janela.IrPara.IsVisible);
        janela.ComandoIrPara.Execute(null);
        Palco.Assentar();
        Assert.True(janela.IrPara.IsVisible);
        Assert.Same(janela.IrPara.Caixa, FocusManager.GetFocusedElement(janela));
        var antes = Palco.Onde(janela.IrPara.Caixa, janela);
        Assert.InRange(antes.Left + (antes.Width / 2), (largura / 2) - 20, (largura / 2) + 20);
        foreach (var texto in new[] { "e", "xyz", "2033" })
        {
            vm.IrPara.Texto = texto;
            Palco.Assentar();
            Assert.Equal(antes, Palco.Onde(janela.IrPara.Caixa, janela));
        }
        // Quem está embaixo do mouse é a linha, e não a página de trás.
        var primeiro = Palco.Dentro<ListBoxItem>(janela.IrPara.Lista).First();
        Assert.True(primeiro.IsAncestorOf(VisualTreeHelper.HitTest(janela, Palco.Onde(primeiro, janela).TopLeft + new Vector(20, 10)).VisualHit));
        // De novo, fecha. Aberta outra vez, vem limpa.
        janela.ComandoIrPara.Execute(null);
        Palco.Assentar();
        Assert.False(janela.IrPara.IsVisible);
        janela.ComandoIrPara.Execute(null);
        Assert.Equal("", vm.IrPara.Texto);
    });

    [Fact]
    public void Esc_fecha_e_devolve_o_foco() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Ir(Pagina.Hipoteses);
        Palco.Assentar();
        var antes = janela.Hipoteses.Marcada("Início da cobrança");
        FocusManager.SetFocusedElement(janela, antes);
        Abrir(janela);
        Teclar(janela.IrPara.Caixa, Key.Escape);
        // Um Esc fecha só o que está por cima.
        Assert.Equal((false, true), (janela.IrPara.IsVisible, vm.Venda.Hipoteses.Aberta));
        Assert.Same(antes, FocusManager.GetFocusedElement(janela));
    });

    [Fact]
    public void Enter_vai_ao_primeiro_e_leva_o_foco() => Palco.Abrir(1280, (vm, janela) =>
    {
        Abrir(janela);
        vm.IrPara.Texto = "tab";
        Teclar(janela.IrPara.Caixa, Key.Enter);
        Assert.Equal((Pagina.Tabelas, false), (vm.Pagina, janela.IrPara.IsVisible));
        Assert.Same(janela.TituloDaPagina, FocusManager.GetFocusedElement(janela));
    });

    [Fact]
    public void Setas_andam_na_lista_e_a_de_cima_volta_para_a_caixa() => Palco.Abrir(1280, (vm, janela) =>
    {
        Abrir(janela);
        var (caixa, lista) = (janela.IrPara.Caixa, janela.IrPara.Lista);
        UIElement Linha(int i) => (UIElement)lista.ItemContainerGenerator.ContainerFromIndex(i);
        Teclar(caixa, Key.Down);
        Assert.Equal(1, lista.SelectedIndex);
        Assert.Same(Linha(1), FocusManager.GetFocusedElement(janela));
        Teclar(Linha(1), Key.Down);
        Teclar(Linha(2), Key.Up);
        Teclar(Linha(1), Key.Up);
        Assert.Equal(0, lista.SelectedIndex);
        Assert.Same(Linha(0), FocusManager.GetFocusedElement(janela));
        Teclar(Linha(0), Key.Up);
        Assert.Same(caixa, FocusManager.GetFocusedElement(janela));
        for (var i = 0; i < lista.Items.Count + 1; i++)
        {
            Teclar(i == 0 ? caixa : Linha(lista.SelectedIndex), Key.Down);
        }
        Assert.Same(Linha(lista.Items.Count - 1), FocusManager.GetFocusedElement(janela));
        while (lista.SelectedIndex > 1)
        {
            Teclar(Linha(lista.SelectedIndex), Key.Up);
        }
        Teclar(Linha(1), Key.Enter);
        Assert.Equal(Pagina.Comparar, vm.Pagina);
    });

    /// <summary>Clicar fora só fecha: o botão que está atrás não é apertado sem querer.</summary>
    [Fact]
    public void Clique_fora_fecha() => Palco.Abrir(1280, (vm, janela) =>
    {
        Abrir(janela);
        var atras = Palco.Onde(janela.BotaoExportar, janela);
        var alvo = (UIElement)janela.InputHitTest(atras.TopLeft + new Vector(4, 4));
        Assert.True(janela.IrPara.IsAncestorOf(alvo) || ReferenceEquals(alvo, janela.IrPara));
        alvo.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseDownEvent });
        Palco.Assentar();
        Assert.False(janela.IrPara.IsVisible);
    });

    [Fact]
    public void Cada_destino_leva_o_foco_para_o_lugar_certo() => Palco.Abrir(1280, (vm, janela) =>
    {
        object? Foco(string texto, string grupo)
        {
            Achar(vm, texto, grupo).Ir();
            Palco.Assentar();
            return FocusManager.GetFocusedElement(janela);
        }
        var regua = Palco.Dentro<Regua>(janela.Conteudo).Single();
        var coluna = Assert.IsType<ListBoxItem>(Foco("2031", "Períodos"));
        Assert.True(regua.IsAncestorOf(coluna));
        Assert.Equal("2031", coluna.Content);

        Assert.Same(Palco.Dentro<EntradaDaVenda>(janela.Conteudo).Single().Busca, Foco("cerveja", "Produtos"));
        // A cerveja é monofásica: a venda só volta a ter conta depois de dizer atacado ou varejo.
        vm.Venda.Formulario.RevendaEscolhida = EscolhaDaRevenda.Varejo;
        vm.Venda.EmDia();
        Palco.Assentar();

        var opcao = Assert.IsType<RadioButton>(Foco("teto", "Hipóteses"));
        Assert.Equal((true, "27,91%, a estimativa do Comitê Gestor"), (opcao.IsChecked, opcao.Content));

        // Um ponto que mexe na venda está em cima, com botão. Outro, na lista de baixo.
        Assert.Equal("A9", Assert.IsType<Button>(Foco("a9", "Em aberto")).Tag);
        var linha = Assert.IsType<TextBlock>(Foco("a30", "Em aberto"));
        Assert.Equal(PontoDaLei.Todos.Single(p => p.Codigo == "A30").Duvida, linha.Text);
        Assert.True(new Rect(janela.RenderSize).Contains(Palco.Onde(linha, janela)));
    });

    /// <summary>Quem acha pelo nome precisa encontrar o mesmo nome na coluna.</summary>
    [Fact]
    public void Nomes_das_hipoteses_sao_os_da_coluna() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Ir(Pagina.Hipoteses);
        Palco.Assentar();
        var titulos = Palco.Dentro<TextBlock>(janela.Hipoteses).Select(t => t.Text).ToHashSet();
        var opcoes = Palco.Dentro<RadioButton>(janela.Hipoteses).Where(r => r.IsVisible).Select(r => (string)r.Content).ToList();
        Assert.Equal(5, vm.Venda.Hipoteses.Escolhas.Count);
        Assert.All(vm.Venda.Hipoteses.Escolhas, e => Assert.Contains(e.Nome, titulos));
        Assert.Equal(opcoes, vm.Venda.Hipoteses.Escolhas.SelectMany(e => e.Opcoes));
        foreach (var escolha in vm.Venda.Hipoteses.Escolhas)
        {
            Assert.Equal(escolha.Atual, janela.Hipoteses.Marcada(escolha.Nome).Content);
        }
    });

    [Fact]
    public void Botao_do_menu_abre_e_diz_o_atalho() => Palco.Abrir(1024, (vm, janela) =>
    {
        Assert.Equal("Ir para (Ctrl+K)", janela.BotaoIrPara.ToolTip);
        janela.BotaoIrPara.RaiseEvent(new(ButtonBase.ClickEvent));
        Palco.Assentar();
        Assert.True(vm.IrPara.Aberto);
    });

    /// <summary>O leitor de tela lê o nome da linha: sem ele, leria o nome da classe.</summary>
    [Fact]
    public void Linha_tem_nome_para_o_leitor_de_tela() => Palco.Abrir(1280, (vm, janela) =>
    {
        Abrir(janela);
        vm.IrPara.Texto = "teto";
        Palco.Assentar();
        Assert.Equal("CBS e IBS somados, de 2029 a 2033, 27,91%, a estimativa do Comitê Gestor. Hipóteses", AutomationProperties.GetName(Palco.Dentro<ListBoxItem>(janela.IrPara.Lista).First()));
    });

    /// <summary>Dois produtos podem começar com as mesmas palavras: o código é o que separa um do outro.</summary>
    [Theory]
    [InlineData("teto")]
    [InlineData("início")]
    [InlineData("metade")]
    [InlineData("a9")]
    [InlineData("salvar")]
    public void Detalhe_aparece_inteiro_por_mais_comprido_que_seja_o_nome(string texto) => Palco.Abrir(1024, (vm, janela) =>
    {
        Abrir(janela);
        vm.IrPara.Texto = texto;
        Palco.Assentar();
        Assert.NotEmpty(vm.IrPara.Achados);
        foreach (var linha in Palco.Dentro<ListBoxItem>(janela.IrPara.Lista).Where(l => ((Destino)l.DataContext).Detalhe is not null))
        {
            var destino = (Destino)linha.DataContext;
            var textos = Palco.Dentro<TextBlock>(linha).ToDictionary(t => t.Text);
            Palco.Cabe(textos[destino.Detalhe!]);
            Assert.InRange(Palco.Onde(textos[destino.Detalhe!], janela).Right, 0, Palco.Onde(textos[destino.Grupo], janela).Left);
            // Sobra lugar para reconhecer o nome.
            Assert.True(textos[destino.Titulo].ActualWidth >= Math.Min(180, textos[destino.Titulo].DesiredSize.Width));
        }
    });

    [Fact]
    public void F6_passa_pelas_partes_da_janela() => Palco.Abrir(1280, (vm, janela) =>
    {
        FocusManager.SetFocusedElement(janela, janela.Empresa);
        string Parte()
        {
            var foco = (DependencyObject)FocusManager.GetFocusedElement(janela);
            return new (string, DependencyObject?)[]
            {
                ("menu", janela.Lateral), ("topo", janela.Topo), ("hipóteses", janela.Hipoteses),
                ("entrada", Palco.Dentro<EntradaDaVenda>(janela.Conteudo).FirstOrDefault()),
                ("resultado", Palco.Dentro<ResultadoDaVenda>(janela.Conteudo).FirstOrDefault()), ("página", janela.Conteudo),
            }.First(p => p.Item2 is Visual v && v.IsAncestorOf(foco)).Item1;
        }
        List<string> Volta(int passo, int vezes) => [.. Enumerable.Range(0, vezes).Select(_ =>
        {
            janela.MudarDeParte(passo);
            Palco.Assentar();
            return Parte();
        })];
        Assert.Equal(["topo", "entrada", "resultado", "menu"], Volta(1, 4));
        Assert.Equal(["resultado", "entrada", "topo", "menu"], Volta(-1, 4));
        vm.Ir(Pagina.Hipoteses);
        Palco.Assentar();
        FocusManager.SetFocusedElement(janela, janela.Empresa);
        Assert.Equal(["topo", "hipóteses", "resultado", "menu"], Volta(1, 4));
        vm.Ir(Pagina.Tabelas);
        Palco.Assentar();
        FocusManager.SetFocusedElement(janela, janela.Empresa);
        Assert.Equal(["topo", "página", "menu"], Volta(1, 3));
    });

    /// <summary>Atalho que não está na lista do F1 não existe para quem usa.</summary>
    [Fact]
    public void Todo_atalho_da_janela_esta_na_lista_do_sobre() => Palco.Abrir(1280, (_, janela) =>
    {
        var escritos = Atalho.Todos.SelectMany(a => a.Teclas.Split(", ")).ToHashSet();
        var teclas = janela.InputBindings.OfType<KeyBinding>().Select(k => ((KeyGesture)k.Gesture).GetDisplayStringForCulture(System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Assert.All(teclas, t => Assert.Contains(t, escritos));
        Assert.All(new[] { "Ctrl+K", "Ctrl+N", "Ctrl+O", "Ctrl+S", "Ctrl+Shift+S", "Ctrl+E", "Ctrl+I", "Ctrl+H", "F1", "F6", "Shift+F6" }, t => Assert.Contains(t, teclas));
        var sobre = new JanelaSobre(DateOnly.FromDateTime(DateTime.Today));
        Assert.Equal(Atalho.Todos, sobre.Teclado.ItemsSource);
    });

    /// <summary>A menor tela que o programa aceita tem 640 de altura.</summary>
    [Fact]
    public void Janelas_pequenas_cabem_na_menor_tela() => Palco.Rodar(() =>
    {
        foreach (var janela in new Window[] { new JanelaSobre(DateOnly.FromDateTime(DateTime.Today)), new JanelaPreferencias(Nova().Arquivo) })
        {
            ForaDaTela.Levar(janela).Show();
            Palco.Assentar();
            Assert.InRange(janela.ActualHeight, 100, 600);
            janela.Close();
        }
    });

    private static void Abrir(JanelaPrincipal janela)
    {
        janela.ComandoIrPara.Execute(null);
        Palco.Assentar();
    }

    private static void Teclar(UIElement onde, Key tecla)
    {
        Palco.Teclar(onde, tecla);
        Palco.Assentar();
    }
}
