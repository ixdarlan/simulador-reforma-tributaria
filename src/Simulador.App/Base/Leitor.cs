using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;

namespace Simulador.App.Base;

/// <summary>Conta a quem usa leitor de tela o que mudou longe de onde está o foco.</summary>
internal static class Leitor
{
    /// <summary>Cada frase dita. Sem leitor de tela aberto, o Windows não guarda nenhuma.</summary>
    public static event Action<string>? Disse;

    public static void Dizer(UIElement quem, string frase)
    {
        UIElementAutomationPeer.CreatePeerForElement(quem).RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, frase, "mudou");
        Disse?.Invoke(frase);
    }
}
