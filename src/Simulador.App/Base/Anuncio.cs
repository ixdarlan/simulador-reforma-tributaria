using System.Windows;
using System.Windows.Threading;

namespace Simulador.App.Base;

/// <summary>
/// Diz em voz alta uma frase da tela quando ela muda e a pessoa para de mexer.
/// Sem a espera, cada letra digitada cortaria a leitura da anterior.
/// </summary>
internal sealed class Anuncio
{
    private readonly DispatcherTimer _espera = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Func<string> _frase;
    private string _dita;

    public Anuncio(UIElement quem, Func<string> frase)
    {
        _frase = frase;
        _dita = frase();
        _espera.Tick += (_, _) =>
        {
            _espera.Stop();
            var nova = _frase();
            if (nova != _dita && nova.Length > 0)
            {
                Leitor.Dizer(quem, nova);
            }
            _dita = nova;
        };
    }

    /// <summary>Algo na tela mudou: a espera recomeça.</summary>
    public void Mexeu()
    {
        _espera.Stop();
        _espera.Start();
    }

    public void Parar() => _espera.Stop();
}
