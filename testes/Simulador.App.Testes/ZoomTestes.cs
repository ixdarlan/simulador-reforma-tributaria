using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Simulador.App.Base;
using Simulador.App.Controles;
using Simulador.App.Paginas;
using Simulador.App.Telas;

namespace Simulador.App.Testes;

/// <summary>Ctrl + e Ctrl −: tudo cresce junto, e as partes mudam de lugar conforme a largura que sobra.</summary>
public sealed class ZoomTestes
{
    private static void Com(double largura, int zoom, Action<JanelaVM, JanelaPrincipal> teste) => Palco.Abrir(largura, (vm, janela) =>
    {
        vm.Preferencias.Zoom = zoom;
        Palco.Assentar();
        teste(vm, janela);
    });

    [Fact]
    public void Zoom_anda_de_dez_em_dez_e_fica_guardado()
    {
        var pasta = Directory.CreateTempSubdirectory("simulador-").FullName;
        try
        {
            Preferencias Nova() => new(new(pasta));
            var preferencias = Nova();
            Assert.Equal(100, preferencias.Zoom);
            preferencias.Zoom += 10;
            Assert.Equal((110, 110), (preferencias.Zoom, Nova().Zoom));
            Assert.Contains("\"zoom\": 110", File.ReadAllText(Path.Combine(pasta, "preferencias.json")));
            foreach (var (pedido, fica) in new[] { (137, 140), (70, 80), (-5, 80), (210, 200), (100, 100) })
            {
                preferencias.Zoom = pedido;
                Assert.Equal(fica, preferencias.Zoom);
            }
            // Quem mexe no arquivo à mão não deixa a janela ilegível.
            foreach (var (escrito, fica) in new[] { ("5", 80), ("900", 200), ("0", 80), ("124", 120) })
            {
                File.WriteAllText(Path.Combine(pasta, "preferencias.json"), $"{{ \"zoom\": {escrito} }}");
                Assert.Equal(fica, Nova().Zoom);
            }
        }
        finally
        {
            Directory.Delete(pasta, recursive: true);
        }
    }

    /// <summary>Quem aumenta a letra tem menos espaço, como quem diminui a janela.</summary>
    [Theory]
    [InlineData(1024, 80, "")]
    [InlineData(1024, 110, "estreita")]
    [InlineData(1024, 120, "estreita empilhada")]
    [InlineData(1024, 200, "estreita empilhada")]
    [InlineData(1280, 110, "")]
    [InlineData(1280, 120, "estreita")]
    [InlineData(1600, 100, "larga")]
    [InlineData(1600, 110, "")]
    [InlineData(1600, 130, "")]
    [InlineData(1600, 150, "estreita empilhada")]
    [InlineData(1600, 200, "estreita empilhada")]
    public void Largura_que_conta_e_a_da_janela_dividida_pelo_zoom(double largura, int zoom, string esperada) => Com(largura, zoom, (vm, janela) =>
    {
        Assert.Equal(largura / zoom * 100, vm.Largura, 3);
        Assert.Equal(esperada, string.Join(' ', new[] { (vm.Estreita, "estreita"), (vm.Larga, "larga"), (vm.Empilhada, "empilhada") }.Where(f => f.Item1).Select(f => f.Item2)));
        Assert.Equal((vm.Estreita, vm.Larga, vm.Empilhada), (Grade.GetEstreita(janela.Conteudo), Grade.GetLarga(janela.Conteudo), Grade.GetEmpilhada(janela.Conteudo)));
        // A letra do Windows a 100% encaixa no pixel; em escala, só a outra forma de medir fica nítida.
        Assert.Equal(zoom == 100 ? TextFormattingMode.Display : TextFormattingMode.Ideal, TextOptions.GetTextFormattingMode(janela.Conteudo));
        Assert.Equal(zoom / 100.0 * (vm.Estreita ? 52 : 216), Palco.Onde(janela.Lateral, janela).Width, 1);
    });

    /// <summary>Em toda página, em toda aba e no que abre por cima: o que não cabe rola ou tem dica.</summary>
    [Theory]
    [InlineData(1024, 80)]
    [InlineData(1024, 100)]
    [InlineData(1024, 110)]
    [InlineData(1024, 120)]
    [InlineData(1024, 150)]
    [InlineData(1024, 200)]
    [InlineData(1280, 100)]
    [InlineData(1280, 130)]
    [InlineData(1280, 200)]
    [InlineData(1600, 100)]
    [InlineData(1600, 150)]
    [InlineData(1600, 200)]
    public void Nada_fica_cortado(double largura, int zoom) => Com(largura, zoom, (vm, janela) =>
    {
        var problemas = new List<string>();
        void Conferir(string onde)
        {
            Palco.Assentar();
            problemas.AddRange(Cortes.Em(janela.Raiz).Select(p => $"{onde}: {p}"));
        }
        foreach (var exemplo in new[] { "mercadoria", "mercadoria-para-revenda", "simples-comercio", "combustivel" })
        {
            vm.Arquivo.Abrir(ResultadoTestes.Caminho(exemplo));
            foreach (var aba in Enum.GetValues<Aba>().Where(a => a == Aba.Impostos || (vm.Venda.TemConta && (a != Aba.Conta || !vm.Larga))))
            {
                vm.Venda.Aba = aba;
                Conferir($"{exemplo}, {aba}");
            }
        }
        vm.Arquivo.Abrir(ResultadoTestes.Caminho("mercadoria"));
        vm.Venda.Formulario.Valor = "999.999.999,99";
        (vm.Venda.Aba, vm.Venda.TodosOsPeriodos) = (Aba.Impostos, true);
        Conferir("valor grande, todos os períodos");
        vm.Venda.Formulario.Valor = "mil";
        Conferir("campo errado");
        vm.Venda.Formulario.Valor = "1.000,00";
        vm.IrPara.Aberto = true;
        vm.IrPara.Texto = "2027";
        Conferir("ir para");
        vm.IrPara.Aberto = false;
        foreach (var pagina in new[] { Pagina.Comparar, Pagina.Preco, Pagina.Fornecedores, Pagina.Simples, Pagina.EmAberto, Pagina.Tabelas, Pagina.Hipoteses })
        {
            vm.Ir(pagina);
            Conferir($"{pagina}");
        }
        Assert.True(problemas.Count == 0, string.Join('\n', problemas));
    });

    /// <summary>O menor lado a lado. Além de caber, serve: há pontos para comparar e linhas da tabela à vista.</summary>
    [Fact]
    public void Lado_a_lado_cabe_em_800_por_560() => Com(1200, 150, (vm, janela) =>
    {
        janela.Height = 840;
        vm.Arquivo.Abrir(ResultadoTestes.Caminho("mercadoria-para-revenda"));
        Palco.Assentar();
        Assert.Equal((800.0, 560.0, false), (vm.Largura, vm.Altura, vm.Empilhada));
        foreach (var aba in Enum.GetValues<Aba>())
        {
            vm.Venda.Aba = aba;
            Palco.Assentar();
            Assert.Empty(Cortes.Em(janela.Raiz));
        }
    });

    /// <summary>A lista da busca acaba antes do fim da página: o último achado não fica escondido.</summary>
    [Fact]
    public void Lista_da_busca_respeita_o_fim_da_pagina() => Com(1600, 200, (vm, janela) =>
    {
        vm.Venda.Formulario.TextoDaBusca = "arroz";
        Palco.Assentar();
        var (lista, rolagem) = (EntradaTestes.Entrada(janela).Achados, janela.Conteudo.Dentro<PaginaDaConta>().Single().Rolagem);
        var fim = lista.TranslatePoint(new(0, lista.ActualHeight), rolagem).Y;
        Assert.InRange(rolagem.Padding.Top + rolagem.ViewportHeight - fim, 0, 20);
    });

    /// <summary>Em escala quebrada, cada ponto continua com borda firme: na coluna só há a cor dele e a do fundo.</summary>
    [Theory]
    [InlineData(1024, 80)]
    [InlineData(1280, 100)]
    [InlineData(1280, 110)]
    [InlineData(1280, 130)]
    [InlineData(1024, 150)]
    [InlineData(1024, 170)]
    [InlineData(1024, 200)]
    public void Pontos_do_grafico_caem_no_pixel(double largura, int zoom) => Com(largura, zoom, (vm, janela) =>
    {
        vm.Arquivo.Abrir(ResultadoTestes.Caminho("mercadoria"));
        Palco.Assentar();
        var desenho = Palco.Dentro<DesenhoDaRegua>(janela.Conteudo).Single();
        desenho.BringIntoView();
        Palco.Assentar();
        var coluna = desenho.Acesa(0);
        var chao = coluna.Bottom - 2;
        var area = desenho.TransformToAncestor(janela.Raiz).TransformBounds(new(coluna.Left + 4, chao - 24, coluna.Width - 8, 20));
        var imagem = new RenderTargetBitmap((int)janela.Raiz.ActualWidth, (int)janela.Raiz.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        imagem.Render(janela.Raiz);
        var recorte = new Int32Rect((int)area.X, (int)area.Y, (int)area.Width, (int)area.Height);
        var pixels = new int[recorte.Width * recorte.Height];
        imagem.CopyPixels(recorte, pixels, recorte.Width * 4, 0);
        Assert.True(pixels.Distinct().Count() == 2, string.Join(" ", pixels.GroupBy(p => p).Select(g => $"{g.Key:X8}x{g.Count()}")));
    });

    /// <summary>Quem mexe no formulário precisa ver a resposta mudar, por menor que seja a janela.</summary>
    [Theory]
    [InlineData(150)]
    [InlineData(200)]
    public void Empilhada_a_pagina_rola_e_a_resposta_fica(int zoom) => Com(1024, zoom, (vm, janela) =>
    {
        vm.Arquivo.Abrir(ResultadoTestes.Caminho("mercadoria"));
        Palco.Assentar();
        var (entrada, resultado) = (Palco.Dentro<EntradaDaVenda>(janela.Conteudo).Single(), Palco.Dentro<ResultadoDaVenda>(janela.Conteudo).Single());
        Assert.True(Palco.Onde(entrada, janela).Bottom <= Palco.Onde(resultado, janela).Top);
        Assert.Equal(entrada.ActualWidth, resultado.ActualWidth, 1);
        var resposta = Assert.Single(Palco.Dentro<TextBlock>(janela.Raiz), t => t.IsVisible && ResultadoTestes.Escrito(t) == vm.Venda.Resposta);
        var antes = Palco.Onde(resposta, janela);
        var pagina = Palco.Dentro<PaginaDaConta>(janela.Conteudo).Single().Rolagem;
        Assert.True(pagina.ScrollableHeight > 0);
        Assert.True(antes.Bottom <= Palco.Onde(pagina, janela).Top);
        pagina.ScrollToEnd();
        Palco.Assentar();
        Assert.Equal(antes, Palco.Onde(resposta, janela));
        // No fim da rolagem, o fim da última aba está à vista.
        Assert.InRange(Palco.Onde(resultado, janela).Bottom, 0, Palco.Onde(pagina, janela).Bottom + 1);
        // E só a página rola: uma rolagem dentro da outra prende a roda do mouse.
        Assert.All(Palco.Dentro<ScrollViewer>(janela.Conteudo).Where(r => r != pagina && r.IsVisible && r.TemplatedParent is not TextBoxBase), r => Assert.Equal(0, r.ScrollableHeight));
    });

    /// <summary>De lado a lado, a rolagem de fora não aparece nem muda nada.</summary>
    [Fact]
    public void Lado_a_lado_quem_rola_e_cada_parte() => Com(1024, 100, (_, janela) =>
    {
        var pagina = Palco.Dentro<PaginaDaConta>(janela.Conteudo).Single().Rolagem;
        Assert.Equal((0.0, ScrollBarVisibility.Disabled), (pagina.ScrollableHeight, pagina.VerticalScrollBarVisibility));
        Assert.False(janela.RespostaNoAlto.IsVisible);
        Assert.True(Palco.Dentro<ResultadoDaVenda>(janela.Conteudo).Single().Resposta.IsVisible);
    });

    [Fact]
    public void Empilhada_a_roda_e_as_teclas_de_pagina_rolam_a_pagina() => Com(1024, 200, (vm, janela) =>
    {
        vm.Arquivo.Abrir(ResultadoTestes.Caminho("mercadoria"));
        Palco.Assentar();
        var entrada = Palco.Dentro<EntradaDaVenda>(janela.Conteudo).Single();
        var pagina = Palco.Dentro<PaginaDaConta>(janela.Conteudo).Single().Rolagem;
        double Rolou(Action fazer)
        {
            var antes = pagina.VerticalOffset;
            fazer();
            Palco.Assentar();
            return pagina.VerticalOffset - antes;
        }
        Assert.True(Rolou(() => Rodar(entrada.CampoValor, -120)) > 0);
        Assert.True(Rolou(() => Rodar(entrada.CampoValor, 120)) < 0);
        Assert.True(Rolou(() => Rodar(ResultadoTestes.Tabela(janela), -120)) > 0);
        Assert.True(Rolou(() => Palco.Teclar(entrada.CampoValor, Key.PageDown)) > 100);
        Assert.True(Rolou(() => Palco.Teclar(entrada.CampoValor, Key.PageUp)) < -100);

        // Em cima da lista da busca, quem rola é a lista.
        pagina.ScrollToTop();
        vm.Venda.Formulario.TextoDaBusca = "carne";
        Palco.Assentar();
        var lista = Palco.Dentro<ScrollViewer>(entrada.Achados).First();
        Assert.True(lista.ScrollableHeight > 0);
        Assert.Equal(0, Rolou(() => Rodar(Palco.Dentro<ListBoxItem>(entrada.Achados).First(), -120)));
        Assert.True(lista.VerticalOffset > 0);
    });

    /// <summary>As hipóteses ocupam a largura toda, e a resposta continua em cima para mostrar o efeito.</summary>
    [Fact]
    public void Empilhada_as_hipoteses_ocupam_a_largura_toda() => Com(1024, 200, (vm, janela) =>
    {
        foreach (var pagina in new[] { Pagina.UmaVenda, Pagina.Comparar, Pagina.EmAberto })
        {
            vm.Ir(pagina);
            vm.Ir(Pagina.Hipoteses);
            Palco.Assentar();
            Assert.Equal((true, false, true), (janela.Hipoteses.IsVisible, janela.Conteudo.IsVisible, janela.RespostaNoAlto.IsVisible));
            Assert.InRange(Palco.Onde(janela.Hipoteses, janela).Width, 850, 940);
            vm.Ir(Pagina.Hipoteses);
            Palco.Assentar();
            Assert.Equal((false, true, pagina != Pagina.EmAberto), (janela.Hipoteses.IsVisible, janela.Conteudo.IsVisible, janela.RespostaNoAlto.IsVisible));
        }
    });

    [Fact]
    public void Teclas_de_zoom() => Palco.Abrir(1280, (vm, janela) =>
    {
        void Apertar(Key tecla, ModifierKeys junto = ModifierKeys.Control) =>
            Assert.Single(janela.InputBindings.OfType<KeyBinding>(), k => k.Gesture is KeyGesture g && (g.Key, g.Modifiers) == (tecla, junto)).Command.Execute(null);
        // O "+" dos teclados do Brasil fica no Shift.
        Apertar(Key.OemPlus);
        Apertar(Key.OemPlus, ModifierKeys.Control | ModifierKeys.Shift);
        Apertar(Key.Add);
        Assert.Equal(130, vm.Preferencias.Zoom);
        Apertar(Key.OemMinus);
        Apertar(Key.Subtract);
        Assert.Equal(110, vm.Preferencias.Zoom);
        Apertar(Key.D0);
        Assert.Equal(100, vm.Preferencias.Zoom);
        vm.Preferencias.Zoom = 150;
        Apertar(Key.NumPad0);
        Assert.Equal(100, vm.Preferencias.Zoom);
    });

    [Fact]
    public void Janela_pequena_tem_as_teclas_de_zoom() => Palco.Abrir(1280, (vm, janela) =>
    {
        var pequena = new JanelaPreferencias(vm.Arquivo);
        var teclas = 0;
        pequena.Loaded += (_, _) =>
        {
            teclas = pequena.InputBindings.Count;
            pequena.Dispatcher.BeginInvoke(pequena.Close);
        };
        janela.Mostrar(pequena);
        Assert.True(teclas > 0);
    });

    [Theory]
    [InlineData(799, 700, true)]
    [InlineData(800, 700, false)]
    [InlineData(1000, 559, true)]
    [InlineData(1000, 560, false)]
    public void Empilha_por_largura_ou_por_altura(double largura, double altura, bool empilhada)
    {
        var vm = new JanelaVM(TelasTestes.Tabelas);
        vm.Medir(largura, altura);
        Assert.Equal(empilhada, vm.Empilhada);
    }

    [Theory]
    [InlineData(100, 1)]
    [InlineData(200, 2)]
    public void Quatro_numeros_viram_duas_linhas_quando_falta_espaco(int zoom, int linhas) => Com(1024, zoom, (vm, janela) =>
    {
        vm.Arquivo.Abrir(Exemplo.Todos.First(e => e.Arquivo == "mercadoria-para-revenda"));
        Palco.Assentar();
        var numeros = Palco.Dentro<Numeros>(janela).Single();
        Assert.Equal(4, numeros.Items.Count);
        Assert.Equal(linhas, Palco.Dentro<ListBoxItem>(numeros).Select(i => Math.Round(Palco.Onde(i, janela).Top)).Distinct().Count());
    });

    [Fact]
    public void Ir_para_muda_o_zoom()
    {
        var vm = new JanelaVM(TelasTestes.Tabelas);
        Destino? Achar(string texto, string titulo) => vm.IrPara.Buscar(texto).FirstOrDefault(d => d.Titulo == titulo);
        Achar("letra maior", "Aumentar o zoom")!.Ir();
        Assert.Equal(110, vm.Preferencias.Zoom);
        Assert.Equal("Ctrl +", Achar("zoom", "Aumentar o zoom")!.Detalhe);
        Achar("diminuir", "Diminuir o zoom")!.Ir();
        // Já está em 100%: a volta não aparece.
        Assert.Null(Achar("zoom", "Zoom de 100%"));
        vm.Preferencias.Zoom = 200;
        Assert.Null(Achar("zoom", "Aumentar o zoom"));
        Achar("100", "Zoom de 100%")!.Ir();
        Assert.Equal(100, vm.Preferencias.Zoom);
        vm.Preferencias.Zoom = 80;
        Assert.Null(Achar("zoom", "Diminuir o zoom"));
    }

    [Fact]
    public void Preferencias_tem_o_zoom() => Com(1280, 100, (vm, _) =>
    {
        var janela = new JanelaPreferencias(vm.Arquivo);
        ForaDaTela.Levar(janela).Show();
        Palco.Assentar();
        var (antes, altura) = (janela.ActualWidth, janela.ActualHeight);
        var caixa = Assert.Single(Palco.Dentro<ComboBox>(janela));
        Assert.Equal(["80%", "90%", "100%", "110%", "120%", "130%", "140%", "150%", "160%", "170%", "180%", "190%", "200%"], caixa.Items.Cast<object>().Select(i => i.ToString()));
        Assert.Equal("100%", caixa.SelectedItem.ToString());
        caixa.SelectedIndex = 7;
        Palco.Assentar();
        // A própria janela cresce na hora.
        Assert.Equal(150, vm.Preferencias.Zoom);
        Assert.Equal(antes * 1.5, janela.ActualWidth, 1);
        Assert.InRange(janela.ActualHeight, altura * 1.3, altura * 1.6);
        janela.Close();
    });

    /// <summary>A 200%, "Sobre" não cabe em tela nenhuma: fica do tamanho da tela e rola.</summary>
    [Fact]
    public void Janela_pequena_cresce_ate_a_tela_e_rola() => Com(1280, 200, (vm, _) =>
    {
        var tela = SystemParameters.WorkArea;
        foreach (var janela in new JanelaPequena[] { new JanelaSobre(DateOnly.FromDateTime(DateTime.Today)), new JanelaPreferencias(vm.Arquivo), new JanelaPergunta("Salvar as mudanças em Loja.json?") })
        {
            ForaDaTela.Levar(janela).Show();
            Palco.Assentar();
            Assert.InRange(janela.ActualWidth, 400, tela.Width);
            Assert.InRange(janela.ActualHeight, 100, tela.Height);
            Assert.Empty(Cortes.Em((FrameworkElement)VisualTreeHelper.GetChild(janela, 0)));
            janela.Close();
        }
    });

    /// <summary>Dica, menu e lista abrem em janelas só deles, fora da página que cresceu.</summary>
    [Fact]
    public void Dica_menu_e_lista_crescem_junto() => Com(1280, 150, (vm, janela) =>
    {
        static double Escala(Visual quem)
        {
            var raiz = (Visual)PresentationSource.FromVisual(quem).RootVisual;
            return ((MatrixTransform)quem.TransformToAncestor(raiz)).Matrix.M11;
        }
        var dica = new ToolTip { Content = "Ir para (Ctrl+K)", PlacementTarget = janela.BotaoIrPara, IsOpen = true };
        Palco.Assentar();
        Assert.Equal(1.5, Escala(Palco.Dentro<TextBlock>(dica).First()), 3);
        dica.IsOpen = false;

        janela.Empresa.RaiseEvent(new(ButtonBase.ClickEvent));
        Palco.Assentar();
        var menu = janela.Empresa.ContextMenu!;
        Assert.Equal(1.5, Escala(Palco.Dentro<TextBlock>(menu).First()), 3);
        janela.Exemplos.IsSubmenuOpen = true;
        Palco.Assentar();
        Assert.Equal(1.5, Escala((MenuItem)janela.Exemplos.ItemContainerGenerator.ContainerFromIndex(0)), 3);
        menu.IsOpen = false;

        var tributacao = Palco.Dentro<EntradaDaVenda>(janela.Conteudo).Single().Tributacao;
        tributacao.IsDropDownOpen = true;
        Palco.Assentar();
        Assert.Equal(1.5, Escala((ComboBoxItem)tributacao.ItemContainerGenerator.ContainerFromIndex(0)), 3);
        tributacao.IsDropDownOpen = false;
    });

    private static void Rodar(UIElement onde, int quanto)
    {
        foreach (var evento in new[] { UIElement.PreviewMouseWheelEvent, UIElement.MouseWheelEvent })
        {
            var e = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, quanto) { RoutedEvent = evento };
            onde.RaiseEvent(e);
            if (e.Handled)
            {
                return;
            }
        }
    }
}
