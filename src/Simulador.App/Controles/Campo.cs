using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Simulador.App.Controles;

/// <summary>
/// Uma linha do formulário: o nome à esquerda, o campo à direita, e embaixo o erro ou a nota.
/// O nome, o erro e a nota também vão para o leitor de tela, ligados ao campo.
/// </summary>
public sealed class Campo : ContentControl
{
    public static readonly DependencyProperty NomeProperty = Texto(nameof(Nome));

    public static readonly DependencyProperty ErroProperty = Texto(nameof(Erro));

    public static readonly DependencyProperty NotaProperty = Texto(nameof(Nota));

    public static readonly DependencyProperty AcaoProperty = DependencyProperty.Register(nameof(Acao), typeof(object), typeof(Campo));

    /// <summary>O que aparece no campo vazio.</summary>
    public static readonly DependencyProperty DicaProperty = DependencyProperty.RegisterAttached("Dica", typeof(string), typeof(Campo), new(""));

    /// <summary>"%" ou "R$", dentro do campo.</summary>
    public static readonly DependencyProperty UnidadeProperty = DependencyProperty.RegisterAttached("Unidade", typeof(string), typeof(Campo), new(""));

    /// <summary>Passa do Campo para a caixa que está nele.</summary>
    public static readonly DependencyProperty ComErroProperty = DependencyProperty.RegisterAttached(
        "ComErro", typeof(bool), typeof(Campo), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    private bool _nomeDaqui;

    public string Nome { get => (string)GetValue(NomeProperty); set => SetValue(NomeProperty, value); }

    public string Erro { get => (string)GetValue(ErroProperty); set => SetValue(ErroProperty, value); }

    public string Nota { get => (string)GetValue(NotaProperty); set => SetValue(NotaProperty, value); }

    /// <summary>O que dá para fazer com a nota, como "Voltar ao padrão".</summary>
    public object? Acao { get => GetValue(AcaoProperty); set => SetValue(AcaoProperty, value); }

    public static string GetDica(DependencyObject quem) => (string)quem.GetValue(DicaProperty);

    public static void SetDica(DependencyObject quem, string valor) => quem.SetValue(DicaProperty, valor);

    public static string GetUnidade(DependencyObject quem) => (string)quem.GetValue(UnidadeProperty);

    public static void SetUnidade(DependencyObject quem, string valor) => quem.SetValue(UnidadeProperty, valor);

    public static bool GetComErro(DependencyObject quem) => (bool)quem.GetValue(ComErroProperty);

    public static void SetComErro(DependencyObject quem, bool valor) => quem.SetValue(ComErroProperty, valor);

    protected override void OnContentChanged(object oldContent, object newContent)
    {
        base.OnContentChanged(oldContent, newContent);
        _nomeDaqui = false;
        LigarAoLeitor();
    }

    private static DependencyProperty Texto(string nome) =>
        DependencyProperty.Register(nome, typeof(string), typeof(Campo), new("", (d, _) => ((Campo)d).LigarAoLeitor(), (_, valor) => valor ?? ""));

    private void LigarAoLeitor()
    {
        SetComErro(this, Erro.Length > 0);
        if (Content is not FrameworkElement caixa)
        {
            return;
        }
        if (_nomeDaqui || AutomationProperties.GetName(caixa).Length == 0)
        {
            AutomationProperties.SetName(caixa, Nome);
            _nomeDaqui = true;
        }
        AutomationProperties.SetHelpText(caixa, Erro.Length > 0 ? Erro : Nota);
    }
}
