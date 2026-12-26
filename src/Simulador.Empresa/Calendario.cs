using System.Globalization;
using System.Text;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Empresa;

/// <summary>Quando a CBS e o IBS vencem. Os primeiros meses têm dia marcado; depois vale o último dia útil do mês seguinte.</summary>
public static class Calendario
{
    public static DateOnly Vence(Imposto imposto, DateOnly mes, ITabelas t) =>
        t.Vencimentos.FirstOrDefault(v => v.Imposto == imposto.ToString().ToLowerInvariant() && v.Mes == mes)?.Dia ?? UltimoDiaUtil(mes.AddMonths(1));

    /// <summary>Só com os feriados nacionais: os do estado e da cidade também contam, e o programa não os conhece.</summary>
    public static DateOnly UltimoDiaUtil(DateOnly mes)
    {
        var feriados = FeriadosNacionais(mes.Year);
        var dia = new DateOnly(mes.Year, mes.Month, 1).AddMonths(1).AddDays(-1);
        while (dia.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || feriados.Contains(dia))
        {
            dia = dia.AddDays(-1);
        }
        return dia;
    }

    /// <summary>No último dia útil do ano o banco não abre para o público.</summary>
    public static bool BancoFechado(DateOnly dia) => dia == UltimoDiaUtil(new(dia.Year, 12, 1));

    /// <summary>O que aparece na coluna "Vence". No período de vários meses, o dia do primeiro.</summary>
    public static string NaTela(Imposto imposto, Periodo? periodo, ITabelas t) => (imposto, periodo) switch
    {
        (Imposto.Icms or Imposto.DifalEFcp, _) => "Conforme o estado",
        (Imposto.Iss, _) => "Conforme a cidade",
        (Imposto.Das, _) => "Dia 20 do mês seguinte",
        (Imposto.PisCofins or Imposto.Ipi, _) => "Dia 25 do mês seguinte",
        (Imposto.Cbs or Imposto.Ibs, { } p) when t.Vencimentos.Any(v => v.Mes == p.Inicio) => FormatoBr.Data(Vence(imposto, p.Inicio, t)),
        (Imposto.Cbs or Imposto.Ibs, _) => "Último dia útil do mês seguinte",
        _ => "",
    };

    /// <summary>Os vencimentos de março a dezembro de 2027, para a agenda da pessoa. O programa só grava o arquivo.</summary>
    public static string ParaAgenda(ITabelas t, DateTimeOffset agora)
    {
        var texto = new StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Simulador da Reforma Tributaria//PT-BR\r\nCALSCALE:GREGORIAN\r\n");
        var carimbo = agora.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        for (var mes = new DateOnly(2027, 3, 1); mes.Year == 2027; mes = mes.AddMonths(1))
        {
            foreach (var imposto in new[] { Imposto.Cbs, Imposto.Ibs })
            {
                var dia = Vence(imposto, mes, t);
                var nome = CalculoDaEmpresa.Nome(imposto);
                var aviso = BancoFechado(dia) ? "Neste dia o banco não abre para o público. Confirme antes." : "Feriado do estado ou da cidade pode adiantar o dia. Confirme.";
                foreach (var linha in new[]
                {
                    "BEGIN:VEVENT", $"UID:{nome.ToLowerInvariant()}-{mes:yyyy-MM}@simulador-reforma-tributaria", $"DTSTAMP:{carimbo}",
                    $"DTSTART;VALUE=DATE:{dia:yyyyMMdd}", $"DTEND;VALUE=DATE:{dia.AddDays(1):yyyyMMdd}",
                    $"SUMMARY:{nome} das vendas de {mes:MM/yyyy}", $"DESCRIPTION:{aviso}", "TRANSP:TRANSPARENT", "END:VEVENT",
                })
                {
                    texto.Append(Dobrar(linha)).Append("\r\n");
                }
            }
        }
        return texto.Append("END:VCALENDAR\r\n").ToString();
    }

    // O formato pede linhas de até 75 bytes. A que passa continua na seguinte, depois de um espaço.
    private static string Dobrar(string linha)
    {
        var texto = new StringBuilder();
        var bytes = 0;
        foreach (var letra in linha.EnumerateRunes())
        {
            if (bytes + letra.Utf8SequenceLength > 74)
            {
                texto.Append("\r\n ");
                bytes = 1;
            }
            texto.Append(letra);
            bytes += letra.Utf8SequenceLength;
        }
        return texto.ToString();
    }

    private static HashSet<DateOnly> FeriadosNacionais(int ano)
    {
        var pascoa = Pascoa(ano);
        return
        [
            new(ano, 1, 1), new(ano, 4, 21), new(ano, 5, 1), new(ano, 9, 7), new(ano, 10, 12), new(ano, 11, 2), new(ano, 11, 15), new(ano, 11, 20), new(ano, 12, 25),
            // Carnaval e Corpus Christi não são feriado na lei, mas o banco não abre.
            pascoa.AddDays(-48), pascoa.AddDays(-47), pascoa.AddDays(-2), pascoa.AddDays(60),
        ];
    }

    private static DateOnly Pascoa(int ano)
    {
        int a = ano % 19, b = ano / 100, c = ano % 100;
        var h = ((19 * a) + b - (b / 4) - ((b - ((b + 8) / 25) + 1) / 3) + 15) % 30;
        var l = (32 + (2 * (b % 4)) + (2 * (c / 4)) - h - (c % 4)) % 7;
        var m = (a + (11 * h) + (22 * l)) / 451;
        var soma = h + l - (7 * m) + 114;
        return new(ano, soma / 31, (soma % 31) + 1);
    }
}
