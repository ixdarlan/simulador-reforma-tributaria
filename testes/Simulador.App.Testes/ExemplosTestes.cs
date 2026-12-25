using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Simulador.App.Paginas;
using Simulador.App.Telas;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Testes;

/// <summary>O que a pessoa faz com o que já vem pronto, com um arquivo solto na janela e com uma venda sem conta.</summary>
public sealed class ExemplosTestes
{
    private static readonly TabelasEmbutidas Tabelas = TabelasEmbutidas.Carregar();

    private static JanelaVM Nova() => new(Tabelas);

    [Fact]
    public void Todo_exemplo_tem_nome_de_gente_e_abre()
    {
        var pasta = Path.GetDirectoryName(Caminho("mercadoria"))!;
        Assert.Equal(Directory.GetFiles(pasta, "*.json").Select(Path.GetFileNameWithoutExtension).Order(), Exemplo.Todos.Select(e => e.Arquivo).Order());
        Assert.Equal(Exemplo.Todos.Count, Exemplo.Todos.Select(e => e.Nome).Distinct().Count());
        foreach (var exemplo in Exemplo.Todos)
        {
            Assert.DoesNotMatch("[-_/.]|json", exemplo.Nome);
            var vm = Nova();
            vm.Ir(Pagina.Tabelas);
            vm.Arquivo.Abrir(exemplo);
            Assert.Equal(ArquivoDeCaso.Ler(ResultadoTestes.Ler(exemplo.Arquivo), Tabelas), vm.Venda.Caso);
            // Exemplo não é arquivo da pessoa: fechar sem mexer não pergunta nada, e salvar pede um lugar.
            Assert.Equal((false, null, Pagina.UmaVenda, $"Exemplo aberto: {exemplo.Nome}."), (vm.Arquivo.TemMudancas, vm.Arquivo.Caminho, vm.Pagina, vm.Arquivo.Recado));
        }
    }

    [Fact]
    public void Menu_tem_os_exemplos() => Palco.Abrir(1280, (vm, janela) =>
    {
        Assert.Equal(Exemplo.Todos, janela.Exemplos.ItemsSource);
        janela.Empresa.RaiseEvent(new(ButtonBase.ClickEvent));
        janela.Exemplos.IsSubmenuOpen = true;
        Palco.Assentar();
        var item = (MenuItem)janela.Exemplos.ItemContainerGenerator.ContainerFromIndex(4);
        Assert.Equal(Exemplo.Todos[4].Nome, item.Header);
        item.RaiseEvent(new(MenuItem.ClickEvent));
        Palco.Assentar();
        Assert.Equal($"Exemplo aberto: {Exemplo.Todos[4].Nome}.", vm.Arquivo.Recado);
        janela.Empresa.ContextMenu!.IsOpen = false;
    });

    /// <summary>Quem digita "cerveja" quer pôr cerveja na venda, e não perder a venda para o exemplo da cerveja.</summary>
    [Fact]
    public void Ir_para_so_traz_exemplo_quando_a_pessoa_pede()
    {
        var vm = Nova();
        Assert.All(new[] { "cerveja", "e", "ex" }, texto => Assert.DoesNotContain(vm.IrPara.Buscar(texto), d => d.Grupo == "Exemplos"));
        Assert.Equal(IrParaVM.Maximo, vm.IrPara.Buscar("exemplo").Count(d => d.Grupo == "Exemplos"));
        var cerveja = Assert.Single(vm.IrPara.Buscar("exemplo cerveja"));
        Assert.Equal(("Cerveja, da fábrica para o mercado", "Exemplos"), (cerveja.Titulo, cerveja.Grupo));
        cerveja.Ir();
        Assert.Equal("cerveja", vm.Venda.Operacao!.CategoriaDoSeletivo);
    }

    /// <summary>O campo de texto recusa arquivo por conta própria: a janela precisa responder antes dele.</summary>
    [Fact]
    public void Arquivo_solto_em_qualquer_lugar_da_janela_abre() => Palco.Abrir(1280, (vm, janela) =>
    {
        Assert.True(janela.AllowDrop);
        var campo = Palco.Dentro<EntradaDaVenda>(janela.Conteudo).Single().CampoValor;
        var arquivos = new DataObject(DataFormats.FileDrop, new[] { Caminho("servico") });
        var porCima = Arrastar(campo, arquivos, DragDrop.PreviewDragOverEvent);
        Assert.Equal((DragDropEffects.Copy, true), (porCima.Effects, porCima.Handled));
        Arrastar(campo, arquivos, DragDrop.PreviewDropEvent);
        Assert.Equal(("servico.json", true), (vm.Arquivo.Nome, vm.Venda.Formulario.Servico));

        // Texto arrastado continua com o campo.
        Assert.False(Arrastar(campo, new DataObject(DataFormats.UnicodeText, "12"), DragDrop.PreviewDragOverEvent).Handled);
    });

    [Fact]
    public void Soltar_o_que_nao_e_simulacao_explica()
    {
        var pasta = Directory.CreateTempSubdirectory("simulador-");
        string Novo(string nome, string conteudo)
        {
            var caminho = Path.Combine(pasta.FullName, nome);
            File.WriteAllText(caminho, conteudo);
            return caminho;
        }
        var vm = Nova();
        var antes = vm.Venda.Caso;
        vm.Arquivo.Soltar([Novo("ECD.txt", "|0000|LECD|01012025|31122025|Loja Inventada|\r\n")]);
        Assert.Equal("Este arquivo é um SPED, e o programa ainda não lê SPED. A simulação atual foi mantida.", vm.Arquivo.Recado);
        vm.Arquivo.Soltar([Novo("foto.png", "não é")]);
        Assert.Equal(ArquivoDeCaso.NaoAbriu, vm.Arquivo.Recado);
        vm.Arquivo.Recado = "";
        vm.Arquivo.Soltar([pasta.FullName]);
        Assert.Equal(ArquivoDeCaso.NaoAbriu, vm.Arquivo.Recado);
        vm.Arquivo.Soltar([]);
        Assert.Equal(antes, vm.Venda.Caso);

        // Entre vários, abre a simulação e diz que é uma por vez.
        vm.Arquivo.Soltar([Path.Combine(pasta.FullName, "foto.png"), Caminho("arroz"), Caminho("servico")]);
        Assert.Equal(("arroz.json", "Abri só arroz.json: cabe uma simulação por vez."), (vm.Arquivo.Nome, vm.Arquivo.Recado));
        pasta.Delete(recursive: true);
    }

    [Theory]
    [InlineData(1024)]
    [InlineData(1280)]
    [InlineData(1600)]
    public void Venda_nao_coberta_oferece_dois_caminhos(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        Assert.True(vm.Venda.Abrir(ResultadoTestes.Ler("combustivel")));
        Palco.Assentar();
        var resultado = Palco.Dentro<ResultadoDaVenda>(janela.Conteudo).Single();
        Assert.Equal(("Combustíveis têm imposto por litro, e o valor ainda não saiu.", "Por isso esta venda não é calculada."), (resultado.Resposta.Text, resultado.Complemento.Text));
        var saidas = Palco.Dentro<Button>(resultado).Where(b => b.IsVisible).ToList();
        Assert.Equal(["Escolher outro produto", "Ver o que falta na lei"], saidas.Select(b => b.Content));
        Assert.All(saidas, b => Assert.True(new Rect(janela.RenderSize).Contains(Palco.Onde(b, janela))));
        Assert.False(janela.BotaoExportar.IsVisible);
        Assert.DoesNotContain(vm.IrPara.Buscar("exportar"), d => d.Grupo == "Ações");

        // Com as hipóteses no lugar do formulário, o campo do produto volta a aparecer.
        vm.Ir(Pagina.Hipoteses);
        saidas[0].RaiseEvent(new(ButtonBase.ClickEvent));
        Palco.Assentar();
        Assert.Same(Palco.Dentro<EntradaDaVenda>(janela.Conteudo).Single().Busca, FocusManager.GetFocusedElement(janela));

        saidas[1].RaiseEvent(new(ButtonBase.ClickEvent));
        Palco.Assentar();
        Assert.Equal(Pagina.EmAberto, vm.Pagina);
        Assert.Equal("A21", Assert.IsType<PontoDaLei>(Assert.IsType<TextBlock>(FocusManager.GetFocusedElement(janela)).DataContext).Codigo);
    });

    /// <summary>Livro é imune: na lei não falta nada, é o programa que ainda não faz a conta.</summary>
    [Fact]
    public void So_fala_da_lei_quando_e_ela_que_falta() => Palco.Abrir(1280, (vm, janela) =>
    {
        List<object> Saidas()
        {
            Palco.Assentar();
            return [.. Palco.Dentro<Button>(Palco.Dentro<ResultadoDaVenda>(janela.Conteudo).Single().SemConta).Where(b => b.IsVisible).Select(b => b.Content)];
        }
        Assert.Empty(Saidas());
        vm.Venda.Formulario.Produto = Tabelas.Busca.Buscar("4901").First(p => p.Classificacao.Codigo == "410008");
        vm.Venda.EmDia();
        Assert.Equal(["Escolher outro produto"], Saidas());
    });

    private static string Caminho(string exemplo) => ResultadoTestes.Caminho(exemplo);

    // O WPF só cria este aviso por dentro.
    private static DragEventArgs Arrastar(UIElement onde, DataObject dados, RoutedEvent evento)
    {
        var e = (DragEventArgs)typeof(DragEventArgs).GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance).Single()
            .Invoke([dados, DragDropKeyStates.None, DragDropEffects.All, onde, new Point(2, 2)]);
        e.RoutedEvent = evento;
        onde.RaiseEvent(e);
        Palco.Assentar();
        return e;
    }
}
