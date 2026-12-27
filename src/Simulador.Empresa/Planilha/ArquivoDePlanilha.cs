using System.Text;
using System.Text.RegularExpressions;
using System.Text.Unicode;

namespace Simulador.Empresa.Planilha;

/// <summary>Por que a planilha não abre, dito a quem a escolheu.</summary>
public sealed class ErroDaPlanilha(string texto, bool ehSped = false, bool ehNota = false) : Exception(texto)
{
    public const string Antiga = "Este é o formato antigo do Excel. Abra a planilha e salve como .xlsx.";
    public const string OutroFormato = "O programa lê .xlsx, .xlsm, .csv e .txt. Salve a planilha em um desses.";
    public const string ComSenha = "A planilha tem senha. Salve uma cópia sem senha e abra de novo.";
    public const string Presa = "Não consegui ler o arquivo. Feche-o no Excel e tente de novo.";
    public const string Estragada = "A planilha está incompleta ou estragada. Abra no Excel e salve de novo.";
    public const string Grande = "A planilha é grande demais. Deixe só o mês que interessa.";
    public const string Pagina = "Este arquivo é uma página com nome de planilha. Abra no Excel e salve como .xlsx.";
    public const string NaoEhPlanilha = "Este arquivo não é uma planilha. O programa lê .xlsx, .xlsm, .csv e .txt.";
    public const string Sped = "Este arquivo é do SPED. Use Importar SPED, no menu da empresa.";

    public const string Nota = "Este arquivo é uma nota fiscal em XML, e não uma planilha. Use Abrir nota fiscal, no menu.";
    public const string OutroDocumentoFiscal = "Este arquivo é um documento fiscal em XML que o programa ainda não lê. Aqui entram só planilhas.";

    public bool EhSped => ehSped;

    public bool EhNota => ehNota;
}

/// <param name="Cortada">Passou do limite, e o resto ficou de fora.</param>
public sealed record AbaLida(IReadOnlyList<LinhaDaPlanilha> Linhas, bool Cortada = false)
{
    public int Ocultas => Linhas.Count(l => l.Oculta);
}

/// <summary>Uma planilha escolhida pela pessoa. Fica na memória: nada é extraído nem gravado.</summary>
public abstract class ArquivoDePlanilha
{
    public const int MaximoDeLinhas = 200_000, MaximoDeColunas = 200;
    /// <summary>O que aparece na célula de uma fórmula que o Excel nunca calculou.</summary>
    internal const string FormulaSemValor = "#SEM RESULTADO";
    internal const long MaiorArquivo = 50_000_000;

    /// <summary>Os nomes das abas à vista no Excel, na ordem. O CSV tem uma, sem nome.</summary>
    public abstract IReadOnlyList<string> Abas { get; }

    /// <summary>Lê uma aba inteira. Avisa quantas linhas já leu.</summary>
    public abstract AbaLida Ler(int aba, IProgress<int>? progresso = null, CancellationToken cancelar = default);

    /// <summary>O começo do arquivo diz o que ele é. O nome e a extensão não contam.</summary>
    /// <exception cref="ErroDaPlanilha">Com o que dizer à pessoa.</exception>
    public static ArquivoDePlanilha Abrir(Stream arquivo)
    {
        var bytes = Tudo(arquivo);
        ReadOnlySpan<byte> b = bytes;
        if (b.StartsWith("PK"u8))
        {
            return new LeitorDeXlsx(bytes);
        }
        if (b.StartsWith((ReadOnlySpan<byte>)[0xD0, 0xCF, 0x11, 0xE0]))
        {
            // Com senha, o Excel guarda o .xlsx inteiro dentro do formato antigo.
            throw new ErroDaPlanilha(b.IndexOf(Encoding.Unicode.GetBytes("EncryptedPackage")) >= 0 ? ErroDaPlanilha.ComSenha : ErroDaPlanilha.Antiga);
        }
        var texto = Texto(bytes);
        var comeco = texto.AsSpan().TrimStart();
        if (comeco.StartsWith("|0000|"))
        {
            throw new ErroDaPlanilha(ErroDaPlanilha.Sped, ehSped: true);
        }
        if (comeco.StartsWith("<"))
        {
            // O endereço do projeto da NF-e e dos outros documentos fiscais vem logo no começo.
            var abertura = comeco[..Math.Min(comeco.Length, 2000)];
            if (abertura.Contains("portalfiscal.inf.br/nfe", StringComparison.Ordinal))
            {
                throw new ErroDaPlanilha(ErroDaPlanilha.Nota, ehNota: true);
            }
            throw new ErroDaPlanilha(abertura.Contains("portalfiscal.inf.br", StringComparison.Ordinal) ? ErroDaPlanilha.OutroDocumentoFiscal : ErroDaPlanilha.Pagina);
        }
        return comeco.StartsWith("%PDF") ? throw new ErroDaPlanilha(ErroDaPlanilha.NaoEhPlanilha) : new LeitorDeCsv(texto);
    }

    private static byte[] Tudo(Stream arquivo)
    {
        // O tamanho declarado pode mentir: conta o que chega.
        using var memoria = new MemoryStream();
        var bloco = new byte[81_920];
        int lidos;
        while ((lidos = arquivo.Read(bloco)) > 0)
        {
            memoria.Write(bloco, 0, lidos);
            if (memoria.Length > MaiorArquivo)
            {
                throw new ErroDaPlanilha(ErroDaPlanilha.Grande);
            }
        }
        return memoria.ToArray();
    }

    private static string Texto(byte[] bytes)
    {
        ReadOnlySpan<byte> b = bytes;
        var (letras, marca) = b.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) ? (Encoding.UTF8, 3)
            : b.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]) ? (Encoding.Unicode, 2)
            : b.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]) ? (Encoding.BigEndianUnicode, 2)
            : (Utf8.IsValid(b) ? Encoding.UTF8 : CodePagesEncodingProvider.Instance.GetEncoding(1252)!, 0);
        var texto = letras.GetString(bytes, marca, bytes.Length - marca);
        return texto.Contains('\0', StringComparison.Ordinal) ? throw new ErroDaPlanilha(ErroDaPlanilha.NaoEhPlanilha) : texto;
    }
}

/// <summary>Texto separado por ponto e vírgula, tabulação, barra ou vírgula.</summary>
internal sealed partial class LeitorDeCsv(string texto) : ArquivoDePlanilha
{
    private const int LinhasDaAmostra = 20;

    // Na dúvida, a primeira: a vírgula também separa os centavos.
    private static readonly char[] Separadores = ['\t', ';', '|', ','];

    public override IReadOnlyList<string> Abas { get; } = [""];

    public override AbaLida Ler(int aba, IProgress<int>? progresso = null, CancellationToken cancelar = default)
    {
        // O Excel aceita dizer o separador na primeira linha, e não a mostra.
        var declarado = texto.StartsWith("sep=", StringComparison.OrdinalIgnoreCase) && texto.Length > 4 ? texto[4] : (char?)null;
        var separador = declarado ?? Descobrir(texto);
        var linhas = TextoEmLinhas.Ler(texto, separador, MaximoDeLinhas + 1, cancelar).ToList();
        var cortada = linhas.RemoveAll(l => l.Numero > MaximoDeLinhas) > 0;
        if (separador == ',' && !linhas.Exists(l => l.Celulas.Any(c => ComCentavos().IsMatch(c))))
        {
            // Quem separa as colunas com vírgula separa os centavos com ponto: 1,234.5 é 1.234,5.
            linhas = [.. linhas.Select(l => l with { Celulas = [.. l.Celulas.Select(c => DeFora().IsMatch(c) ? c.Replace(",", "").Replace('.', ',') : c)] })];
        }
        progresso?.Report(linhas.Count);
        return new([.. linhas.Where(l => declarado is null || l.Numero > 1).Select(l => l.Celulas.Count > MaximoDeColunas ? l with { Celulas = [.. l.Celulas.Take(MaximoDeColunas)] } : l)], cortada);
    }

    [GeneratedRegex(@"^-?[\d.]*\d,\d{1,2}$")]
    private static partial Regex ComCentavos();

    [GeneratedRegex(@"^-?(\d+|\d{1,3}(,\d{3})+)(\.\d+)?$")]
    private static partial Regex DeFora();

    /// <summary>O que aparece em mais linhas, contando só fora das aspas.</summary>
    private static char Descobrir(string texto)
    {
        var quantas = new int[Separadores.Length];
        var nesta = new bool[Separadores.Length];
        var (linhas, entreAspas) = (0, false);
        for (var i = 0; i < texto.Length && linhas < LinhasDaAmostra; i++)
        {
            if (texto[i] == '"')
            {
                entreAspas = !entreAspas;
            }
            else if (!entreAspas && texto[i] == '\n')
            {
                Fechar();
            }
            else if (!entreAspas && Array.IndexOf(Separadores, texto[i]) is >= 0 and var qual)
            {
                nesta[qual] = true;
            }
        }
        Fechar();
        return Separadores[Array.IndexOf(quantas, quantas.Max())];

        void Fechar()
        {
            for (var s = 0; s < nesta.Length; s++)
            {
                quantas[s] += nesta[s] ? 1 : 0;
                nesta[s] = false;
            }
            linhas++;
        }
    }
}
