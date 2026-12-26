using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Controles;
using Simulador.App.Telas;
using Simulador.App.Temas;

namespace Simulador.App.Testes;

/// <summary>O que um leitor de tela recebe da janela, pela mesma árvore que o Windows entrega a ele.</summary>
public partial class LeitorTestes
{
    [Theory]
    [InlineData(1280)]
    [InlineData(1600)]
    public void Todo_controle_tem_nome_e_nenhum_tem_texto_interno(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        var problemas = new List<string>();
        foreach (var exemplo in Exemplo.Todos)
        {
            vm.Arquivo.Abrir(exemplo);
            foreach (var aba in Enum.GetValues<Aba>())
            {
                vm.Venda.Aba = aba;
                Conferir($"{exemplo.Arquivo}, {aba}");
            }
        }
        vm.Venda.Formulario.TextoDaBusca = "arroz";
        Conferir("busca");
        vm.Venda.Formulario.TextoDaBusca = "arroz ";
        Conferir("a mesma busca");
        vm.Venda.Formulario.Valor = "mil";
        Conferir("erro");
        vm.IrPara.Aberto = true;
        vm.IrPara.Texto = "2027";
        Conferir("ir para");
        vm.IrPara.Aberto = false;
        foreach (var pagina in new[] { Pagina.Comparar, Pagina.Preco, Pagina.Fornecedores, Pagina.Simples, Pagina.EmAberto, Pagina.Tabelas, Pagina.Hipoteses })
        {
            vm.Ir(pagina);
            Conferir(pagina.ToString());
        }
        Assert.True(problemas.Count == 0, string.Join('\n', problemas.DistinctBy(p => p[p.IndexOf(": ")..])));

        void Conferir(string onde)
        {
            Palco.Assentar();
            var lidos = Tudo(janela).ToHashSet();
            // Onde o Tab para e o leitor de tela não chega, a pessoa ouve só o nome da janela.
            problemas.AddRange(Palco.Dentro<UIElement>(janela).Where(p => p.Focusable && p.IsVisible && p.IsEnabled && KeyboardNavigation.GetIsTabStop(p))
                .Where(p => UIElementAutomationPeer.CreatePeerForElement(p) is not { } peer || !(lidos.Contains(peer) || peer.EventsSource is { } item && lidos.Contains(item)))
                .Select(p => $"{onde}: {p.GetType().Name} {AutomationProperties.GetName(p)} recebe o foco e não é lido"));
            problemas.AddRange(Palco.Dentro<TextBlock>(janela).Where(t => t.IsVisible).SelectMany(t => t.Inlines).OfType<Hyperlink>()
                .Where(l => !lidos.Contains(ContentElementAutomationPeer.CreatePeerForElement(l)))
                .Select(l => $"{onde}: o link {((Run)l.Inlines.FirstInline).Text} recebe o foco e não é lido"));
            // Uma conta igual refaz as listas com linhas iguais. O WPF reaproveita a leitura da linha antiga e, sem ela na memória, o leitor de tela recebe um erro.
            vm.Venda.Calcular();
            Palco.Assentar();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            problemas.AddRange(Tudo(janela).Where(p => p.IsControlElement()).Select(p => Problema(p)).OfType<string>().Select(p => $"{onde}: {p}"));
        }
    });

    [Fact]
    public void Achado_da_busca_e_tributacao_sao_lidos_com_nome_e_regra() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Venda.Formulario.TextoDaBusca = "arroz";
        Palco.Assentar();
        var entrada = EntradaTestes.Entrada(janela);
        Assert.Contains("Arroz branco ou parboilizado, 1006.30, sem CBS e IBS", Nomes(entrada.Achados));
        vm.Venda.Formulario.Produto = vm.Venda.Formulario.Achados[0];
        entrada.Tributacao.IsDropDownOpen = true;
        Palco.Assentar();
        Assert.Contains(Nomes(entrada.Tributacao), n => n.StartsWith("Integral. "));
        entrada.Tributacao.IsDropDownOpen = false;
    });

    /// <summary>A mesma ordem do Tab: o que a pessoa preenche, e depois a resposta.</summary>
    [Fact]
    public void Entrada_vem_antes_do_resultado_e_a_acao_da_aba_aparece() => Palco.Abrir(1280, (vm, janela) =>
    {
        var nomes = EmOrdem(UIElementAutomationPeer.CreatePeerForElement(janela)).Select(p => p.GetName()).ToList();
        Assert.InRange(nomes.IndexOf("Valor em reais"), 0, nomes.IndexOf("Quem fica com a diferença de imposto"));
        Assert.InRange(nomes.IndexOf("Ver todos os períodos"), nomes.IndexOf("Detalhes do resultado"), nomes.Count);
    });

    [Fact]
    public void Trocar_um_ponto_deixa_o_foco_no_que_esta_na_tela() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Arquivo.Abrir(Exemplo.Todos.First(e => e.Arquivo == "mercadoria-para-revenda"));
        vm.Ir(Pagina.EmAberto);
        Palco.Assentar();
        foreach (var ponto in new[] { "A1", "A9", "A4" })
        {
            var botao = Modelos.BotaoDo(ponto, janela)!;
            botao.Focus();
            botao.RaiseEvent(new(ButtonBase.ClickEvent));
            Esperar(0.6);
            var foco = (Button)FocusManager.GetFocusedElement(janela);
            Assert.Equal(ponto, foco.Tag);
            Assert.Same(janela, Window.GetWindow(foco));
        }
    });

    private static IEnumerable<AutomationPeer> EmOrdem(AutomationPeer p) => (p.GetChildren() ?? []).SelectMany(EmOrdem).Prepend(p);

    /// <summary>Fechada, a caixa diz o que está escolhido, e não só o nome do campo.</summary>
    [Fact]
    public void Caixa_fechada_diz_o_que_esta_escolhido() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Arquivo.Abrir(Exemplo.Todos.First(e => e.Arquivo == "arroz"));
        Palco.Assentar();
        foreach (var caixa in Palco.Dentro<ComboBox>(EntradaTestes.Entrada(janela)).Where(c => c.IsVisible))
        {
            Assert.NotEqual("", AutomationProperties.GetItemStatus(caixa));
            Assert.DoesNotContain("{", AutomationProperties.GetItemStatus(caixa));
        }
        Assert.Equal("Sem CBS e IBS", AutomationProperties.GetItemStatus(EntradaTestes.Entrada(janela).Tributacao));
    });

    [Fact]
    public void Resposta_nova_e_dita_uma_vez_quando_a_pessoa_para() => Palco.Abrir(1280, (vm, janela) =>
    {
        var ditas = Ouvir(() =>
        {
            vm.Venda.Formulario.Valor = "2.000,00";
            Esperar(0.4);
            vm.Venda.Formulario.Valor = "3.000,00";
            Esperar(1.3);
            vm.Venda.Calcular();
            Esperar(1.3);
        });
        Assert.Equal([vm.Venda.Resposta], ditas);
        Assert.Equal(["Mostrando a última conta certa. Corrija o campo Valor."], Ouvir(() =>
        {
            vm.Venda.Formulario.Valor = "mil";
            Esperar(1.3);
        }));
    });

    [Fact]
    public void Recado_e_busca_vazia_sao_ditos() => Palco.Abrir(1280, (vm, janela) =>
    {
        Assert.Contains("Exemplo aberto: " + Exemplo.Todos[0].Nome + ".", Ouvir(() => vm.Arquivo.Abrir(Exemplo.Todos[0])));
        Assert.Contains(Ouvir(() =>
        {
            vm.Venda.Formulario.TextoDaBusca = "xyzxyz";
            Esperar(1.3);
        }), f => f.StartsWith("Não achei"));
        Assert.Contains(Ouvir(() =>
        {
            vm.Venda.Formulario.TextoDaBusca = "arroz";
            Esperar(1.3);
        }), f => f.EndsWith("na lista. Seta para baixo para escolher"));
    });

    private static string[] Ouvir(Action fazer)
    {
        var ditas = new List<string>();
        Leitor.Disse += ditas.Add;
        try
        {
            fazer();
            Palco.Assentar();
        }
        finally
        {
            Leitor.Disse -= ditas.Add;
        }
        return [.. ditas];
    }

    private static void Esperar(double segundos)
    {
        var quadro = new DispatcherFrame();
        var relogio = new DispatcherTimer(TimeSpan.FromSeconds(segundos), DispatcherPriority.ApplicationIdle, (_, _) => quadro.Continue = false, Dispatcher.CurrentDispatcher);
        Dispatcher.PushFrame(quadro);
        relogio.Stop();
    }

    private static string? Problema(AutomationPeer p)
    {
        if (p is ItemAutomationPeer { Item: null } perdido)
        {
            return $"linha perdida em {perdido.ItemsControlAutomationPeer.Owner}";
        }
        var (nome, tipo) = (p.GetName() ?? "", p.GetAutomationControlType());
        return Interno().IsMatch(nome + p.GetHelpText() + p.GetItemStatus()) ? $"{tipo} com texto interno: {nome}"
            : p.IsKeyboardFocusable() && nome.Length == 0 ? $"{tipo} {p.GetAutomationId()} sem nome"
            : null;
    }

    private static IEnumerable<string> Nomes(Control quem) => Tudo(quem).Select(p => p.GetName());

    private static IEnumerable<AutomationPeer> Tudo(Control quem)
    {
        var pilha = new Stack<AutomationPeer>([UIElementAutomationPeer.CreatePeerForElement(quem)]);
        while (pilha.TryPop(out var peer))
        {
            yield return peer;
            // Com um leitor de tela aberto, o Windows pede a lista de novo a cada mudança.
            peer.ResetChildrenCache();
            foreach (var filho in peer.GetChildren() ?? [])
            {
                pilha.Push(filho);
            }
        }
    }

    [GeneratedRegex(@"\{ |Simulador\.|System\.")]
    private static partial Regex Interno();
}
