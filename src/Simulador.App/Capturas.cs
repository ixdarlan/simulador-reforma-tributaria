using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.App;

/// <summary>Passa por todas as telas nos dois temas e guarda uma imagem de cada. As do README saem daqui.</summary>
internal static class Capturas
{
    private sealed record Tela(string Nome, string? Exemplo = null, string? Periodo = null, Pagina Pagina = Pagina.UmaVenda, Aba Aba = Aba.Impostos, Action<JanelaVM, JanelaPrincipal>? Ajustar = null, bool DepoisDeUmaQueda = false, int Zoom = Ampliacao.Normal, bool Ler = false, string? Texto = null);

    private static readonly Tela[] Telas =
    [
        new("mercadoria", "mercadoria"),
        new("servico", "servico"),
        new("simples", "simples-comercio", "2033", Aba: Aba.QuemCompra),
        new("cerveja", "cerveja-de-fabrica"),
        new("governo", "venda-ao-governo", "2033"),
        new("cesta-basica", "arroz"),
        new("nao-coberto", "combustivel"),
        new("comprador", "mercadoria-para-revenda", "2033", Aba: Aba.QuemCompra),
        new("memoria", "mercadoria", Ajustar: (vm, _) => vm.IrAConta(new("2027-03", ["icms"]))),
        new("conta-de-hoje", "mercadoria-para-revenda", "2033", Aba: Aba.QuemCompra, Ajustar: (vm, _) => vm.IrAConta(new("hoje", ["creditos"]))),
        new("em-aberto", "servico", "2033", Aba: Aba.EmAberto),
        new("todos-os-periodos", "mercadoria", Ajustar: (vm, _) => vm.Venda.TodosOsPeriodos = true),
        new("segurando-o-preco", "servico-segurando-o-preco", "2033"),
        new("entre-estados", "mercadoria-entre-estados", Ajustar: AteOFim),
        new("frete", "frete-entre-estados", Ajustar: AteOFim),
        new("internet", "internet", "2033", Aba: Aba.EmAberto, Ajustar: AteOFim),
        new("aluguel", "aluguel-de-imovel", Aba: Aba.Conta, Ajustar: AteOFim),
        new("busca", "mercadoria", Ajustar: (vm, _) => vm.Venda.Formulario.TextoDaBusca = "arroz"),
        new("erro", "mercadoria", Ajustar: (vm, _) =>
        {
            vm.Venda.Formulario.Valor = "mil";
            vm.Venda.Calcular();
        }),
        new("hipoteses", "mercadoria", "2033", Ajustar: (vm, _) =>
        {
            vm.Venda.Hipoteses.Outra = true;
            vm.Venda.Calcular();
            vm.Ir(Pagina.Hipoteses);
        }),
        new("recuperacao", "mercadoria", DepoisDeUmaQueda: true),
        new("ir-para", "mercadoria", Ajustar: (vm, _) => vm.IrPara.Aberto = true),
        new("ir-para-achados", "mercadoria", Ajustar: (vm, _) => Procurar(vm, "teto")),
        new("ir-para-nada", "mercadoria", Ajustar: (vm, _) => Procurar(vm, "xyz")),
        new("pontos", "mercadoria", Pagina: Pagina.EmAberto),
        new("tabelas", "mercadoria", Pagina: Pagina.Tabelas),
        new("preco", "mercadoria", Pagina: Pagina.Preco),
        new("preco-erro", "mercadoria", Pagina: Pagina.Preco, Ajustar: (vm, _) => Digitar(vm.Ferramenta!, f => f.Formulario!.Valor = "mil")),
        new("preco-conta", "cerveja-de-fabrica", Pagina: Pagina.Preco, Ajustar: (vm, _) => AbrirAConta(vm, "precoFinal")),
        new("fornecedores", "mercadoria", Pagina: Pagina.Fornecedores, Ajustar: (vm, _) => Digitar(vm.Ferramenta!, f => ((FornecedoresVM)f).Propostas[1].Preco = "900,00")),
        new("fornecedores-quatro", "mercadoria", Pagina: Pagina.Fornecedores, Ajustar: QuatroPropostas),
        new("so-simples", "simples-comercio", Pagina: Pagina.Simples, Ajustar: (vm, _) => Digitar(vm.Ferramenta!, f => ((SimplesVM)f).Compras = "40.000,00")),
        new("so-simples-sem-conta", "simples-comercio", Pagina: Pagina.Simples, Ajustar: (vm, _) => Digitar(vm.Ferramenta!, f => ((SimplesVM)f).Receita12Meses = "4.000.000,00")),
        new("comparar", "mercadoria", Pagina: Pagina.Comparar),
        new("comparar-regime", "mercadoria", Pagina: Pagina.Comparar, Ajustar: (vm, _) => Digitar(vm.Ferramenta!, f => f.Formulario!.Vendedor = RegimeVendedor.LucroPresumido)),
        new("comparar-mudancas", "mercadoria", Pagina: Pagina.Comparar, Ajustar: (vm, _) => Digitar(vm.Ferramenta!, f =>
        {
            (f.Formulario!.Vendedor, f.Formulario.Valor, f.Hipoteses.Teto) = (RegimeVendedor.LucroPresumido, "900,00", true);
            f.Calcular();
            f.Aba = AbaDaFerramenta.Mudancas;
        })),
        new("comparar-hipoteses", "mercadoria", Pagina: Pagina.Comparar, Ajustar: (vm, _) => vm.Ir(Pagina.Hipoteses)),
        new("empresa", "empresa/loja", Pagina: Pagina.VisaoGeral),
        new("empresa-vendas", "empresa/loja", Pagina: Pagina.Vendas),
        new("empresa-compras", "empresa/loja", Pagina: Pagina.Compras),
        new("empresa-fiscal", "empresa/loja", Pagina: Pagina.Fiscal),
        new("empresa-caixa", "empresa/loja", Pagina: Pagina.Caixa),
        new("empresa-resultado", "empresa/loja", Pagina: Pagina.Resultado),
        new("empresa-conta", "empresa/loja", Pagina: Pagina.Resultado, Ajustar: (vm, _) =>
        {
            vm.Ferramenta!.AbrirConta(vm.Ferramenta.Tabela!.Linhas.SelectMany(l => l.Contas).First(c => c is not null)!);
            vm.Ferramenta.Aba = AbaDaFerramenta.Conta;
        }),
        new("estoque", "empresa/loja", Pagina: Pagina.Estoque),
        new("estoque-lista", "empresa/loja", Pagina: Pagina.Estoque, Ajustar: (vm, _) => ComEstoque(vm)),
        new("maquinas", "empresa/loja", Pagina: Pagina.Estoque, Ajustar: (vm, _) => ComMaquina(vm)),
        new("contratos", "empresa/loja", Pagina: Pagina.Contratos, Ajustar: (vm, _) => ComContrato(vm)),
        new("contratos-erro", "empresa/loja", Pagina: Pagina.Contratos, Ajustar: (vm, _) =>
        {
            ComContrato(vm);
            vm.Empresa.Contratos.Fim = "12/2020";
        }),
        new("contratos-conta", "empresa/loja", Pagina: Pagina.Contratos, Ajustar: (vm, _) =>
        {
            ComContrato(vm);
            vm.Ferramenta!.AbrirConta(vm.Ferramenta.Tabela!.Linhas[^1].Contas.Last(c => c is not null)!);
            vm.Ferramenta.Aba = AbaDaFerramenta.Conta;
        }),
        new("contratos-vazio", "empresa/loja", Pagina: Pagina.Contratos),
        new("cadastros", "mercadoria", Pagina: Pagina.Cadastros, Ajustar: (vm, _) => vm.Cadastros.Colar(CadastroDeExemplo)),
        new("cadastros-vazio", "empresa/loja", Pagina: Pagina.Cadastros),
        new("zoom-200-estoque", "empresa/loja", Pagina: Pagina.Estoque, Zoom: 200, Ajustar: (vm, _) => ComEstoque(vm)),
        new("zoom-200-contratos", "empresa/loja", Pagina: Pagina.Contratos, Zoom: 200, Ajustar: (vm, _) => ComContrato(vm)),
        new("zoom-200-cadastros", "mercadoria", Pagina: Pagina.Cadastros, Zoom: 200, Ajustar: (vm, _) => vm.Cadastros.Colar(CadastroDeExemplo)),
        new("empresa-erro", "empresa/loja", Pagina: Pagina.VisaoGeral, Ajustar: (vm, _) => Digitar(vm.Ferramenta!, f => ((AreaVM)f).Empresa.Repasse = "120")),
        new("empresa-vazia", "mercadoria", Pagina: Pagina.VisaoGeral),
        new("empresa-nova", "mercadoria", Pagina: Pagina.Vendas, Ajustar: (vm, _) => vm.Empresa.Nova()),
        new("importar", "mercadoria", Pagina: Pagina.Importar),
        new("importar-conferir", "mercadoria", Pagina: Pagina.Importar, Ler: true),
        new("importar-falta", "mercadoria", Pagina: Pagina.Importar, Ler: true, Ajustar: (vm, _) =>
        {
            vm.Importar.Resposta = "120";
            vm.Importar.Responder();
            vm.Importar.SoFalta = true;
        }),
        new("importar-atualizar", "empresa/loja", Pagina: Pagina.Importar, Ler: true, Ajustar: (vm, _) =>
        {
            while (vm.Importar.TemPergunta)
            {
                vm.Importar.Pular();
            }
        }),
        new("importar-usada", "mercadoria", Pagina: Pagina.Importar, Ler: true, Ajustar: (vm, _) => vm.Importar.Usar()),
        new("importar-erro", "mercadoria", Pagina: Pagina.Importar, Texto: "|0000|LECF|0012|11222333000181|Empresa de exemplo|"),
        new("zoom-200-importar", "mercadoria", Pagina: Pagina.Importar, Ler: true, Zoom: 200),
        new("zoom-200-importar-fim", "mercadoria", Pagina: Pagina.Importar, Ler: true, Zoom: 200, Ajustar: (_, janela) => Rolar(janela, 1)),
        new("zoom-200-empresa", "empresa/loja", Pagina: Pagina.Vendas, Zoom: 200),
        new("zoom-80", "mercadoria", Zoom: 80),
        new("zoom-110", "mercadoria-para-revenda", Zoom: 110),
        new("zoom-150", "mercadoria", Zoom: 150),
        new("zoom-200", "mercadoria", Zoom: 200),
        new("zoom-200-numeros", "mercadoria", Zoom: 200, Ajustar: (_, janela) => Rolar(janela, 0.5)),
        new("zoom-200-fim", "mercadoria", Zoom: 200, Ajustar: (_, janela) => Rolar(janela, 1)),
        new("zoom-200-busca", "mercadoria", Zoom: 200, Ajustar: (vm, _) => vm.Venda.Formulario.TextoDaBusca = "arroz"),
        new("zoom-200-ir-para", "mercadoria", Zoom: 200, Ajustar: (vm, _) => Procurar(vm, "teto")),
        new("zoom-200-hipoteses", "mercadoria", Zoom: 200, Ajustar: (vm, _) => vm.Ir(Pagina.Hipoteses)),
        new("zoom-200-pontos", "mercadoria", Pagina: Pagina.EmAberto, Zoom: 200),
        new("zoom-200-comparar", "mercadoria", Pagina: Pagina.Comparar, Zoom: 200, Ajustar: (vm, _) => Digitar(vm.Ferramenta!, f => f.Formulario!.Vendedor = RegimeVendedor.LucroPresumido)),
        new("zoom-200-fornecedores", "mercadoria", Pagina: Pagina.Fornecedores, Zoom: 200),
        new("zoom-200-tabelas", "mercadoria", Pagina: Pagina.Tabelas, Zoom: 200),
    ];

    internal const string CadastroDeExemplo = "Produto\tNCM\nTigela de plástico\t3924.10.00\nSabonete em barra\t3401.11.90\nPacote de higiene\t9619.00.00\nLivro infantil\t4901.99.00\nCerveja em lata\t2203.00.00\nArroz branco 5 kg\t1006.30.21\nCaixa organizadora\t\nFeijão do fornecedor novo\t9999.99.99";

    private static void ComEstoque(JanelaVM vm)
    {
        vm.Empresa.ColarEstoque("Item\tNCM\tCusto\tPIS e Cofins\nPanela\t7323.93.00\t48.000,00\t\nArroz branco 5 kg\t1006.30.21\t12.000,00\t0\nTigela de plástico\t3924.10.00\t60.000,00\t".Replace("PIS e Cofins", "Alíquota"));
        vm.Empresa.EmDia();
    }

    private static void ComMaquina(JanelaVM vm)
    {
        ((EstoqueVM)vm.Ferramenta!).NasMaquinas = true;
        vm.Empresa.Bens.Adicionar();
        (vm.Empresa.Bens.Nome, vm.Empresa.Bens.Formulario.Valor) = ("Geladeira de exposição", "10.000,00");
        vm.Empresa.EmDia();
    }

    private static void ComContrato(JanelaVM vm)
    {
        vm.Empresa.Contratos.Adicionar();
        (vm.Empresa.Contratos.Nome, vm.Empresa.Contratos.Formulario.Valor) = ("Manutenção predial", "10.000,00");
        vm.Empresa.EmDia();
    }

    /// <summary>Com um nome, só a tela dele: serve para olhar de novo o que mudou.</summary>
    public static async Task<int> Fazer(string pasta, string? so = null)
    {
        Directory.CreateDirectory(pasta);
        Movimento.Parado = true;
        try
        {
            if (so is null or "componentes")
            {
                await FotografarComponentes(Path.Combine(pasta, "componentes.png"));
            }
            var tabelas = TabelasEmbutidas.Carregar();
            foreach (var escuro in new[] { false, true })
            {
                Tema.Aplicar(Tema.Ler(escuro));
                var tema = escuro ? "escuro" : "claro";
                foreach (var (nome, janela, preparar) in Pequenas(tabelas).Where(p => so is null || so == p.Nome))
                {
                    await FotografarPequena(janela(), preparar, Path.Combine(pasta, $"{nome}-{tema}.png"));
                }
                if (so is null or "menu")
                {
                    await FotografarMenu(tabelas, Path.Combine(pasta, $"menu-{tema}.png"));
                }
                foreach (var (largura, altura, escala) in new[] { (1280, 760, 2), (1024, 640, 1), (1600, 900, 1) })
                {
                    foreach (var tela in Telas.Where(t => so is null || so == t.Nome))
                    {
                        await Fotografar(tela, tabelas, largura, altura, escala, Path.Combine(pasta, $"{tela.Nome}-{tema}-{largura}.png"));
                    }
                }
            }
            return 0;
        }
        catch (Exception e)
        {
            // Sem console, o erro vai para um arquivo ao lado das imagens.
            await File.WriteAllTextAsync(Path.Combine(pasta, "erro.txt"), e.ToString());
            return 1;
        }
    }

    private static async Task FotografarComponentes(string arquivo)
    {
        var mostruario = new Mostruario { Width = 1240 };
        var janela = Ampliada(ForaDaTela.Levar(new Window { Content = new Canvas { Children = { mostruario } } }), 1.5);
        janela.SetResourceReference(Control.FontFamilyProperty, "Letra");
        janela.SetResourceReference(Control.FontSizeProperty, "LetraCorpo");
        janela.Show();
        await janela.Dispatcher.InvokeAsync(mostruario.Posar, DispatcherPriority.ApplicationIdle);
        await janela.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await File.WriteAllBytesAsync(arquivo, Saidas.Png(mostruario, mostruario.ActualWidth, mostruario.ActualHeight, 1.5));
        janela.Close();
    }

    private static (string Nome, Func<Window> Abrir, Func<Window, Task>? Preparar)[] Pequenas(TabelasEmbutidas tabelas) =>
    [
        ("sobre", () => new JanelaSobre(new TabelasVM(tabelas).Data), null),
        ("preferencias", () => new JanelaPreferencias(new JanelaVM(tabelas, new(Path.Combine(Path.GetTempPath(), "SimuladorReforma"))).Arquivo), null),
        // Um arquivo no lugar da pasta: o Windows não deixa gravar ali.
        ("preferencias-sem-pasta", () => new JanelaPreferencias(new JanelaVM(tabelas, new(Path.Combine(Environment.SystemDirectory, "notepad.exe"))).Arquivo), null),
        ("zoom-200-sobre", () => Com(200, () => new JanelaSobre(new TabelasVM(tabelas).Data)), null),
        ("pergunta", () => new JanelaPergunta("Salvar as mudanças em Venda para a Padaria Central.json?"), null),
        ("planilha-colunas", () => Planilha(tabelas), janela => Abrir(janela, PlanilhaDeExemplo)),
        ("planilha-conferir", () => Planilha(tabelas), janela => Abrir(janela, PlanilhaDeExemplo, conferir: true)),
        ("planilha-erro", () => Planilha(tabelas), janela => Abrir(janela, "%PDF-1.7")),
        ("zoom-200-planilha-colunas", () => Com(200, () => Planilha(tabelas)), janela => Abrir(janela, PlanilhaDeExemplo)),
        ("zoom-200-planilha-conferir", () => Com(200, () => Planilha(tabelas)), janela => Abrir(janela, PlanilhaDeExemplo, conferir: true)),
    ];

    private const string PlanilhaDeExemplo = "Loja de exemplo;Vendas de novembro;;;;\nData;Descrição;NCM;Qtde;Valor total;Alíq. ICMS\n"
        + "03/11/2026;Panela de pressão;7323.93.00;40;12.800,00;18%\n04/11/2026;Tigela de plástico;3924.10.00;120;3.600,00;18%\n05/11/2026;Arroz branco 5 kg;1006.30.21;200;5.980,00;7%\n"
        + "10/11/2026;Tigela de plástico;3924.10.00;80;2.400,00;18%\n12/11/2026;Sabonete em barra;3401.11.90;300;1.050,00;18%\n18/11/2026;Caixa organizadora;9999.99.99;25;1.875,00;18%\n"
        + "22/11/2026;Frigideira;7615.10.00;15;a combinar;18%\n;TOTAL;;;27.705,00;\n";

    private static JanelaPlanilha Planilha(TabelasEmbutidas tabelas)
    {
        var vm = new JanelaVM(tabelas);
        vm.Arquivo.Carregar(Exemplo.Ler("empresa/loja"));
        return new(new(vm.Empresa.Vendas.DaPlanilha(), vm.Arquivo.Colunas), _ => null);
    }

    private static async Task Abrir(Window janela, string texto, bool conferir = false)
    {
        var vm = (PlanilhaVM)janela.DataContext;
        await vm.Abrir("vendas-novembro.csv", () => new MemoryStream(Encoding.UTF8.GetBytes(texto)));
        if (conferir)
        {
            await vm.Seguir();
        }
    }

    private static T Com<T>(int zoom, Func<T> abrir)
    {
        Ampliacao.Aplicar(zoom);
        return abrir();
    }

    private static async Task FotografarPequena(Window janela, Func<Window, Task>? preparar, string arquivo)
    {
        Ampliada(ForaDaTela.Levar(janela), 2).Show();
        if (preparar is not null)
        {
            await preparar(janela);
        }
        await janela.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        var raiz = (FrameworkElement)VisualTreeHelper.GetChild(janela, 0);
        await File.WriteAllBytesAsync(arquivo, Saidas.Png(raiz, raiz.ActualWidth, raiz.ActualHeight, 2));
        janela.Close();
        Ampliacao.Aplicar(Ampliacao.Normal);
    }

    /// <summary>Um menu é uma janela à parte: não sai na foto da principal.</summary>
    private static async Task FotografarMenu(TabelasEmbutidas tabelas, string arquivo)
    {
        var pasta = Directory.CreateTempSubdirectory("simulador-").FullName;
        var vm = new JanelaVM(tabelas, new(Path.Combine(pasta, "programa")));
        foreach (var nome in new[] { "Venda antiga.json", "Loja do centro.json", "Frete para a Bahia.json" })
        {
            var caminho = Path.Combine(Directory.CreateDirectory(Path.Combine(pasta, "Simulações")).FullName, nome);
            await File.WriteAllTextAsync(caminho, vm.Venda.ParaSalvar());
            vm.Arquivo.Abrir(caminho);
        }
        File.Delete(vm.Arquivo.Recentes.Caminhos[^1]);
        var janela = ForaDaTela.Levar(new JanelaPrincipal(vm) { Perguntar = _ => false }, 1280, 760);
        janela.Show();
        janela.Empresa.RaiseEvent(new(ButtonBase.ClickEvent));
        foreach (var (item, nome) in new[] { (janela.Exemplos, "menu-exemplos-"), (janela.Recentes, "menu-recentes-") })
        {
            item.IsSubmenuOpen = true;
            await Task.Delay(500);
            await janela.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            await FotografarFlutuante(((Popup)item.Template.FindName("PART_Popup", item)).Child, arquivo.Replace("menu-", nome));
        }
        await FotografarFlutuante(janela.Empresa.ContextMenu!, arquivo);
        janela.Empresa.ContextMenu!.IsOpen = false;
        janela.Close();
        Directory.Delete(pasta, recursive: true);
    }

    // O menu aberto é uma janela à parte, com a sombra em volta.
    private static async Task FotografarFlutuante(Visual parte, string arquivo)
    {
        var inteiro = (FrameworkElement)PresentationSource.FromVisual(parte)!.RootVisual;
        await File.WriteAllBytesAsync(arquivo, Saidas.Png(inteiro, inteiro.ActualWidth, inteiro.ActualHeight, 2));
    }

    private static void Digitar(FerramentaVM ferramenta, Action<FerramentaVM> oQue)
    {
        oQue(ferramenta);
        ferramenta.EmDia();
    }

    private static void AbrirAConta(JanelaVM vm, string linha)
    {
        vm.Ferramenta!.AbrirConta(new("2027-03", [linha]));
        vm.Ferramenta.Aba = AbaDaFerramenta.Conta;
    }

    private static void QuatroPropostas(JanelaVM vm, JanelaPrincipal janela)
    {
        var compra = (FornecedoresVM)vm.Ferramenta!;
        compra.Adicionar();
        compra.Adicionar();
        (compra.Propostas[2].Nome, compra.Propostas[3].Nome) = ("Distribuidora Sul", "Atacado Central de Alimentos");
        compra.EmDia();
        compra.Aba = AbaDaFerramenta.Conta;
        AteOFim(vm, janela);
    }

    private static void AteOFim(JanelaVM vm, JanelaPrincipal janela) => janela.Conteudo.Dentro<ScrollViewer>().First(r => r.Name == "RolagemDoFormulario").ScrollToEnd();

    private static void Rolar(JanelaPrincipal janela, double parte)
    {
        var rolagem = janela.Conteudo.Dentro<ScrollViewer>().First(r => r.Name == "Rolagem");
        rolagem.ScrollToVerticalOffset(rolagem.ScrollableHeight * parte);
    }

    private static void Procurar(JanelaVM vm, string texto)
    {
        vm.IrPara.Aberto = true;
        vm.IrPara.Texto = texto;
    }

    /// <summary>A letra é medida como em uma tela de alta densidade.</summary>
    private static T Ampliada<T>(T janela, double escala)
        where T : Window
    {
        TextOptions.SetTextFormattingMode(janela, escala > 1 || Ampliacao.Atual != 1 ? TextFormattingMode.Ideal : TextFormattingMode.Display);
        janela.UseLayoutRounding = true;
        return janela;
    }

    private static async Task Fotografar(Tela tela, TabelasEmbutidas tabelas, int largura, int altura, int escala, string arquivo)
    {
        var lembranca = tela.DepoisDeUmaQueda ? Directory.CreateTempSubdirectory("simulador-").FullName : null;
        if (lembranca is not null)
        {
            var antes = new JanelaVM(tabelas, new(lembranca));
            antes.Venda.Formulario.Valor = "2.500,00";
            antes.Arquivo.Proteger();
            antes.Arquivo.Cair();
        }
        var janelaVm = new JanelaVM(tabelas, new(lembranca));
        var vm = janelaVm.Venda;
        janelaVm.Preferencias.Zoom = tela.Zoom;
        Ampliacao.Aplicar(tela.Zoom);
        if (!janelaVm.Arquivo.Carregar(Exemplo.Ler(tela.Exemplo!)))
        {
            throw new InvalidDataException($"O exemplo {tela.Exemplo} não abriu.");
        }
        var salvo = vm.ParaSalvar();
        vm.Periodo = tela.Periodo ?? vm.Periodo;
        var janela = Ampliada(ForaDaTela.Levar(new JanelaPrincipal(janelaVm) { Perguntar = _ => false }, largura, altura), escala);
        vm.Aba = tela.Aba;
        janelaVm.Ir(tela.Pagina);
        janela.Show();
        await janela.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        vm.Calcular();
        if (vm.ParaSalvar() != salvo)
        {
            throw new InvalidDataException($"A janela mudou a venda do exemplo {tela.Exemplo} ao abrir.");
        }
        if (tela.Ler || tela.Texto is not null)
        {
            await (tela.Texto is { } texto ? janelaVm.Importar.Ler("ecf.txt", () => new MemoryStream(Encoding.Latin1.GetBytes(texto))) : janelaVm.Importar.LerExemplo());
            await janela.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        }
        tela.Ajustar?.Invoke(janelaVm, janela);
        await janela.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await File.WriteAllBytesAsync(arquivo, Saidas.Png(janela.Raiz, janela.Raiz.ActualWidth, janela.Raiz.ActualHeight, escala));
        if (tela.Nome == "mercadoria" && escala == 2)
        {
            await File.WriteAllBytesAsync(arquivo.Replace("mercadoria", "grafico-exportado"), Saidas.Grafico(janelaVm, 2));
        }
        janela.Close();
        if (lembranca is not null)
        {
            Directory.Delete(lembranca, recursive: true);
        }
    }
}
