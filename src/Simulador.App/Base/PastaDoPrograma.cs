using System.IO;
using System.Text;

namespace Simulador.App.Base;

/// <summary>
/// A pasta em que o programa lembra as coisas entre uma vez e outra. Nada sai do computador.
/// Sem pasta, ou sem permissão, ele lembra só enquanto está aberto.
/// </summary>
public sealed class PastaDoPrograma(string? caminho = null)
{
    private const int EmUso = unchecked((int)0x80070020);

    private readonly Dictionary<string, string> _semPasta = [];

    public static PastaDoPrograma DoUsuario => new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SimuladorReforma"));

    public string? Caminho => caminho;

    /// <summary>Por que o programa não está lembrando nada. Vazio quando está tudo certo.</summary>
    public string Motivo { get; private set; } = "";

    public string? Ler(string nome) =>
        _semPasta.GetValueOrDefault(nome) ?? (caminho is null ? null : Tentar(() => File.Exists(Em(nome)) ? File.ReadAllText(Em(nome)) : null));

    public void Gravar(string nome, string texto)
    {
        var gravou = caminho is not null && Tentar(() =>
        {
            Directory.CreateDirectory(caminho);
            Arquivos.Gravar(Em(nome), texto);
            return true;
        });
        if (gravou)
        {
            _semPasta.Remove(nome);
            Motivo = "";
        }
        else
        {
            _semPasta[nome] = texto;
        }
    }

    public void Apagar(string nome)
    {
        _semPasta.Remove(nome);
        if (Directory.Exists(caminho))
        {
            Tentar(() =>
            {
                File.Delete(Em(nome));
                return true;
            });
        }
    }

    /// <summary>Os nomes que combinam com o modelo, como em "recuperacao-*.json".</summary>
    public IReadOnlyList<string> Achar(string modelo) =>
        Directory.Exists(caminho) ? Tentar(() => Directory.GetFiles(caminho, modelo).Select(c => Path.GetFileName(c)).Order(StringComparer.Ordinal).ToList()) ?? [] : [];

    /// <summary>Segura um arquivo até ser solto ou o programa acabar, mesmo por queda. Nulo quando outro programa já o segura.</summary>
    public IDisposable? Travar(string nome)
    {
        if (caminho is null)
        {
            return null;
        }
        try
        {
            Directory.CreateDirectory(caminho);
            return new FileStream(Em(nome), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (e.HResult != EmUso)
            {
                NaoDeu();
            }
            return null;
        }
    }

    private string Em(string nome) => Path.Combine(caminho!, nome);

    private T? Tentar<T>(Func<T> fazer)
    {
        try
        {
            return fazer();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            NaoDeu();
            return default;
        }
    }

    private void NaoDeu() => Motivo = $"Não consegui gravar em {caminho}. O programa funciona, mas não lembra nada depois de fechado.";
}

public static class Arquivos
{
    /// <summary>Grava ao lado e troca: se algo falhar no meio, o arquivo antigo continua inteiro.</summary>
    public static void Gravar(string caminho, string texto)
    {
        var novo = $"{caminho}.{Path.GetRandomFileName()}";
        try
        {
            File.WriteAllText(novo, texto, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(novo, caminho, overwrite: true);
        }
        catch
        {
            File.Delete(novo);
            throw;
        }
    }
}
