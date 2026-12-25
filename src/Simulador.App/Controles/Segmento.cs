using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Simulador.App.Controles;

/// <summary>
/// Escolha entre duas a quatro opções curtas. ← e → trocam a opção, e o Tab entra só na marcada.
/// As opções já são um grupo por estarem aqui dentro. Com GroupName, o grupo valeria para o programa inteiro, até para janela fechada.
/// </summary>
public sealed class Segmento : ItemsControl
{
    /// <summary>O número ao lado do nome da opção ou da aba: "Em aberto 3".</summary>
    public static readonly DependencyProperty ContagemProperty = DependencyProperty.RegisterAttached("Contagem", typeof(string), typeof(Segmento), new(""));

    /// <summary>O que dá para fazer na aba aberta, à direita da fila de abas.</summary>
    public static readonly DependencyProperty AcaoProperty = DependencyProperty.RegisterAttached("Acao", typeof(object), typeof(Segmento));

    public Segmento()
    {
        AddHandler(ToggleButton.CheckedEvent, (RoutedEventHandler)((_, _) => ArrumarOTab()));
        Loaded += (_, _) => ArrumarOTab();
    }

    public static string GetContagem(DependencyObject quem) => (string)quem.GetValue(ContagemProperty);

    public static void SetContagem(DependencyObject quem, string valor) => quem.SetValue(ContagemProperty, valor);

    public static object? GetAcao(DependencyObject quem) => quem.GetValue(AcaoProperty);

    public static void SetAcao(DependencyObject quem, object? valor) => quem.SetValue(AcaoProperty, valor);

    protected override bool IsItemItsOwnContainerOverride(object item) => item is RadioButton;

    protected override DependencyObject GetContainerForItemOverride() => new RadioButton();

    protected override AutomationPeer OnCreateAutomationPeer() => new Leitor(this);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        e.Handled |= Keyboard.Modifiers == ModifierKeys.None && Andar(e.Key);
        base.OnPreviewKeyDown(e);
    }

    /// <summary>Marca a opção vizinha que estiver ligada. Nas pontas, fica onde está.</summary>
    internal bool Andar(Key tecla)
    {
        var passo = tecla switch { Key.Left or Key.Up => -1, Key.Right or Key.Down => 1, _ => 0 };
        if (passo == 0)
        {
            return false;
        }
        var opcoes = Opcoes().Where(o => o.IsEnabled && o.IsVisible).ToList();
        var nova = opcoes.FindIndex(o => o.IsChecked == true) + passo;
        if (nova >= 0 && nova < opcoes.Count)
        {
            opcoes[nova].SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            opcoes[nova].Focus();
        }
        return true;
    }

    private IEnumerable<RadioButton> Opcoes() => Enumerable.Range(0, Items.Count).Select(ItemContainerGenerator.ContainerFromIndex).OfType<RadioButton>();

    private void ArrumarOTab()
    {
        var opcoes = Opcoes().ToList();
        var marcada = opcoes.Find(o => o.IsChecked == true) ?? opcoes.Find(o => o.IsEnabled);
        opcoes.ForEach(o => o.IsTabStop = o == marcada);
    }

    private sealed class Leitor(Segmento dono) : FrameworkElementAutomationPeer(dono)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;

        protected override string GetClassNameCore() => nameof(Segmento);
    }
}
