using System.Windows.Automation.Peers;
using System.Windows.Controls;
using Simulador.App.Base;

namespace Simulador.App.Controles;

/// <summary>As abas do resultado. O leitor de tela do WPF só conhece as abas: aqui ele também recebe a ação ao lado delas.</summary>
public sealed class Abas : TabControl
{
    protected override AutomationPeer OnCreateAutomationPeer() => new Leitura(this);

    private sealed class Leitura(Abas dona) : TabControlAutomationPeer(dona)
    {
        protected override List<AutomationPeer> GetChildrenCore() =>
        [
            .. base.GetChildrenCore() ?? [],
            .. dona.Template.FindName("acao", dona) is ContentPresenter acao
                ? acao.Dentro<Control>().Where(c => c.IsVisible && c is Button or Segmento).Select(CreatePeerForElement)
                : [],
        ];
    }
}
