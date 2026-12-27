using System.Windows;
using System.Windows.Controls;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.Parametros;

namespace Simulador.App;

public partial class App : Application
{
    // A dica espera 400 ms: rápida para quem procura, quieta para quem só passa com o mouse.
    static App() => ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(400));

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is ["--capturas", var pasta, .. var so])
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Shutdown(await Capturas.Fazer(pasta, so.FirstOrDefault()));
            return;
        }

        DispatcherUnhandledException += (_, erro) =>
        {
            erro.Handled = true;
            MessageBox.Show($"Algo deu errado, mas a simulação continua aberta.\n\n{erro.Exception.Message}", "Simulador da Reforma Tributária", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        var tabelas = TabelasEmbutidas.Carregar();
        var vm = new JanelaVM(tabelas, PastaDoPrograma.DoUsuario);
        Tema.Seguir(vm.Preferencias);
        var janela = new JanelaPrincipal(vm);
        SessionEnding += (_, _) => janela.FimDeSessao();
        if (e.Args is ["--abrir-e-fechar"])
        {
            // Serve para medir o tempo até a primeira tela.
            janela.ContentRendered += (_, _) => Shutdown(0);
        }
        else if (e.Args is [var arquivo])
        {
            _ = vm.Arquivo.AbrirSemTravar(arquivo);
        }
        janela.Show();
        _ = Task.Run(tabelas.Busca.Preparar);
    }
}
