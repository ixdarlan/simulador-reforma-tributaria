namespace Simulador.App.Base;

/// <summary>
/// Os estados por que a simulação passou, para desfazer e refazer.
/// Teclas seguidas no mesmo campo, em menos de um segundo, contam como uma mudança.
/// </summary>
public sealed class Historico<T>(int limite = 100)
    where T : class, IEquatable<T>
{
    private static readonly TimeSpan Junta = TimeSpan.FromSeconds(1);
    private readonly List<T> _estados = [];
    private int _aqui = -1;
    private string _campo = "";
    private DateTimeOffset _quando;

    public bool PodeDesfazer => _aqui > 0;

    public bool PodeRefazer => _aqui < _estados.Count - 1;

    /// <summary>O último estado guardado, ou aquele a que se voltou.</summary>
    public T Atual => _estados[_aqui];

    /// <summary>Guarda como a simulação ficou. Só campo de digitar tem nome: sem nome, é sempre uma mudança à parte.</summary>
    public void Guardar(T estado, string campo, DateTimeOffset agora)
    {
        if (_aqui >= 0 && Atual.Equals(estado))
        {
            return;
        }
        var mesmoCampo = campo.Length > 0 && campo == _campo && PodeDesfazer;
        var seguida = mesmoCampo && agora - _quando < Junta;
        (_campo, _quando) = (campo, agora);
        if (mesmoCampo && _estados[_aqui - 1].Equals(estado))
        {
            // O campo voltou ao que era: para a simulação, é desfazer.
            _aqui--;
            return;
        }
        _estados.RemoveRange(_aqui + 1, _estados.Count - _aqui - 1);
        if (seguida)
        {
            _estados[_aqui] = estado;
            return;
        }
        _estados.Add(estado);
        if (_aqui == limite)
        {
            _estados.RemoveAt(0);
        }
        else
        {
            _aqui++;
        }
    }

    /// <summary>O estado de antes, ou nulo quando não há.</summary>
    public T? Desfazer() => PodeDesfazer ? Ir(-1) : null;

    public T? Refazer() => PodeRefazer ? Ir(1) : null;

    private T Ir(int passo)
    {
        _campo = "";
        return _estados[_aqui += passo];
    }
}
