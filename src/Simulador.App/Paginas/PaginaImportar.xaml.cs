using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>Importar os arquivos do SPED: escolher, ler e conferir.</summary>
public partial class PaginaImportar : UserControl
{
    public PaginaImportar() => InitializeComponent();

    private ImportarVM Importar => (ImportarVM)DataContext;

    private void Escolher(object quem, RoutedEventArgs e) => Saidas.Importar(Window.GetWindow(this)!, Importar);

    private void Pasta(object quem, RoutedEventArgs e) => Saidas.ImportarPastaDeNotas(Window.GetWindow(this)!, Importar);

    private void PlanilhaDeNotas(object quem, RoutedEventArgs e) => Saidas.ImportarPlanilhaDeNotas(Window.GetWindow(this)!, Importar);

    private void Exemplo(object quem, RoutedEventArgs e) => _ = Importar.LerExemplo();

    private void Cancelar(object quem, RoutedEventArgs e)
    {
        Importar.Cancelar();
        Focar(() => BotaoEscolher);
    }

    private void Usar(object quem, RoutedEventArgs e) => Importar.Usar();

    private void RaioX(object quem, RoutedEventArgs e) => ((JanelaVM)Window.GetWindow(this)!.DataContext).IrAPagina(Pagina.RaioX);

    private void Carteira(object quem, RoutedEventArgs e) => ((JanelaVM)Window.GetWindow(this)!.DataContext).IrAPagina(Pagina.Carteira);

    private void Responder(object quem, RoutedEventArgs e) => Responder();

    private void TeclaNaResposta(object quem, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            Responder();
        }
    }

    private void Responder()
    {
        Importar.Responder();
        Focar(NaPergunta);
    }

    private void Opcao(object quem, RoutedEventArgs e)
    {
        Importar.Escolher((Simulador.Sped.Opcao)((FrameworkElement)quem).DataContext);
        Focar(NaPergunta);
    }

    private void Pular(object quem, RoutedEventArgs e)
    {
        Importar.Pular();
        Focar(NaPergunta);
    }

    private void PerguntarDeNovo(object quem, RoutedEventArgs e)
    {
        Importar.PerguntarDeNovo();
        Focar(NaPergunta);
    }

    private void DaCredito(object quem, RoutedEventArgs e) => Dizer(quem, true);

    private void NaoDa(object quem, RoutedEventArgs e) => Dizer(quem, false);

    private void Mudar(object quem, RoutedEventArgs e) => Dizer(quem, null);

    private void Dizer(object quem, bool? daCredito)
    {
        var linha = (LinhaImportada)((FrameworkElement)quem).DataContext;
        var id = linha.Id;
        var lugar = Importar.Linhas.IndexOf(linha);
        Importar.Dizer(linha, daCredito);
        // O botão clicado sumiu: o foco vai para o que ficou no lugar dele, ou para a linha seguinte.
        Focar(() =>
        {
            var botoes = Tabela.Dentro<Button>().Where(b => b.IsVisible).ToList();
            return botoes.Find(b => ((LinhaImportada)b.DataContext).Id == id)
                ?? botoes.Find(b => Importar.Linhas.IndexOf((LinhaImportada)b.DataContext) >= lugar)
                ?? BotaoUsar;
        });
    }

    private Control NaPergunta() => Importar.TemOpcoes ? ListaDeOpcoes.Dentro<Button>().First() : Importar.TemPergunta ? CampoDaResposta : BotaoUsar;

    private void Focar(Func<Control> onde) => Dispatcher.BeginInvoke(DispatcherPriority.Input, () => onde().Focus());
}
