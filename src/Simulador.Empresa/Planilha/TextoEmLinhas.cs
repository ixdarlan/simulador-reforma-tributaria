using System.Text;

namespace Simulador.Empresa.Planilha;

/// <param name="Numero">A linha do que foi copiado ou do arquivo, a partir de 1.</param>
public sealed record LinhaDaPlanilha(int Numero, IReadOnlyList<string> Celulas)
{
    /// <summary>Escondida no Excel, à mão ou por um filtro.</summary>
    public bool Oculta { get; init; }

    public string Na(int coluna) => coluna >= 0 && coluna < Celulas.Count ? Celulas[coluna] : "";

    public bool Vazia => Celulas.All(c => c.Length == 0);
}

/// <summary>Do texto copiado do Excel, ou de um CSV, as linhas com as células limpas.</summary>
public static class TextoEmLinhas
{
    /// <summary>Uma célula do Excel não passa disto: aspas abertas por mais tempo são só letra.</summary>
    private const int MaiorCelula = 32_767;

    /// <summary>As linhas vazias ficam de fora, mas contam no número das outras.</summary>
    public static IReadOnlyList<LinhaDaPlanilha> Ler(string texto) => Ler(texto, Separador(texto), int.MaxValue, default);

    internal static IReadOnlyList<LinhaDaPlanilha> Ler(string texto, char separador, int maximo, CancellationToken cancelar)
    {
        List<LinhaDaPlanilha> linhas = [];
        List<string> celulas = [];
        var numero = 1;
        for (var i = 0; i <= texto.Length && numero <= maximo;)
        {
            cancelar.ThrowIfCancellationRequested();
            var (celula, fim) = Celula(texto, i, separador);
            celulas.Add(Limpar(celula));
            if (fim >= texto.Length || texto[fim] == '\n')
            {
                var linha = new LinhaDaPlanilha(numero++, celulas);
                if (!linha.Vazia)
                {
                    linhas.Add(linha);
                }
                celulas = [];
            }
            i = fim + 1;
        }
        return linhas;
    }

    private static (string Celula, int Fim) Celula(string texto, int inicio, char separador)
    {
        if (inicio < texto.Length && texto[inicio] == '"' && EntreAspas(texto, inicio, separador) is { } achada)
        {
            return achada;
        }
        var fim = inicio;
        while (fim < texto.Length && texto[fim] != separador && texto[fim] != '\n')
        {
            fim++;
        }
        return (texto[inicio..fim], fim);
    }

    /// <summary>Nulo quando as aspas são do nome: "Especial" para bolo.</summary>
    private static (string Celula, int Fim)? EntreAspas(string texto, int inicio, char separador)
    {
        var celula = new StringBuilder();
        for (var i = inicio + 1; i < texto.Length && i - inicio <= MaiorCelula; i++)
        {
            if (texto[i] != '"')
            {
                celula.Append(texto[i]);
            }
            else if (i + 1 < texto.Length && texto[i + 1] == '"')
            {
                celula.Append('"');
                i++;
            }
            else
            {
                var fim = i + 1;
                while (fim < texto.Length && texto[fim] == '\r')
                {
                    fim++;
                }
                return fim >= texto.Length || texto[fim] == separador || texto[fim] == '\n' ? (celula.ToString(), fim) : null;
            }
        }
        return null;
    }

    private static char Separador(string texto)
    {
        if (texto.Contains('\t', StringComparison.Ordinal))
        {
            return '\t';
        }
        var titulo = texto.TrimStart('\r', '\n', ' ').Split('\n')[0];
        if (texto.Contains(';', StringComparison.Ordinal))
        {
            return ';';
        }
        // A vírgula também separa os centavos: só com uma linha de títulos ela divide as colunas.
        return titulo.Contains(',', StringComparison.Ordinal) && !titulo.Any(char.IsAsciiDigit) && Palpite.PareceTitulo(titulo.Split(',')) ? ',' : ';';
    }

    public static string Limpar(string celula) =>
        string.Join(' ', celula.Replace('\u00a0', ' ').Split(['\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)).Trim();
}
