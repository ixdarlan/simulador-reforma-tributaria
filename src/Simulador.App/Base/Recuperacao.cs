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
        // A lista de produtos vai em arquivo à parte, com o mesmo número: a 2.5.1 apagaria o que não entende.
        var deixados = pasta.Achar("recuperacao-*.json").Concat(pasta.Achar("cadastro-*.json").Select(n => n.Replace("cadastro-", "recuperacao-", StringComparison.Ordinal)));
        foreach (var nome in deixados.Distinct().Order(StringComparer.Ordinal))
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

    /// <summary>A lista de produtos que a mesma janela deixou. Nulo quando não há.</summary>
    public string? CadastroDaCaida => _caidas.Count == 0 ? null : _pasta.Ler(Cadastro(_caidas[0].Nome));

    public bool TemCaida => _caidas.Count > 0;

    /// <summary>A pessoa respondeu sobre a primeira: ela some, e a próxima aparece.</summary>
    public void EsquecerCaida()
    {
        var (nome, trava) = _caidas[0];
        _caidas.RemoveAt(0);
        _pasta.Apagar(nome);
        _pasta.Apagar(Cadastro(nome));
        trava.Dispose();
    }

    /// <summary>Guarda a venda e a empresa desta janela ou, com nulo, esquece o que estava guardado delas.</summary>
    public void Guardar(string? texto)
    {
        if (_trava is null)
        {
            return;
        }
        if (texto is null)
        {
            _pasta.Apagar(_nome);
        }
        else
        {
            _pasta.Gravar(_nome, texto);
        }
    }

    public void Apagar()
    {
        if (_trava is not null)
        {
            _pasta.Apagar(_nome);
            _pasta.Apagar(Cadastro(_nome));
        }
    }

    /// <summary>Guarda a lista de produtos desta janela ou, com nulo, esquece a que estava guardada.</summary>
    public void GuardarCadastro(string? texto)
    {
        if (_trava is null)
        {
            return;
        }
        if (texto is null)
        {
            _pasta.Apagar(Cadastro(_nome));
        }
        else
        {
            _pasta.Gravar(Cadastro(_nome), texto);
        }
    }

    /// <summary>Solta as travas sem apagar nada.</summary>
    public void Dispose()
    {
        _trava?.Dispose();
        _caidas.ForEach(c => c.Trava.Dispose());
        _caidas.Clear();
    }

    private static string Cadastro(string nome) => nome.Replace("recuperacao-", "cadastro-", StringComparison.Ordinal);

    private static string Trava(string nome) => nome.Replace(".json", ".trava", StringComparison.Ordinal);
}
