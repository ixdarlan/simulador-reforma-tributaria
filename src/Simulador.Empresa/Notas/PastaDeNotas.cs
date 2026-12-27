using System.IO.Enumeration;

namespace Simulador.Empresa.Notas;

/// <summary>Um arquivo por ler. O caminho não fica guardado.</summary>
public sealed record ArquivoPorLer(string Nome, Func<Stream> Abrir);

/// <param name="Problemas">Um por motivo, com os nomes de alguns arquivos.</param>
public sealed record NotasLidas(IReadOnlyList<NotaFiscal> Notas, IReadOnlySet<string> Canceladas, IReadOnlyList<string> Problemas)
{
    public static NotasLidas Nenhuma { get; } = new([], new HashSet<string>(), []);

    public NotasLidas Com(NotasLidas outras) =>
        new([.. Notas, .. outras.Notas], Canceladas.Union(outras.Canceladas).ToHashSet(), outras.Problemas);
}

/// <summary>Lê as notas e os eventos de uma pasta. Um arquivo que não serve não impede os outros.</summary>
public static class PastaDeNotas
{
    /// <summary>Um mês de loja pequena tem menos que isto, e a memória não cresce sem fim.</summary>
    public const int Maximo = 5_000;

    private const int Fundo = 5;

    public const string NaoAbriu = "Não consegui abrir. Veja se está aberto em outro programa.";

    /// <summary>Os XML da pasta e das pastas dentro dela. Atalho de pasta não é seguido.</summary>
    /// <exception cref="ErroDaNota">Pasta com arquivos demais, sem nenhum ou que não abre.</exception>
    public static IReadOnlyList<string> Arquivos(string pasta)
    {
        try
        {
            var xml = new FileSystemEnumerable<string>(pasta, (ref FileSystemEntry e) => e.ToFullPath(), Opcoes)
            {
                ShouldIncludePredicate = (ref FileSystemEntry e) => !e.IsDirectory && EhXml(ref e),
                ShouldRecursePredicate = SemAtalho,
            };
            var achados = xml.Take(Maximo + 1).ToList();
            return achados.Count > Maximo ? throw new ErroDaNota(Demais)
                : achados.Count == 0 ? throw new ErroDaNota("Esta pasta não tem nenhum arquivo .xml.")
                : [.. achados.Order(StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception e) when (NaoAbre(e))
        {
            throw new ErroDaNota("Não consegui abrir esta pasta.");
        }
    }

    /// <summary>Quantas entradas se olham na linha da tela, ao soltar uma pasta.</summary>
    public const int Olhadas = 500;

    /// <summary>Se vale mandar a pasta para a leitura. Para no primeiro XML, e numa pasta grande não olha até o fim.</summary>
    public static bool PodeTerNotas(string pasta)
    {
        try
        {
            var vistos = 0;
            var entradas = new FileSystemEnumerable<bool>(pasta, (ref FileSystemEntry e) => !e.IsDirectory && EhXml(ref e), Opcoes)
            {
                ShouldRecursePredicate = SemAtalho,
            };
            foreach (var xml in entradas)
            {
                if (xml || ++vistos >= Olhadas)
                {
                    return true;
                }
            }
            return false;
        }
        catch (Exception e) when (NaoAbre(e))
        {
            return false;
        }
    }

    // Sem pular por atributo de atalho: o arquivo guardado na nuvem também tem um, e a nota sumiria da soma sem aviso.
    private static EnumerationOptions Opcoes => new()
    {
        RecurseSubdirectories = true,
        MaxRecursionDepth = Fundo,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
    };

    private static bool EhXml(ref FileSystemEntry e) => e.FileName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);

    private static bool SemAtalho(ref FileSystemEntry e) => e.ToFileSystemInfo().LinkTarget is null;

    private static bool NaoAbre(Exception e) => e is IOException or UnauthorizedAccessException or System.Security.SecurityException;

    public static string Demais => $"São mais de {Maximo} arquivos. Separe as notas de um mês numa pasta.";

    public static NotasLidas Ler(IReadOnlyList<ArquivoPorLer> arquivos, IProgress<decimal>? progresso = null, CancellationToken cancelar = default)
    {
        if (arquivos.Count > Maximo)
        {
            return new([], new HashSet<string>(), [Demais]);
        }
        List<NotaFiscal> notas = [];
        HashSet<string> canceladas = new(StringComparer.Ordinal);
        Dictionary<string, List<string>> problemas = new(StringComparer.Ordinal);
        for (var i = 0; i < arquivos.Count; i++)
        {
            cancelar.ThrowIfCancellationRequested();
            try
            {
                using var aberto = arquivos[i].Abrir();
                var (nota, cancelada) = LeitorDaNfe.LerArquivo(aberto);
                if (nota is not null)
                {
                    notas.Add(nota);
                }
                if (cancelada is not null)
                {
                    canceladas.Add(cancelada);
                }
            }
            catch (Exception e) when (e is ErroDaNota or IOException or UnauthorizedAccessException)
            {
                var porQue = e is ErroDaNota ? e.Message : NaoAbriu;
                if (!problemas.TryGetValue(porQue, out var quais))
                {
                    problemas[porQue] = quais = [];
                }
                quais.Add(arquivos[i].Nome);
            }
            progresso?.Report((decimal)(i + 1) / arquivos.Count);
        }
        return new(notas, canceladas, [.. problemas.Select(p => $"{Quais(p.Value)}: {p.Key}")]);
    }

    private static string Quais(List<string> nomes) =>
        nomes.Count <= 3 ? string.Join(", ", nomes) : $"{nomes.Count} arquivos, como {string.Join(", ", nomes.Take(2))}";
}
