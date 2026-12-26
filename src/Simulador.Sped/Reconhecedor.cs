using System.Globalization;
using System.Text;

namespace Simulador.Sped;

public enum TipoDeArquivo { Ecd, EfdIcmsIpi, EfdContribuicoes, Ecf, Xml, Compactado, Desconhecido }

/// <summary>Diz que arquivo é pela primeira linha. O nome e a extensão não contam.</summary>
public static class Reconhecedor
{
    private const int Comeco = 4096;

    /// <summary>Deixa o arquivo no mesmo lugar em que estava.</summary>
    public static TipoDeArquivo Reconhecer(Stream arquivo)
    {
        var bytes = new byte[Comeco];
        var onde = arquivo.Position;
        var lidos = arquivo.ReadAtLeast(bytes, Comeco, throwOnEndOfStream: false);
        arquivo.Position = onde;
        var texto = Encoding.Latin1.GetString(bytes, 0, lidos);
        texto = texto.StartsWith(LeitorDeLinhas.MarcaDeUtf8, StringComparison.Ordinal) ? texto[LeitorDeLinhas.MarcaDeUtf8.Length..] : texto;
        if (texto.StartsWith("PK", StringComparison.Ordinal))
        {
            return TipoDeArquivo.Compactado;
        }
        if (texto.TrimStart().StartsWith('<'))
        {
            return TipoDeArquivo.Xml;
        }
        var campos = texto.Split('\n')[0].TrimEnd('\r').Split('|');
        // O campo 01 do manual é o registro, e antes dele há uma barra.
        string Campo(int n) => n < campos.Length ? campos[n] : "";
        return (campos[0], Campo(1), Campo(2)) switch
        {
            ("", "0000", "LECD") => TipoDeArquivo.Ecd,
            ("", "0000", "LECF") => TipoDeArquivo.Ecf,
            ("", "0000", _) when EhData(Campo(4)) && EhData(Campo(5)) => TipoDeArquivo.EfdIcmsIpi,
            ("", "0000", _) when EhData(Campo(6)) && EhData(Campo(7)) => TipoDeArquivo.EfdContribuicoes,
            _ => TipoDeArquivo.Desconhecido,
        };
    }

    /// <summary>Por que o programa não lê este tipo. Vazio nos três que ele lê.</summary>
    public static string PorQueNao(TipoDeArquivo tipo) => tipo switch
    {
        TipoDeArquivo.Ecf => "Este é o arquivo do Imposto de Renda (ECF). O programa lê a ECD e as duas EFD.",
        TipoDeArquivo.Xml => "Este arquivo é um XML. O programa ainda não lê notas em XML.",
        TipoDeArquivo.Compactado => "O arquivo está compactado. Extraia o .txt e solte aqui.",
        TipoDeArquivo.Desconhecido => ErroDoSped.NaoEhSped,
        _ => "",
    };

    private static bool EhData(string campo) => DateOnly.TryParseExact(campo, LeitorDeLinhas.FormatoDaData, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}
