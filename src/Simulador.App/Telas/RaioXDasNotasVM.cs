using Simulador.App.Base;
using Simulador.Empresa.Notas;
using Simulador.Parametros;

namespace Simulador.App.Telas;

/// <summary>
/// O Raio X das notas somadas na página Importar. Usa as notas que já estão na memória: nenhum arquivo é lido de novo e
/// nada é salvo nem exportado.
/// </summary>
public sealed class RaioXDasNotasVM(TabelasEmbutidas tabelas, ImportarVM importar) : Observavel
{
    private const int MaximoDeNotas = 100;

    private CancellationTokenSource _cancelar = new();
    private NotasSeparadas? _conferidas;
    private IReadOnlyList<NotaConferida> _comPontos = [];

    /// <summary>A conferência em andamento, ou a última.</summary>
    public Task Conta { get; private set; } = Task.CompletedTask;

    public bool TemNotas => importar.DasNotas is not null;

    public bool SemNotas => !TemNotas;

    public bool Ocupada { get; private set; }

    public string Resumo { get; private set; } = "";

    public IReadOnlyList<NotaConferida> Notas => _comPontos.Count > MaximoDeNotas ? [.. _comPontos.Take(MaximoDeNotas)] : _comPontos;

    public string Sobra => _comPontos.Count > MaximoDeNotas ? $"E mais {_comPontos.Count - MaximoDeNotas} notas com pontos para olhar." : "";

    public bool TemSobra => _comPontos.Count > MaximoDeNotas;

    /// <summary>Confere quando a página aparece e as notas mudaram desde a última vez.</summary>
    public void Mostrar(bool naTela)
    {
        var separadas = importar.DasNotas?.Item1;
        if (!naTela || separadas == _conferidas)
        {
            return;
        }
        _cancelar.Cancel();
        var cancelar = (_cancelar = new()).Token;
        (_conferidas, _comPontos, Resumo, Ocupada) = (separadas, [], "", separadas is not null);
        Avisar();
        if (separadas is not null)
        {
            Conta = Conferir(separadas, cancelar);
        }
    }

    private async Task Conferir(NotasSeparadas separadas, CancellationToken cancelar)
    {
        RaioXDasNotas raioX;
        try
        {
            raioX = await Task.Run(() => RaioXDasNotas.Conferir(separadas, tabelas, cancelar), CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        if (cancelar.IsCancellationRequested)
        {
            return;
        }
        (_comPontos, Resumo, Ocupada) = (raioX.ComPontos, raioX.Resumo, false);
        Avisar();
    }
}
