namespace Simulador.Empresa;

/// <summary>O que o CST do ICMS diz da substituição tributária. A EFD e a planilha usam a mesma lista.</summary>
public static class CstDoIcms
{
    /// <summary>10, 30, 60 e 70, e os do Ajuste SINIEF 39/2023: 12, 13, 52, 72 e 74. Aceita a origem na frente.</summary>
    public static bool TemSt(string cst) => SemOrigem(cst) is "10" or "12" or "13" or "30" or "52" or "60" or "70" or "72" or "74";

    /// <summary>Combustível com o ICMS cobrado uma vez só: não é substituição comum.</summary>
    public static bool DeCombustivel(string cst) => SemOrigem(cst) is "02" or "15" or "53" or "61";

    /// <summary>"Outras": pode ou não ter substituição.</summary>
    public static bool PodeTerSt(string cst) => SemOrigem(cst) is "90";

    private static string SemOrigem(string cst) => cst.Length >= 2 ? cst[^2..] : "";
}
