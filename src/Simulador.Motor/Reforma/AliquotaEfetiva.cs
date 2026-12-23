namespace Simulador.Motor;

public static class AliquotaEfetiva
{
    /// <summary>Alíquota × (1 − redução) × (1 − redutor do governo), com 4 casas.</summary>
    public static decimal Calcular(decimal aliquota, decimal reducao, decimal redutorDoGoverno, MidpointRounding modo) =>
        Arredondamento.Aliquota(
            aliquota * (1 - Arredondamento.Fracao(reducao)) * (1 - Arredondamento.Fracao(redutorDoGoverno)), modo);
}
