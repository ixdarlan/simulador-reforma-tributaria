using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.Parametros;

namespace Simulador.App;

/// <summary>Passa por todas as telas nos dois temas e guarda uma imagem de cada. As do README saem daqui.</summary>
internal static class Capturas
{
    private sealed record Tela(string Nome, string? Exemplo = null, string? Periodo = null, Pagina Pagina = Pagina.UmaVenda, Aba Aba = Aba.Impostos, Action<JanelaVM, JanelaPrincipal>? Ajustar = null);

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
        new("memoria", "mercadoria", Aba: Aba.Conta, Ajustar: (_, j) => Dentro<ListBox>(j.Conteudo).First(l => l.Name is "ListaDaMemoria" or "ListaAoLado").SelectedIndex = 1),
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
        new("pontos", "mercadoria", Pagina: Pagina.EmAberto),
        new("tabelas", "mercadoria", Pagina: Pagina.Tabelas),
    ];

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
                if (so is null or "sobre")
                {
                    await FotografarSobre(new TabelasVM(tabelas).Data, Path.Combine(pasta, $"sobre-{tema}.png"));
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
        var janela = Escondida(new Window { Content = new Canvas { Children = { mostruario } } }, 1.5);
        janela.SetResourceReference(Control.FontFamilyProperty, "Letra");
        janela.SetResourceReference(Control.FontSizeProperty, "LetraCorpo");
        janela.Show();
        await janela.Dispatcher.InvokeAsync(mostruario.Posar, DispatcherPriority.ApplicationIdle);
        await janela.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await File.WriteAllBytesAsync(arquivo, Saidas.Png(mostruario, mostruario.ActualWidth, mostruario.ActualHeight, 1.5));
        janela.Close();
    }

    private static async Task FotografarSobre(DateOnly tabelas, string arquivo)
    {
        var janela = Escondida(new JanelaSobre(tabelas), 2);
        janela.Show();
        await janela.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await File.WriteAllBytesAsync(arquivo, Saidas.Png(janela.Raiz, janela.Raiz.ActualWidth, janela.Raiz.ActualHeight, 2));
        janela.Close();
    }

    private static void AteOFim(JanelaVM vm, JanelaPrincipal janela) => Dentro<ScrollViewer>(janela.Conteudo).First(r => r.Name == "RolagemDoFormulario").ScrollToEnd();

    private static IEnumerable<T> Dentro<T>(DependencyObject raiz)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(raiz); i++)
        {
            var filho = VisualTreeHelper.GetChild(raiz, i);
            if (filho is T achado)
            {
                yield return achado;
            }
            foreach (var neto in Dentro<T>(filho))
            {
                yield return neto;
            }
        }
    }

    /// <summary>Longe da tela, sem ícone na barra e sem tomar o foco de quem está usando o computador.</summary>
    private static T Escondida<T>(T janela, double escala)
        where T : Window
    {
        (janela.WindowStartupLocation, janela.Left, janela.Top) = (WindowStartupLocation.Manual, -4000, 0);
        (janela.ShowInTaskbar, janela.ShowActivated) = (false, false);
        // Ampliada, a letra é medida como em uma tela de alta densidade.
        TextOptions.SetTextFormattingMode(janela, escala > 1 ? TextFormattingMode.Ideal : TextFormattingMode.Display);
        janela.UseLayoutRounding = true;
        return janela;
    }

    private static async Task Fotografar(Tela tela, TabelasEmbutidas tabelas, int largura, int altura, int escala, string arquivo)
    {
        var janelaVm = new JanelaVM(tabelas);
        var vm = janelaVm.Venda;
        using (var exemplo = typeof(Capturas).Assembly.GetManifestResourceStream($"exemplos/{tela.Exemplo}.json")!)
        using (var leitor = new StreamReader(exemplo))
        {
            if (!vm.Abrir(await leitor.ReadToEndAsync()))
            {
                throw new InvalidDataException($"O exemplo {tela.Exemplo} não abriu.");
            }
        }
        var salvo = vm.ParaSalvar();
        vm.Periodo = tela.Periodo ?? vm.Periodo;
        var janela = Escondida(new JanelaPrincipal(janelaVm) { Width = largura, Height = altura }, escala);
        vm.Aba = tela.Aba;
        janelaVm.Ir(tela.Pagina);
        janela.Show();
        await janela.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        vm.Calcular();
        if (vm.ParaSalvar() != salvo)
        {
            throw new InvalidDataException($"A janela mudou a venda do exemplo {tela.Exemplo} ao abrir.");
        }
        tela.Ajustar?.Invoke(janelaVm, janela);
        await janela.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await File.WriteAllBytesAsync(arquivo, Saidas.Png(janela.Raiz, janela.Raiz.ActualWidth, janela.Raiz.ActualHeight, escala));
        if (tela.Nome == "mercadoria" && escala == 2)
        {
            await File.WriteAllBytesAsync(arquivo.Replace("mercadoria", "grafico-exportado"), Saidas.Grafico(vm, 2));
        }
        janela.Close();
    }
}
