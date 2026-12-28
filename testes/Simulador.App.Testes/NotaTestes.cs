using System.Diagnostics;
using System.IO;
using System.Windows.Controls;
using System.Windows.Threading;
using Simulador.App.Controles;
using Simulador.App.Paginas;
using Simulador.App.Telas;
using Simulador.Testes.Notas;

namespace Simulador.App.Testes;

/// <summary>A página Nota fiscal na janela de verdade, com um XML inventado.</summary>
public sealed class NotaTestes : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("simulador-").FullName;

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private static string Limpo(string texto) => texto.Replace("\u2060", "").Replace('\u00A0', ' ');

    private static void Esperar(Task tarefa)
    {
        var relogio = Stopwatch.StartNew();
        while (!tarefa.IsCompleted)
        {
            Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(30), "Demorou demais.");
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
        }
        tarefa.GetAwaiter().GetResult();
        Palco.Assentar();
    }

    private string Gravar(string nome, string conteudo)
    {
        var caminho = Path.Combine(_pasta, nome);
        File.WriteAllText(caminho, conteudo);
        return caminho;
    }

    private string Panela() => Gravar("nota.xml", XmlDeTeste.Nota(XmlDeTeste.Item()));

    [Theory]
    [InlineData(1280)]
    [InlineData(1024)]
    public void A_nota_aparece_hoje_e_em_cada_periodo(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        vm.IrAPagina(Pagina.Nota);
        Esperar(vm.Nota.Abrir(Panela()));

        var pagina = Palco.Dentro<PaginaNota>(janela.Conteudo).Single();
        // Fora do menu lateral, como Importar: um item a mais esconderia o cartão da transição.
        Assert.Equal("Nota fiscal", vm.Titulo);
        Assert.DoesNotContain(vm.Menu, i => i.Pagina == Pagina.Nota);
        Assert.Equal("Total da nota: R$ 600,00. Itens na conta: R$ 600,00.", Limpo(vm.Nota.Fechamento));
        Assert.Equal(["Preço de cada item", "Imposto em cada item"], vm.Nota.Quadros.Select(q => q.Titulo));
        Assert.Equal(2, Palco.Dentro<TabelaNaTela>(pagina).Count());

        // Uma empresa como cliente toma crédito: aparece o que ela paga de verdade.
        vm.Nota.Comprador = 1;
        Esperar(vm.Nota.Conta);
        Assert.Equal("Para quem compra, na nota inteira", vm.Nota.Quadros[^1].Titulo);
    });

    [Fact]
    public void Trocar_uma_hipotese_refaz_a_conta() => Palco.Abrir(1280, (vm, _) =>
    {
        vm.IrAPagina(Pagina.Nota);
        Esperar(vm.Nota.Abrir(Panela()));
        var antes = vm.Nota.Quadros[0].Linhas[0].Celulas[^1];

        vm.Venda.Hipoteses.SegurarPreco = true;
        Esperar(vm.Nota.Conta);

        Assert.NotEqual(antes, vm.Nota.Quadros[0].Linhas[0].Celulas[^1]);
        Assert.Equal(Pagina.Nota, vm.Pagina);
    });

    [Fact]
    public void Soltar_o_xml_abre_a_pagina_e_nao_entra_nos_recentes() => Palco.Abrir(1280, (vm, _) =>
    {
        vm.Arquivo.Soltar([Panela()]);
        Esperar(vm.Nota.Conta);

        Assert.Equal((Pagina.Nota, true), (vm.Pagina, vm.Nota.TemNota));
        Assert.Empty(vm.Arquivo.Recentes.Caminhos);
    });

    [Fact]
    public void O_raio_x_aparece_antes_das_perguntas_e_some_com_a_nota() => Palco.Abrir(1024, (vm, janela) =>
    {
        vm.IrAPagina(Pagina.Nota);
        var xml = XmlDeTeste.Nota(XmlDeTeste.Item(outros: XmlDeTeste.IbsCbs(valorCbs: 9)));

        Esperar(vm.Nota.Abrir(Gravar("raiox.xml", xml)));

        var pagina = Palco.Dentro<PaginaNota>(janela.Conteudo).Single();
        Assert.Equal("1 ponto para olhar. Itens com os campos da reforma: 1 de 1.", pagina.ResumoDoRaioX.Text);
        Assert.StartsWith("Difere, item 1. Valor da CBS.", Assert.Single(vm.Nota.RaioX).Frase);
        Assert.True(pagina.RaioX.IsVisible);
        Assert.True(pagina.RaioX.TranslatePoint(new(), pagina).Y < pagina.Perguntas.TranslatePoint(new(), pagina).Y);

        Esperar(vm.Nota.Abrir(Gravar("outro.xml", "<a/>")));
        Assert.Empty(vm.Nota.RaioX);
        Assert.False(pagina.RaioX.IsVisible);
    });

    [Fact]
    public void Nota_denegada_diz_o_motivo_e_nao_mostra_conta() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.IrAPagina(Pagina.Nota);
        Esperar(vm.Nota.Abrir(Panela()));

        Esperar(vm.Nota.Abrir(Gravar("denegada.xml", XmlDeTeste.Nota(XmlDeTeste.Item(), situacao: "302"))));

        var pagina = Palco.Dentro<PaginaNota>(janela.Conteudo).Single();
        Assert.Equal(
            (false, "A Sefaz denegou o uso desta nota (protocolo 302): ela não vale, e a conta não é feita."),
            (vm.Nota.TemNota, vm.Nota.Erro));
        Assert.True(pagina.Erro.IsVisible);
        Assert.Empty(vm.Nota.Quadros);
        Assert.Empty(vm.Nota.RaioX);
    });

    [Fact]
    public void O_que_nao_e_nota_diz_o_motivo_e_nao_deixa_a_anterior() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.IrAPagina(Pagina.Nota);
        Esperar(vm.Nota.Abrir(Panela()));

        Esperar(vm.Nota.Abrir(Gravar("outro.xml", "<a/>")));

        var pagina = Palco.Dentro<PaginaNota>(janela.Conteudo).Single();
        Assert.Equal((false, "Este arquivo não é o XML de uma NF-e."), (vm.Nota.TemNota, vm.Nota.Erro));
        Assert.True(pagina.Erro.IsVisible);
        Assert.Empty(Palco.Dentro<TabelaNaTela>(pagina));
    });

    [Fact]
    public void Abrir_planilha_com_o_XML_oferece_abrir_a_nota() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.NovaEmpresa();
        var caminho = Panela();
        var renomeado = Gravar("nota.csv", File.ReadAllText(caminho));
        janela.Mostrar = j =>
        {
            var p = (PlanilhaVM)j.DataContext;
            Esperar(Task.Delay(200));
            Assert.Equal((true, false), (p.EhNota, p.EhSped));
            p.IrParaNota();
        };
        vm.Ir(Pagina.Vendas);
        vm.Arquivo.Soltar([renomeado]);
        Palco.Assentar();
        Esperar(vm.Nota.Conta);

        Assert.Equal((Pagina.Nota, true), (vm.Pagina, vm.Nota.TemNota));
    });

    [Fact]
    public void Sem_a_receita_de_quem_e_do_Simples_a_pagina_pede() => Palco.Abrir(1280, (vm, janela) =>
    {
        var xml = XmlDeTeste.Nota(XmlDeTeste.Item(icms: "<ICMSSN102><CSOSN>102</CSOSN></ICMSSN102>"), crt: 1);
        vm.IrAPagina(Pagina.Nota);
        Esperar(vm.Nota.Abrir(Gravar("simples.xml", xml)));
        Assert.Equal("Falta dizer a receita de quem emitiu nos últimos 12 meses.", vm.Nota.Falta);
        Assert.Empty(vm.Nota.Quadros);

        var campo = Palco.Dentro<TextBox>(janela.Conteudo).Single();
        campo.Text = "600.000,00";
        Esperar(vm.Nota.Conta);

        Assert.Equal("", vm.Nota.Falta);
        Assert.NotEmpty(vm.Nota.Quadros);
    });
}
