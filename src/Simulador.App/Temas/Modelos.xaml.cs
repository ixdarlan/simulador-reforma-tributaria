using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Navigation;
using System.Windows.Threading;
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

    private static Button? BotaoDo(string ponto, DependencyObject onde)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(onde); i++)
        {
            var filho = VisualTreeHelper.GetChild(onde, i);
            if ((filho is Button { IsVisible: true } botao && Equals(botao.Tag, ponto) ? botao : BotaoDo(ponto, filho)) is { } achado)
            {
                return achado;
            }
        }
        return null;
    }
}

/// <summary>O desenho de Icones.xaml com aquele nome.</summary>
public sealed class DesenhoPeloNome : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is string nome ? Application.Current.TryFindResource(nome) : null;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>"1006.30, sem CBS e IBS", embaixo do nome na busca.</summary>
public sealed class DetalheDoProduto : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is ProdutoEncontrado p ? $"{p.CodigoFormatado}, {FormularioVM.Resumir(p.Classificacao, p.Seletivo)}" : "";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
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
