using System.IO;
using System.Windows;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.Parametros;

namespace Simulador.App;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is ["--capturas", var pasta])
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Shutdown(await Capturas.Fazer(pasta));
            return;
        }

        DispatcherUnhandledException += (_, erro) =>
        {
            erro.Handled = true;
            MessageBox.Show($"Algo deu errado, mas a simulação continua aberta.\n\n{erro.Exception.Message}", "Simulador da Reforma Tributária", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        Tema.SeguirWindows();
        var vm = new SimuladorVM(TabelasEmbutidas.Carregar());
        var janela = new JanelaPrincipal(vm);
        if (e.Args is ["--abrir-e-fechar"])
        {
            // Serve para medir o tempo até a primeira tela.
            janela.ContentRendered += (_, _) => Shutdown(0);
        }
        else if (e.Args is [var arquivo] && File.Exists(arquivo))
        {
            janela.AbrirArquivo(arquivo);
        }
        janela.Show();
    }
}
