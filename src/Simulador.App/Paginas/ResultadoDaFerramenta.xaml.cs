using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Controles;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>A resposta de uma ferramenta: a frase, a régua, a tabela por período e a conta.</summary>
public partial class ResultadoDaFerramenta : UserControl
{
    // De onde a pessoa saiu para a conta, para o Esc levar de volta.
    private TabelaNaTela? _origem;

    public ResultadoDaFerramenta() => InitializeComponent();

    private FerramentaVM Ferramenta => (FerramentaVM)DataContext;

    private JanelaVM Janela => (JanelaVM)Window.GetWindow(this)!.DataContext;

    private void Agir(object quem, RoutedEventArgs e)
    {
        if (Ferramenta is FiscalVM)
        {
            // Pergunta onde gravar.
            Saidas.Agenda(Window.GetWindow(this)!, Janela);
        }
        else
        {
            Janela.Agir();
        }
    }

    private void NovaEmpresa(object quem, RoutedEventArgs e) => Janela.NovaEmpresa();

    private void Importar(object quem, RoutedEventArgs e) => Janela.IrAPagina(Pagina.Importar);

    private void AbrirExemplo(object quem, RoutedEventArgs e) => Janela.Arquivo.Abrir(Exemplo.Loja);

    private void AbrirArquivo(object quem, RoutedEventArgs e) => Saidas.Abrir(Window.GetWindow(this)!, Janela.Arquivo);

    private void Comecar(object quem, RoutedEventArgs e)
    {
        var grupos = ((AreaVM)Ferramenta).Grupos;
        if (grupos is null)
        {
            grupos = Janela.Empresa.Vendas;
            Janela.IrAPagina(Pagina.Vendas);
        }
        if (Ferramenta is EstoqueVM estoque)
        {
            estoque.NasMaquinas = true;
        }
        grupos.Adicionar();
        var janela = (JanelaPrincipal)Window.GetWindow(this)!;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => janela.Conteudo.Dentro<EntradaDosGrupos>().FirstOrDefault()?.IrAoNome());
    }

    private void AbrirConta(object? quem, ContaPedida conta)
    {
        _origem = (TabelaNaTela)quem!;
        Ferramenta.AbrirConta(conta);
        Ferramenta.Aba = AbaDaFerramenta.Conta;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => ResultadoDaVenda.Rolar(ListaDaMemoria).Focus());
    }

    private void TeclaNaConta(object quem, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _origem is { } origem)
        {
            (_origem, e.Handled) = (null, true);
            Ferramenta.Aba = AbaDaFerramenta.Tabela;
            UpdateLayout();
            origem.Parada?.Focus();
        }
    }

    private void CopiarConta(object quem, RoutedEventArgs e) => Saidas.CopiarConta(Janela);
}
