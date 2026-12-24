using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.Parametros;

namespace Simulador.App;

/// <summary>Passa por todas as telas nos dois temas e guarda uma imagem de cada. As do README saem daqui.</summary>
internal static class Capturas
{
    private sealed record Tela(string Nome, string? Exemplo = null, string? Periodo = null, int Aba = 0, Action<JanelaPrincipal, SimuladorVM>? Ajustar = null);

    private static readonly Tela[] Telas =
    [
        new("mercadoria", "mercadoria"),
        new("servico", "servico"),
        new("simples", "simples-comercio", "2033", Aba: 1),
        new("cerveja", "cerveja-de-fabrica"),
        new("governo", "venda-ao-governo", "2033"),
        new("cesta-basica", "arroz"),
        new("nao-coberto", "combustivel"),
        new("comprador", "mercadoria-para-revenda", "2033", Aba: 1),
        new("memoria", "mercadoria", Aba: 2, Ajustar: (j, _) => j.ListaDaMemoria.SelectedIndex = 1),
        new("em-aberto", "servico", "2033", Aba: 3),
        new("todos-os-periodos", "mercadoria", Ajustar: (_, vm) => vm.TodosOsPeriodos = true),
        new("segurando-o-preco", "servico-segurando-o-preco", "2033"),
        new("entre-estados", "mercadoria-entre-estados", Ajustar: (j, _) => j.RolagemDoFormulario.ScrollToEnd()),
        new("frete", "frete-entre-estados", Ajustar: (j, _) => j.RolagemDoFormulario.ScrollToEnd()),
        new("internet", "internet", "2033", Aba: 3, Ajustar: (j, _) => j.RolagemDoFormulario.ScrollToEnd()),
        new("aluguel", "aluguel-de-imovel", Aba: 2, Ajustar: (j, _) => j.RolagemDoFormulario.ScrollToEnd()),
        new("busca", "mercadoria", Ajustar: (_, vm) => vm.Formulario.TextoDaBusca = "arroz"),
        new("erro", "mercadoria", Ajustar: (_, vm) =>
        {
            vm.Formulario.Valor = "mil";
            vm.Calcular();
        }),
        new("hipoteses", "mercadoria", "2033", Ajustar: (_, vm) =>
        {
            vm.Hipoteses.Outra = true;
            vm.Calcular();
            vm.Painel = Painel.Hipoteses;
        }),
        new("tabelas", "mercadoria", Ajustar: (_, vm) => vm.Painel = Painel.Tabelas),
        new("sobre", "mercadoria", Ajustar: (_, vm) => vm.Painel = Painel.Sobre),
    ];

    public static async Task<int> Fazer(string pasta)
    {
        Directory.CreateDirectory(pasta);
        try
        {
            var tabelas = TabelasEmbutidas.Carregar();
            foreach (var escuro in new[] { false, true })
            {
                Tema.Aplicar(Tema.Ler(escuro));
                foreach (var (largura, altura) in new[] { (1280, 760), (1024, 640) })
                {
                    foreach (var tela in Telas)
                    {
                        await Fotografar(tela, tabelas, largura, altura, Path.Combine(pasta, $"{tela.Nome}-{(escuro ? "escuro" : "claro")}-{largura}.png"));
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

    private static async Task Fotografar(Tela tela, TabelasEmbutidas tabelas, int largura, int altura, string arquivo)
    {
        var vm = new SimuladorVM(tabelas);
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
        var janela = new JanelaPrincipal(vm)
        {
            Width = largura,
            Height = altura,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -4000,
            Top = 0,
            ShowInTaskbar = false,
            ShowActivated = false,
        };
        janela.Show();
        janela.Abas.SelectedIndex = tela.Aba;
        await janela.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        vm.Calcular();
        if (vm.ParaSalvar() != salvo)
        {
            throw new InvalidDataException($"A janela mudou a venda do exemplo {tela.Exemplo} ao abrir.");
        }
        tela.Ajustar?.Invoke(janela, vm);
        await janela.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await File.WriteAllBytesAsync(arquivo, JanelaPrincipal.Png(janela.Raiz, janela.Raiz.ActualWidth, janela.Raiz.ActualHeight, largura > 1100 ? 2 : 1));
        if (tela.Nome == "mercadoria" && largura > 1100)
        {
            await File.WriteAllBytesAsync(arquivo.Replace("mercadoria", "grafico-exportado"), janela.ImagemDoGrafico(2));
        }
        janela.Close();
    }
}
