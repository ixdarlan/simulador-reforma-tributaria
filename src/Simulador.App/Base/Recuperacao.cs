namespace Simulador.App.Base;

/// <summary>
/// O que ainda não foi salvo, guardado para o caso de o programa cair. Cada janela tem um número e segura a trava dele
/// enquanto está aberta. Quem consegue segurar a trava de outra sabe que ela caiu.
/// </summary>
public sealed class Recuperacao : IDisposable
{
    private const int MaisJanelas = 99;
    private readonly PastaDoPrograma _pasta;
    private readonly List<(string Nome, IDisposable Trava)> _caidas = [];
    private readonly IDisposable? _trava;
    private readonly string _nome = "";

    public Recuperacao(PastaDoPrograma pasta)
    {
        _pasta = pasta;
        foreach (var nome in pasta.Achar("recuperacao-*.json"))
        {
            if (pasta.Travar(Trava(nome)) is { } trava)
            {
                _caidas.Add((nome, trava));
            }
        }
        // As travas das que caíram continuam seguras até a resposta: esta janela não pega o número de nenhuma delas.
        for (var n = 1; n <= MaisJanelas && _trava is null && pasta.Motivo.Length == 0; n++)
        {
            _nome = $"recuperacao-{n}.json";
            _trava = pasta.Travar(Trava(_nome));
        }
    }

    /// <summary>O que uma janela que caiu deixou. Nulo quando não há, ou quando já teve resposta.</summary>
    public string? Caida => _caidas.Count == 0 ? null : _pasta.Ler(_caidas[0].Nome);

    public bool TemCaida => _caidas.Count > 0;

    /// <summary>A pessoa respondeu sobre a primeira: ela some, e a próxima aparece.</summary>
    public void EsquecerCaida()
    {
        var (nome, trava) = _caidas[0];
        _caidas.RemoveAt(0);
        _pasta.Apagar(nome);
        trava.Dispose();
    }

    public void Guardar(string texto)
    {
        if (_trava is not null)
        {
            _pasta.Gravar(_nome, texto);
        }
    }

    public void Apagar()
    {
        if (_trava is not null)
        {
            _pasta.Apagar(_nome);
        }
    }

    /// <summary>Solta as travas sem apagar nada.</summary>
    public void Dispose()
    {
        _trava?.Dispose();
        _caidas.ForEach(c => c.Trava.Dispose());
        _caidas.Clear();
    }

    private static string Trava(string nome) => nome.Replace(".json", ".trava", StringComparison.Ordinal);
}
