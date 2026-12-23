namespace Simulador.Motor;

/// <summary>As contas internas não arredondam. Só o número que aparece, e é ele que segue adiante.</summary>
public static class Arredondamento
{
    public static decimal Dinheiro(decimal valor, MidpointRounding modo) => decimal.Round(valor, 2, modo);

    public static decimal Aliquota(decimal valor, MidpointRounding modo) => decimal.Round(valor, 4, modo);

    /// <summary>De 18 para 0,18.</summary>
    public static decimal Fracao(decimal porcentagem) => porcentagem / 100m;
}
