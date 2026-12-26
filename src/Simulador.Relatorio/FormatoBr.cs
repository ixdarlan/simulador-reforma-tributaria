using System.Globalization;
using System.Text.RegularExpressions;

namespace Simulador.Relatorio;

/// <summary>Número como se escreve no Brasil, sem depender do idioma do Windows.</summary>
public static partial class FormatoBr
{
    private static readonly NumberFormatInfo Br = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
        NegativeSign = "−",
    };

    /// <summary>1.234,56</summary>
    public static string Numero(decimal valor) => valor.ToString("#,##0.00", Br);

    /// <summary>R$ 1.234,56</summary>
    public static string Reais(decimal valor) => (valor < 0 ? "−" : "") + "R$ " + Numero(Math.Abs(valor));

    /// <summary>Sem os zeros do fim: 2,5 ou 10.</summary>
    public static string SemZeros(decimal valor) => valor.ToString("#,##0.##", Br);

    /// <summary>+2,78 ou −75,85: a diferença contra hoje.</summary>
    public static string ComSinal(decimal valor) => (valor > 0 ? "+" : "") + Numero(valor);

    /// <summary>+6,5% ou −0,1%: quanto mudou, com uma casa. Vazio quando não havia nada antes.</summary>
    public static string Variacao(decimal antes, decimal depois)
    {
        if (antes == 0)
        {
            return "";
        }
        var mudou = decimal.Round((depois - antes) / Math.Abs(antes) * 100, 1, MidpointRounding.AwayFromZero);
        return mudou == 0 ? "0%" : (mudou > 0 ? "+" : "") + mudou.ToString("#,##0.0", Br) + "%";
    }

    /// <summary>1.235, para onde os centavos não cabem. De um milhão em diante, já abreviado: 1,2 mi diz o mesmo em menos espaço.</summary>
    public static string SemCentavosAteUmMilhao(decimal valor) => Math.Abs(valor) < 999_950 ? valor.ToString("#,##0", Br) : Abreviado(valor);

    /// <summary>1,2 mi, para onde o número inteiro não cabe.</summary>
    public static string Abreviado(decimal valor) => Math.Abs(valor) switch
    {
        >= 999_950_000 => $"{(valor / 1_000_000_000).ToString("#,##0.#", Br)} bi",
        >= 999_950 => $"{(valor / 1_000_000).ToString("#,##0.#", Br)} mi",
        >= 1_000 => $"{(valor / 1_000).ToString("#,##0.#", Br)} mil",
        _ => Numero(valor),
    };

    /// <summary>18%, 1,65% ou 0,0302%.</summary>
    public static string Porcento(decimal valor) => valor.ToString("#,##0.####", Br) + "%";

    /// <summary>Sem o sinal de porcentagem e com duas casas, no mínimo: 18,00.</summary>
    public static string Aliquota(decimal valor) => valor.ToString("#,##0.00##", Br);

    public static string Data(DateOnly dia) => dia.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    /// <summary>
    /// Lê o que a pessoa digitou ou colou. Nulo quando não dá para ter certeza.
    /// Ponto seguido de três dígitos é milhar; seguido de um ou dois, decimal.
    /// </summary>
    public static decimal? Ler(string? texto)
    {
        var limpo = (texto ?? "").Replace("R$", "", StringComparison.OrdinalIgnoreCase).Replace("%", "").Replace("\u00a0", "").Replace(" ", "");
        if (ComMilhar().IsMatch(limpo))
        {
            limpo = limpo.Replace(".", "").Replace(',', '.');
        }
        else if (SemMilhar().IsMatch(limpo))
        {
            limpo = limpo.Replace(',', '.');
        }
        else
        {
            return null;
        }
        return decimal.TryParse(limpo, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var valor) ? valor : null;
    }

    [GeneratedRegex(@"^-?[1-9]\d{0,2}(\.\d{3})+(,\d*)?$")]
    private static partial Regex ComMilhar();

    [GeneratedRegex(@"^-?(\d{1,15}(,\d{0,6})?|\d{1,15}\.\d{1,2})$")]
    private static partial Regex SemMilhar();
}
