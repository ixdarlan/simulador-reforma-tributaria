using System.Windows;
using System.Windows.Navigation;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.App.Temas;
using Simulador.Relatorio;

namespace Simulador.App;

/// <summary>O que é o programa, de onde vêm os dados e as teclas. Abre pelo F1.</summary>
public partial class JanelaSobre : Window
{
    public JanelaSobre(DateOnly tabelas)
    {
        InitializeComponent();
        Teclado.ItemsSource = Atalho.Todos;
        Versao.Text = $"Versão {SimuladorVM.VersaoDoPrograma}, com as tabelas de {FormatoBr.Data(tabelas)}.";
        SourceInitialized += (_, _) => BarraDeTitulo.Pintar(this, Tema.Atual);
        Loaded += (_, _) => Fechar.Focus();
    }

    private void AbrirLigacao(object quem, RequestNavigateEventArgs e) => Modelos.AbrirNoNavegador(e.Uri.AbsoluteUri);
}
