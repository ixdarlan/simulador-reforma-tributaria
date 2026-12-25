using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Navigation;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.App.Temas;

public partial class Modelos : ResourceDictionary
{
    public Modelos() => InitializeComponent();

    /// <summary>Abre no navegador da pessoa. O programa mesmo não acessa a internet.</summary>
    public static void AbrirNoNavegador(string endereco)
    {
        if (Uri.TryCreate(endereco, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
    }

    private void AbrirNorma(object quem, RequestNavigateEventArgs e)
    {
        AbrirNoNavegador(e.Uri.AbsoluteUri);
        e.Handled = true;
    }

    private void Trocar(object quem, RoutedEventArgs e)
    {
        if (quem is FrameworkElement { Tag: string codigo } botao && Window.GetWindow(botao) is { DataContext: JanelaVM vm } janela)
        {
            vm.Venda.Trocar(codigo);
            vm.Venda.EmDia();
            // A lista muda de ordem com a conta: o foco segue o ponto, onde quer que ele tenha ficado.
            janela.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => BotaoDo(codigo, janela)?.Focus());
        }
    }

    /// <summary>O botão que troca aquele ponto. Nulo quando ele não mexe na venda.</summary>
    internal static Button? BotaoDo(string ponto, DependencyObject onde) => onde.Dentro<Button>().FirstOrDefault(b => b.IsVisible && Equals(b.Tag, ponto));
}

/// <summary>O desenho de Icones.xaml com aquele nome.</summary>
public sealed class DesenhoPeloNome : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is string nome ? Application.Current.TryFindResource(nome) : null;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Embaixo do nome na busca.</summary>
public sealed class DetalheDoProduto : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is ProdutoEncontrado p ? FormularioVM.Detalhar(p) : "";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>O que o leitor de tela diz de um item de lista: o nome e o que o separa dos parecidos.</summary>
public sealed class LeituraDoItem : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        ProdutoEncontrado p => $"{p.Nome}, {FormularioVM.Detalhar(p)}",
        // Na caixa fechada basta o resumo. A lista aberta traz também o texto da lei.
        Classificacao c => Resumo(c, culture) + (parameter is null ? $". {c.Descricao}" : ""),
        _ => value?.ToString() ?? "",
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

    private static object Resumo(Classificacao c, CultureInfo culture) => new ResumoDaTributacao().Convert(c, typeof(string), "", culture);
}

/// <summary>"Integral" ou "Redução de 60%". O nome do campo já diz que é a tributação.</summary>
public sealed class ResumoDaTributacao : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not Classificacao c)
        {
            return "";
        }
        var texto = FormularioVM.Resumir(c, null);
        return texto == FormularioVM.Integral ? "Integral" : char.ToUpper(texto[0], culture) + texto[1..];
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
