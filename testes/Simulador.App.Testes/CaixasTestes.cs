using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Simulador.App.Telas;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.App.Testes;

/// <summary>
/// As caixas que trocam de lista. Na janela, com muitas ligações, o WPF entrega o "mudou tudo" em ordem sorteada
/// a cada abertura do programa. Com duas ligações a ordem é a de criação: por isso dá para testar as duas.
/// </summary>
public sealed class CaixasTestes
{
    private static readonly TabelasEmbutidas Tabelas = TabelasEmbutidas.Carregar();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_tributacao_continua_na_caixa_quando_o_produto_muda(bool listaAntes) => EmSta(() =>
    {
        var f = new SimuladorVM(Tabelas).Formulario;
        var caixa = Caixa(f, listaAntes, nameof(f.Tributacoes), Selector.SelectedItemProperty, nameof(f.Tributacao));
        (string Produto, string Tributacao)[] vendas =
        [
            ("1006.30.21", "200003"), // arroz
            ("9619.00.00", "200035"), // fralda
            ("", "000001"), // sem produto
            ("4901.99.00", "410008"), // livro, ainda sem cálculo
            ("", "000001"),
            ("1.1002.10.00", "200027"), // aluguel
        ];
        foreach (var (produto, tributacao) in vendas)
        {
            f.TextoDaBusca = produto;
            f.Produto = f.Achados.FirstOrDefault();
            Assert.Equal((produto, tributacao, tributacao), (produto, f.Tributacao.Codigo, (caixa.SelectionBoxItem as Classificacao)?.Codigo));
        }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void O_anexo_continua_na_caixa_quando_a_venda_vira_servico(bool listaAntes) => EmSta(() =>
    {
        var f = new SimuladorVM(Tabelas).Formulario;
        f.Vendedor = RegimeVendedor.SimplesNacional;
        var caixa = Caixa(f, listaAntes, nameof(f.Anexos), Selector.SelectedValueProperty, nameof(f.Anexo));
        Assert.Equal((AnexoSimples.I, "Anexo I, comércio"), (f.Anexo, $"{caixa.SelectionBoxItem}"));
        f.Servico = true;
        Assert.Equal((AnexoSimples.III, "Anexo III, serviços"), (f.Anexo, $"{caixa.SelectionBoxItem}"));
        f.Mercadoria = true;
        Assert.Equal((AnexoSimples.I, "Anexo I, comércio"), (f.Anexo, $"{caixa.SelectionBoxItem}"));
        Assert.False(Validation.GetHasError(caixa));
    });

    // Ligada como na janela, uma propriedade de cada vez.
    private static ComboBox Caixa(FormularioVM f, bool listaAntes, string lista, DependencyProperty escolha, string escolhida)
    {
        var caixa = new ComboBox { DataContext = f };
        if (escolha == Selector.SelectedValueProperty)
        {
            caixa.SelectedValuePath = "Valor";
        }
        var ligacoes = new[] { (Propriedade: ItemsControl.ItemsSourceProperty, Caminho: lista), (Propriedade: escolha, Caminho: escolhida) };
        foreach (var (propriedade, caminho) in listaAntes ? ligacoes : ligacoes.Reverse())
        {
            caixa.SetBinding(propriedade, caminho);
        }
        return caixa;
    }

    // Os controles do WPF só existem em uma linha de execução STA.
    private static void EmSta(Action teste)
    {
        ExceptionDispatchInfo? erro = null;
        var linha = new Thread(() =>
        {
            try
            {
                teste();
            }
            catch (Exception e)
            {
                erro = ExceptionDispatchInfo.Capture(e);
            }
        });
        linha.SetApartmentState(ApartmentState.STA);
        linha.Start();
        linha.Join();
        erro?.Throw();
    }
}
