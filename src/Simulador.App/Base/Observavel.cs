using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace Simulador.App.Base;

public abstract class Observavel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Mudar<T>(ref T campo, T valor, [CallerMemberName] string nome = "")
    {
        if (EqualityComparer<T>.Default.Equals(campo, valor))
        {
            return false;
        }
        campo = valor;
        Avisar(nome);
        return true;
    }

    /// <summary>Sem nome, avisa que tudo mudou.</summary>
    protected void Avisar(string nome = "") => PropertyChanged?.Invoke(this, new(nome));
}

public sealed class Comando(Action<object?> fazer) : ICommand
{
    public event EventHandler? CanExecuteChanged { add { } remove { } }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => fazer(parameter);
}

/// <summary>Uma opção de lista: o valor, o nome que a pessoa lê e, na lista aberta, o que ela quer dizer.</summary>
public sealed record Opcao<T>(T Valor, string Nome, string Detalhe = "")
{
    public override string ToString() => Nome;
}
