using System.Globalization;

namespace Simulador.Empresa.Planilha;

/// <summary>O mês de um contrato, do jeito que a pessoa escreve.</summary>
public static class Datas
{
    public const int PrimeiroAno = 2000, UltimoAno = 2100;

    /// <summary>"03/2027", "3-27" ou "15/03/2027". O primeiro dia do mês, ou nulo.</summary>
    public static DateOnly? LerMes(string texto)
    {
        var partes = texto.Trim().Split(' ')[0].Split('/', '-');
        var (mes, ano) = partes switch
        {
            [var m, var a] => (m, a),
            [{ Length: <= 2 } d, var m, var a] when Numero(d) is >= 1 and <= 31 => (m, a),
            // Como o banco de dados escreve: 2027-03-15.
            [{ Length: 4 } a, var m, _] => (m, a),
            _ => ("", ""),
        };
        return Numero(mes) is >= 1 and <= 12 and var qual && Numero(ano) is { } n && (n < 100 ? n + 2000 : n) is >= PrimeiroAno and <= UltimoAno and var inteiro
            ? new DateOnly(inteiro, qual, 1) : null;
    }

    /// <summary>O mês existe, mas o ano está longe demais.</summary>
    public static bool AnoForaDoLimite(string texto) => texto.Trim().Split('/', '-') is [var mes, var ano] && Numero(mes) is >= 1 and <= 12 && Numero(ano) is >= 100 and (< PrimeiroAno or > UltimoAno);

    private static int? Numero(string texto) => int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
}
