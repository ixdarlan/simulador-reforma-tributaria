using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Simulador.App.Base;
using Simulador.App.Controles;
using Simulador.App.Paginas;
using Simulador.App.Telas;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Testes;

/// <summary>Clicar em um número abre a conta dele, já na linha certa.</summary>
public sealed class NumeroAbreAContaTestes
{
    private static readonly TabelasEmbutidas Tabelas = TabelasEmbutidas.Carregar();

    public static TheoryData<string> Exemplos => [.. Exemplo.Todos.Select(e => e.Arquivo)];

    private static TabelaNaTela Tabela(JanelaPrincipal janela) => Palco.Dentro<TabelaNaTela>(janela.Conteudo).First(t => t.IsVisible);

    private static IReadOnlyList<Button> Numeros(TabelaNaTela tabela) => [.. Palco.Dentro<Button>(tabela)];

    private static Button Numero(JanelaPrincipal janela, string nome) => Numeros(Tabela(janela)).Single(b => AutomationProperties.GetName(b) == nome);

    private static void Clicar(JanelaPrincipal janela, string nome)
    {
        Numero(janela, nome).RaiseEvent(new(ButtonBase.ClickEvent));
        Palco.Assentar();
    }

    private static string ComFoco(JanelaPrincipal janela) => FocusManager.GetFocusedElement(janela) switch
    {
        ListBoxItem { DataContext: LinhaNaTela linha } => linha.Id,
        Button b => AutomationProperties.GetName(b),
        var outro => $"{outro}",
    };

    private static ResultadoDaVenda Resultado(JanelaPrincipal janela) => Palco.Dentro<ResultadoDaVenda>(janela.Conteudo).Single();

    [Theory]
    [InlineData(Aba.Impostos, "CBS, Diferença: +77,39")]
    [InlineData(Aba.QuemCompra, "Custo final, Hoje: 744,15")]
    public void Esc_na_conta_volta_ao_numero(Aba aba, string numero) => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Arquivo.Abrir(Exemplo.Todos.First(e => e.Arquivo == "mercadoria-para-revenda"));
        vm.Venda.Aba = aba;
        Palco.Assentar();
        Numero(janela, numero).Focus();
        Clicar(janela, numero);
        Assert.Equal(Aba.Conta, vm.Venda.Aba);
        Palco.Teclar((UIElement)FocusManager.GetFocusedElement(janela), Key.Escape);
        Palco.Assentar();
        Assert.Equal((aba, numero), (vm.Venda.Aba, ComFoco(janela)));
        // Quem veio pela aba não tem para onde voltar.
        vm.Venda.Aba = Aba.Conta;
        Palco.Assentar();
        Palco.Teclar(Resultado(janela).ListaDaMemoria, Key.Escape);
        Assert.Equal(Aba.Conta, vm.Venda.Aba);
    });

    /// <summary>Nas quatro tabelas, em todos os períodos. As linhas que a célula abre somam o que ela mostra.</summary>
    [Theory]
    [MemberData(nameof(Exemplos))]
    public void Toda_celula_com_valor_tem_conta(string exemplo)
    {
        var caso = ArquivoDeCaso.Ler(ResultadoTestes.Ler(exemplo), Tabelas)!;
        var r = Comparador.Comparar(caso.Operacao, caso.Hipoteses, Tabelas);
        foreach (var periodo in r.Periodos.Select(p => p.Periodo))
        {
            Conferir(Quadro.DosImpostos(r, periodo), soma: true);
            Conferir(Quadro.DeTodos(r, periodo), soma: true);
            Conferir(Quadro.DoComprador(r, periodo), soma: true);
            if (caso.Operacao.Simples is not null)
            {
                // Aqui a célula é a parte do DAS, e a conta é a do imposto em reais.
                Conferir(Quadro.DoDas(r, periodo), soma: false);
            }
        }

        void Conferir(Quadro q, bool soma)
        {
            for (var l = 0; l < q.Linhas.Count; l++)
            {
                for (var c = 0; c < q.Colunas.Count; c++)
                {
                    var (texto, onde) = (q.Linhas[l].Celulas[c], $"{q.Linhas[l].Titulo}, {q.Colunas[c]}");
                    var valor = FormatoBr.Ler(texto.TrimStart('+', '−').TrimEnd('%'));
                    var conta = q.Conta(l, c);
                    Assert.True(valor is null == conta is null, $"{onde}: {texto}");
                    if (conta is null)
                    {
                        continue;
                    }
                    var linhas = r.MemoriaDe(conta.Periodo).Where(m => conta.Ids.Contains(m.Id)).ToList();
                    Assert.True(linhas.Count > 0, $"{onde}: sem linha na conta de {conta.Periodo}");
                    if (q.Colunas[c] == "Diferença")
                    {
                        continue;
                    }
                    Assert.Equal((onde, q.Colunas[c]), (onde, Textos.NaRegua(conta.Periodo)));
                    if (soma)
                    {
                        Assert.Equal((onde, valor), (onde, linhas.Sum(m => m.Valor)));
                    }
                }
            }
        }
    }

    /// <summary>A diferença abre a conta do período. Do tributo que acabou, a de hoje, que é a única.</summary>
    [Fact]
    public void Diferenca_abre_a_conta_que_existe()
    {
        var caso = ArquivoDeCaso.Ler(ResultadoTestes.Ler("mercadoria"), Tabelas)!;
        var q = Quadro.DosImpostos(Comparador.Comparar(caso.Operacao, caso.Hipoteses, Tabelas), "2027-03");
        Assert.Equal(
            ["ICMS: 2027-03", "PIS e Cofins: hoje", "CBS: 2027-03", "IBS: 2027-03", "Total de impostos: 2027-03"],
            q.Linhas.Select((l, i) => $"{l.Titulo}: {q.Conta(i, 2)!.Periodo}"));
    }

    /// <summary>Consumidor, governo e empresa do Simples não tomam crédito: não há conta de crédito para mostrar.</summary>
    [Theory]
    [InlineData("mercadoria", "—", "precoFinal")]
    [InlineData("venda-ao-governo", "—", "precoFinal")]
    [InlineData("mercadoria-para-revenda", "258,63", "custo")]
    public void Credito_so_aparece_para_quem_toma(string exemplo, string credito, string custo)
    {
        var caso = ArquivoDeCaso.Ler(ResultadoTestes.Ler(exemplo), Tabelas)!;
        var q = Quadro.DoComprador(Comparador.Comparar(caso.Operacao, caso.Hipoteses, Tabelas), "2027-03");
        Assert.Equal((credito, custo), (q.Linhas[1].Celulas[1], q.Conta(2, 1)!.Ids.Single()));
    }

    [Fact]
    public void A_conta_e_a_de_hoje_ou_a_do_periodo()
    {
        var vm = new SimuladorVM(Tabelas);
        Assert.Equal((false, true, "mar–dez/27"), (vm.ContaDeHoje, vm.ContaDoPeriodo, vm.NomeDoPeriodo));
        Assert.StartsWith("Março a dezembro de 2027\r\n", vm.ContaParaColar());
        vm.ContaDeHoje = true;
        Assert.False(vm.ContaDoPeriodo);
        Assert.Equal((true, false), (vm.Memoria.Any(l => l.Id == "pis"), vm.Memoria.Any(l => l.Id == "cbs")));
        Assert.StartsWith("Hoje\r\n", vm.ContaParaColar());
        // Quem escolhe um período quer ver a conta dele.
        vm.Periodo = "2033";
        Assert.Equal((false, true), (vm.Memoria.Any(l => l.Id == "pis"), vm.Memoria.Any(l => l.Id == "cbs")));
        Assert.StartsWith("2033\r\n", vm.ContaParaColar());
        Assert.True(vm.Abrir(ResultadoTestes.Ler("combustivel")));
        Assert.Empty(vm.Memoria);
    }

    [Theory]
    [InlineData(1024)]
    [InlineData(1280)]
    public void O_numero_abre_a_aba_da_conta_na_linha_dele(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        Clicar(janela, "ICMS, mar–dez/27: 180,50");
        Assert.Equal((Aba.Conta, true, "icms", "icms"), (vm.Venda.Aba, vm.Venda.ContaDoPeriodo, vm.Venda.LinhaDaConta, ComFoco(janela)));
        // A linha aberta mostra de onde o número saiu, e o leitor de tela a lê inteira.
        var linha = Assert.IsType<ListBoxItem>(FocusManager.GetFocusedElement(janela));
        Assert.Contains(Palco.Dentro<TextBlock>(linha), t => t.IsVisible && ResultadoTestes.Escrito(t).Contains(", lido em "));
        Assert.Equal("ICMS: 1.002,78 × 18% = base × alíquota, igual a 180,50, em disputa.", UIElementAutomationPeer.CreatePeerForElement(linha).GetName());

        vm.Venda.Aba = Aba.Impostos;
        Palco.Assentar();
        Clicar(janela, "PIS e Cofins, Hoje: 75,85");
        Assert.Equal((Aba.Conta, true, "pis", "pis"), (vm.Venda.Aba, vm.Venda.ContaDeHoje, vm.Venda.LinhaDaConta, ComFoco(janela)));
        Assert.True(vm.Venda.Periodo == "2027-03");

        vm.Venda.Aba = Aba.QuemCompra;
        Palco.Assentar();
        Clicar(janela, "Preço pago, 2033: 951,85");
        Assert.Equal(("2033", true, "precoFinal", "precoFinal"), (vm.Venda.Periodo, vm.Venda.ContaDoPeriodo, vm.Venda.LinhaDaConta, ComFoco(janela)));
    });

    /// <summary>Com a conta sempre à vista, a pessoa continua na tabela e vai de número em número.</summary>
    [Fact]
    public void Na_janela_larga_a_conta_abre_ao_lado_e_o_foco_fica_no_numero() => Palco.Abrir(1600, (vm, janela) =>
    {
        string Aberta() => ((LinhaNaTela)Resultado(janela).ListaAoLado.SelectedItem).Id;
        Numero(janela, "CBS, mar–dez/27: 77,39").Focus();
        Clicar(janela, "CBS, mar–dez/27: 77,39");
        Assert.Equal((Aba.Impostos, "cbs", "CBS, mar–dez/27: 77,39"), (vm.Venda.Aba, Aberta(), ComFoco(janela)));

        // Escolher outro período refaz a tabela inteira: o foco volta ao mesmo número.
        vm.Venda.TodosOsPeriodos = true;
        Palco.Assentar();
        FocusManager.SetFocusedElement(janela, Numeros(Tabela(janela)).Single(b => AutomationProperties.GetName(b).StartsWith("ICMS, 2031")));
        Palco.Assentar();
        var antes = Numeros(Tabela(janela));
        var nome = ComFoco(janela);
        Clicar(janela, nome);
        Assert.NotSame(antes[0], Numeros(Tabela(janela))[0]);
        Assert.Equal(("2031", "icms", nome), (vm.Venda.Periodo, Aberta(), ComFoco(janela)));
        Assert.Same(Numero(janela, nome), FocusManager.GetFocusedElement(janela));

        // A linha aberta fica à vista na coluna do lado.
        Clicar(janela, Numeros(Tabela(janela)).Select(AutomationProperties.GetName).Last(n => n.StartsWith("Imposto ÷ líquido, 2031")));
        var lista = Resultado(janela).ListaAoLado;
        var linha = (FrameworkElement)lista.ItemContainerGenerator.ContainerFromItem(lista.SelectedItem);
        var caixa = Palco.Onde(lista, janela);
        caixa.Inflate(0.5, 0.5);
        Assert.Equal("percentual", Aberta());
        Assert.True(caixa.Contains(Palco.Onde(linha, janela)));
    });

    /// <summary>A tabela de quem compra perde uma coluna quando o último ano vira o escolhido: o foco vai para onde o número foi parar.</summary>
    /// <summary>A conta da fábrica não cabe na coluna. O clique num número do fim precisa trazer a linha dele.</summary>
    [Fact]
    public void A_coluna_do_lado_rola_ate_a_linha_aberta() => Palco.Abrir(1600, (vm, janela) =>
    {
        vm.Arquivo.Abrir(ResultadoTestes.Caminho("cerveja-de-fabrica"));
        vm.Venda.Formulario.Comprador = TipoComprador.LucroReal;
        vm.Venda.Calcular();
        janela.Height = 640;
        Palco.Assentar();
        var rolagem = Palco.Dentro<ScrollViewer>(Resultado(janela).ListaAoLado).First();
        Assert.True(rolagem.ScrollableHeight > 0, "a conta precisa ser maior que a coluna");
        Assert.Equal(0, rolagem.VerticalOffset);
        Clicar(janela, Numeros(Tabela(janela)).Select(AutomationProperties.GetName).First(n => n.StartsWith("Total de impostos, mar–dez/27")));
        Assert.Equal("total", ((LinhaNaTela)Resultado(janela).ListaAoLado.SelectedItem).Id);
        Assert.True(rolagem.VerticalOffset > 0, "a linha aberta ficou fora da vista");
    });

    /// <summary>Com a conta ao lado, o foco não sai do número: a linha que abriu precisa ser dita. Na janela menor o foco vai até ela, e dizer de novo seria repetir.</summary>
    [Theory]
    [InlineData(1600, "CBS: 744,15 × 10,4% = base × alíquota, igual a 77,39")]
    [InlineData(1280, null)]
    public void A_linha_aberta_ao_lado_e_dita_ao_leitor_de_tela(double largura, string? comeco) => Palco.Abrir(largura, (vm, janela) =>
    {
        List<string> frases = [];
        Leitor.Disse += frases.Add;
        try
        {
            Clicar(janela, "CBS, mar–dez/27: 77,39");
        }
        finally
        {
            Leitor.Disse -= frases.Add;
        }
        Assert.Equal(comeco is null ? 0 : 1, frases.Count);
        Assert.All(frases, f => Assert.StartsWith(comeco!, f));
    });

    [Fact]
    public void A_tabela_do_das_tambem_abre_a_conta() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Arquivo.Abrir(ResultadoTestes.Caminho("simples-comercio"));
        vm.Venda.Aba = Aba.QuemCompra;
        Palco.Assentar();
        // Só a tabela do DAS tem a linha da CPP.
        var numero = Palco.Dentro<Button>(janela.Conteudo).First(b => AutomationProperties.GetName(b).StartsWith("CPP"));
        numero.RaiseEvent(new(ButtonBase.ClickEvent));
        Palco.Assentar();
        Assert.Equal(Aba.Conta, vm.Venda.Aba);
        Assert.Equal("cpp", ((LinhaNaTela)Resultado(janela).ListaDaMemoria.SelectedItem).Id);
    });

    [Fact]
    public void O_foco_segue_o_numero_quando_a_coluna_muda_de_lugar() => Palco.Abrir(1600, (vm, janela) =>
    {
        vm.Venda.Aba = Aba.QuemCompra;
        Palco.Assentar();
        FocusManager.SetFocusedElement(janela, Numero(janela, "Custo final, 2033: 951,85"));
        Clicar(janela, "Custo final, 2033: 951,85");
        Assert.Equal(["Hoje", "2033"], vm.Venda.Comprador!.Colunas);
        Assert.Equal("Custo final, 2033: 951,85", ComFoco(janela));
        Assert.Same(Numero(janela, "Custo final, 2033: 951,85"), FocusManager.GetFocusedElement(janela));
    });

    [Fact]
    public void Quem_nao_esta_na_tabela_nao_perde_o_foco_quando_ela_e_refeita() => Palco.Abrir(1280, (vm, janela) =>
    {
        var valor = Palco.Dentro<EntradaDaVenda>(janela.Conteudo).Single().CampoValor;
        FocusManager.SetFocusedElement(janela, valor);
        vm.Venda.Formulario.Valor = "2.000,00";
        vm.Venda.Calcular();
        Palco.Assentar();
        Assert.Same(valor, FocusManager.GetFocusedElement(janela));
    });

    /// <summary>O Tab para uma vez na tabela, e as setas andam pelos números. O traço não tem conta e fica para trás.</summary>
    [Fact]
    public void Setas_andam_pelos_numeros() => Palco.Abrir(1280, (vm, janela) =>
    {
        string Tecla(Key tecla)
        {
            Palco.Teclar((UIElement)FocusManager.GetFocusedElement(janela), tecla);
            Palco.Assentar();
            Assert.Equal(ComFoco(janela), AutomationProperties.GetName(Numeros(Tabela(janela)).Single(b => b.IsTabStop)));
            return ComFoco(janela);
        }
        var entrada = Numeros(Tabela(janela)).Single(b => b.IsTabStop);
        Assert.Equal("ICMS, mar–dez/27: 180,50", AutomationProperties.GetName(entrada));
        FocusManager.SetFocusedElement(janela, entrada);
        // PIS e Cofins não existe mais no período.
        Assert.Equal("CBS, mar–dez/27: 77,39", Tecla(Key.Down));
        Assert.Equal("CBS, Diferença: +77,39", Tecla(Key.Right));
        Assert.Equal("CBS, Diferença: +77,39", Tecla(Key.Right));
        Assert.Equal("PIS e Cofins, Diferença: −75,85", Tecla(Key.Up));
        Assert.Equal("PIS e Cofins, Hoje: 75,85", Tecla(Key.Left));
        Assert.Equal("ICMS, Hoje: 180,00", Tecla(Key.Up));
        Assert.Equal("ICMS, Hoje: 180,00", Tecla(Key.Up));
        Assert.Equal("ICMS, Diferença: +0,50", Tecla(Key.End));
        Assert.Equal("ICMS, Hoje: 180,00", Tecla(Key.Home));
        Assert.Equal("PIS e Cofins, Hoje: 75,85", Tecla(Key.Down));
        Assert.Equal("Total de impostos, Hoje: 255,85", Tecla(Key.Down));
        Palco.Teclar((UIElement)FocusManager.GetFocusedElement(janela), Key.Enter);
        Palco.Assentar();
        Assert.Equal((Aba.Conta, true, "total"), (vm.Venda.Aba, vm.Venda.ContaDeHoje, ComFoco(janela)));
    });

    /// <summary>Cabeçalho, primeira coluna e total ficam parados por cima: o número com o foco não pode ficar atrás deles.</summary>
    [Fact]
    public void O_numero_com_o_foco_fica_a_vista() => Palco.Abrir(1024, (vm, janela) =>
    {
        Assert.True(vm.Venda.Abrir(ResultadoTestes.Ler("cerveja-de-fabrica")));
        vm.Venda.TodosOsPeriodos = true;
        vm.Venda.Formulario.Valor = "999.999.999,99";
        vm.Venda.Calcular();
        Palco.Assentar();
        var tabela = Tabela(janela);
        var rolagem = (ScrollViewer)tabela.Parent;
        Assert.True(rolagem.ScrollableHeight > 0 && rolagem.ScrollableWidth > 0);
        Rect Celula(string qual) => Palco.Onde((Border)VisualTreeHelper.GetParent(Palco.Dentro<TextBlock>(tabela).First(t => t.Text == qual)), janela);
        var (cabecalho, vista) = (Celula("Tributo"), Palco.Onde(rolagem, janela));
        FocusManager.SetFocusedElement(janela, Numeros(tabela).Single(b => b.IsTabStop));
        var (passou, anterior) = (new HashSet<string>(), "");
        var fim = false;
        foreach (var tecla in new[] { Key.Down, Key.Right, Key.Up, Key.Left, Key.Down, Key.Left, Key.Up }.SelectMany(t => Enumerable.Repeat(t, 14)))
        {
            Palco.Teclar((UIElement)FocusManager.GetFocusedElement(janela), tecla);
            Palco.Assentar();
            var (nome, onde, total) = (ComFoco(janela), Palco.Onde((FrameworkElement)FocusManager.GetFocusedElement(janela), janela), Celula("Total de impostos"));
            if (nome == anterior)
            {
                // Não há outro número: a seta mostra o resto da tabela.
                fim |= rolagem.VerticalOffset == rolagem.ScrollableHeight;
                continue;
            }
            anterior = nome;
            passou.Add(nome);
            Assert.True(onde.Top >= cabecalho.Bottom - 0.5 && onde.Bottom <= vista.Bottom + 0.5, $"{tecla}, {nome}: {onde} fora de {cabecalho} a {vista}");
            Assert.True(onde.Left >= cabecalho.Right - 0.5 && onde.Right <= vista.Right + 0.5, $"{tecla}, {nome}: {onde} fora de {cabecalho} a {vista}");
            Assert.True(nome.StartsWith("Total de impostos") || onde.Bottom <= total.Top + 1.5 || onde.Top >= total.Bottom - 1.5, $"{tecla}, {nome}: {onde} atrás do total, em {total}");
        }
        // Foi de ponta a ponta, e a seta a mais levou às linhas sem número, no fim da tabela.
        Assert.True(fim);
        Assert.True(passou.Any(n => n.StartsWith("Imposto ÷ líquido, 2033")) && passou.Any(n => n.StartsWith("IPI, Hoje")), string.Join("\n", passou));
    });

    [Fact]
    public void Opcao_acima_da_lista_troca_a_conta() => Palco.Abrir(1280, (vm, janela) =>
    {
        Clicar(janela, "ICMS, mar–dez/27: 180,50");
        var opcoes = Palco.Dentro<RadioButton>(Resultado(janela).PainelDasAbas).Where(o => o.IsVisible).ToList();
        Assert.Equal(["Hoje", "mar–dez/27"], opcoes.Select(o => o.Content));
        Assert.True(opcoes[1].IsChecked);
        opcoes[0].IsChecked = true;
        Palco.Assentar();
        // A mesma linha continua aberta: dá para comparar o ICMS de hoje com o do período.
        Assert.Equal((true, "icms"), (vm.Venda.ContaDeHoje, ((LinhaNaTela)Resultado(janela).ListaDaMemoria.SelectedItem).Id));
        Assert.Contains("1.000,00 × 18%", Palco.Dentro<TextBlock>(Resultado(janela).ListaDaMemoria).Select(t => t.Text));
        // Só a linha escolhida diz o nome de cada número.
        Assert.Equal(["= base × alíquota"], Palco.Dentro<TextBlock>(Resultado(janela).ListaDaMemoria).Where(t => t.IsVisible && t.Text.StartsWith("= ", StringComparison.Ordinal)).Select(t => t.Text));
        vm.Venda.Periodo = "2033";
        Palco.Assentar();
        Assert.Equal((false, true, "2033"), (opcoes[0].IsChecked, opcoes[1].IsChecked, opcoes[1].Content));
    });

    /// <summary>O grupo com nome do WPF vale para o programa inteiro: a escolha de uma janela fechada desmarcava a da nova.</summary>
    [Fact]
    public void Uma_janela_nao_mexe_na_escolha_da_outra()
    {
        foreach (var hoje in new[] { false, true, false })
        {
            Palco.Abrir(1280, (vm, janela) =>
            {
                Clicar(janela, hoje ? "ICMS, Hoje: 180,00" : "ICMS, mar–dez/27: 180,50");
                var opcoes = Palco.Dentro<RadioButton>(Resultado(janela).PainelDasAbas).Where(o => o.IsVisible).Select(o => o.IsChecked);
                Assert.Equal([hoje, !hoje], opcoes);
            });
        }
    }

    /// <summary>O WPF entrega o "mudou tudo" em ordem sorteada: a linha aberta continua aberta nas duas.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_linha_aberta_continua_aberta_quando_a_conta_muda(bool listaAntes) => Palco.Rodar(() =>
    {
        var vm = new SimuladorVM(Tabelas);
        var lista = new ListBox { DataContext = vm, SelectedValuePath = nameof(LinhaNaTela.Id) };
        var ligacoes = new[] { (Propriedade: ItemsControl.ItemsSourceProperty, Caminho: nameof(vm.Memoria)), (Propriedade: Selector.SelectedValueProperty, Caminho: nameof(vm.LinhaDaConta)) };
        foreach (var (propriedade, caminho) in listaAntes ? ligacoes : ligacoes.Reverse())
        {
            lista.SetBinding(propriedade, new Binding(caminho));
        }
        string? Aberta() => (lista.SelectedItem as LinhaNaTela)?.Id;
        Assert.Null(Aberta());
        lista.SelectedIndex = 1;
        var id = Aberta();
        Assert.Equal(id, vm.LinhaDaConta);
        vm.Formulario.Valor = "2.000,00";
        vm.Calcular();
        Assert.Equal((id, id), (Aberta(), vm.LinhaDaConta));
        vm.Periodo = "2030";
        Assert.Equal(id, Aberta());
        // Em um período sem essa linha, nenhuma fica aberta. Na volta, abre de novo.
        vm.LinhaDaConta = "cbs";
        Assert.Equal("cbs", Aberta());
        vm.ContaDeHoje = true;
        Assert.Null(Aberta());
        vm.ContaDoPeriodo = true;
        Assert.Equal("cbs", Aberta());
    });
}
