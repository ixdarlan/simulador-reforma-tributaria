using System.Runtime.CompilerServices;

namespace Simulador.Relatorio;

/// <summary>
/// Uma linha que a tela refaz a cada conta. Duas linhas com o mesmo texto são duas: se fossem iguais, o WPF
/// guardaria a leitura da antiga para a nova, e o leitor de tela receberia um erro quando a antiga saísse da memória.
/// </summary>
public abstract record LinhaRefeita
{
    public virtual bool Equals(LinhaRefeita? outra) => ReferenceEquals(this, outra);

    public override int GetHashCode() => RuntimeHelpers.GetHashCode(this);
}
