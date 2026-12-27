using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Telas;

namespace Simulador.App;

/// <summary>Abrir planilha: escolher as colunas e conferir as linhas. Nada muda na lista antes do último botão.</summary>
public partial class JanelaPlanilha : JanelaPequena
{
    private readonly PlanilhaVM _vm;
    private readonly Func<Window, string?> _escolher;

    /// <param name="escolher">Pergunta qual é o arquivo. Nulo quando a pessoa desiste.</param>
    public JanelaPlanilha(PlanilhaVM vm, Func<Window, string?> escolher)
    {
        (_vm, _escolher) = (vm, escolher);
        InitializeComponent();
        DataContext = vm;
        vm.Acabou += Close;
        vm.PropertyChanged += Mudou;
        Loaded += (_, _) => IrAoComeco();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _vm.Cancelar();
        _vm.PropertyChanged -= Mudou;
    }

    // Cada passo novo avisa tudo de uma vez, com o nome vazio.
    private void Mudou(object? quem, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) && IsLoaded)
        {
            IrAoComeco();
        }
    }

    private void IrAoComeco() => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
    {
        var onde = _vm.TemErro ? _vm.EhSped ? BotaoSped : _vm.EhNota ? BotaoNota : Outro
            : _vm.Conferindo ? Filtro.Dentro<RadioButton>().FirstOrDefault()
            : _vm.NasColunas ? _vm.AbaVazia ? CampoAba : (UIElement?)Campos.Dentro<ComboBox>().FirstOrDefault() : Cancelar;
        if (onde is null || (IsKeyboardFocusWithin && _vm.NasColunas && (CampoAba.IsKeyboardFocusWithin || CampoTitulo.IsKeyboardFocusWithin)))
        {
            // Quem está escolhendo a aba ou a linha dos títulos continua ali.
            return;
        }
        onde.Focus();
        Rolagem.ScrollToHome();
        if (_vm.TemErro || _vm.Conferindo)
        {
            Leitor.Dizer(this, _vm.TemErro ? _vm.Erro : string.Join(' ', new[] { _vm.Resposta, _vm.Alertas, _vm.Falta }.Where(t => t.Length > 0)));
        }
    });

    private async void Seguir(object quem, RoutedEventArgs e)
    {
        await _vm.Seguir();
        if (_vm.NasColunas && _vm.Campos.FirstOrDefault(c => c.Erro.Length > 0) is { } errado)
        {
            Campos.Dentro<ComboBox>().First(c => c.DataContext == errado).Focus();
            Leitor.Dizer(this, errado.Erro);
        }
    }

    private void Voltar(object quem, RoutedEventArgs e) => _vm.Voltar();

    private void SalvarModelo(object quem, RoutedEventArgs e) => Saidas.SalvarModelo(this, _vm.NomeDoModelo, _vm.Modelo());

    private void IrParaSped(object quem, RoutedEventArgs e) => _vm.IrParaSped();

    private void IrParaNota(object quem, RoutedEventArgs e) => _vm.IrParaNota();

    private async void TrocarArquivo(object quem, RoutedEventArgs e)
    {
        if (_escolher(this) is { } caminho)
        {
            await _vm.Abrir(caminho);
        }
    }

    private void TeclaNaLista(object quem, KeyEventArgs e)
    {
        if (e.Key == Key.Space && Linhas.SelectedItem is LinhaPorConferir linha)
        {
            linha.Entra = !linha.Entra;
            e.Handled = true;
        }
    }
}
