namespace Simulador.Sped;

/// <summary>O que uma nota é para a conta da empresa.</summary>
public enum Movimento { Outro, Venda, DevolucaoDeVenda, Compra, DevolucaoDeCompra, UsoEConsumo, Ativo, Exportacao, Transferencia }

/// <summary>Lê o CFOP e o CST do ICMS. O que o programa não conhece fica fora, e não vira venda nem compra.</summary>
public static class Movimentos
{
    // Os três últimos números. O primeiro diz se entra ou sai, e se é do estado, de fora dele ou do exterior.
    private static readonly HashSet<string> Vendas =
    [
        "101", "102", "103", "104", "105", "106", "107", "108", "109", "110", "111", "112", "113", "114", "115", "116", "117", "118", "119", "120", "122", "123", "124", "125",
        "401", "402", "403", "404", "405", "651", "652", "653", "654", "655", "656", "667",
    ];

    private static readonly HashSet<string> Compras =
    [
        "101", "102", "111", "113", "116", "117", "118", "120", "121", "122", "124", "125", "126", "128", "401", "403", "651", "652",
    ];

    private static readonly HashSet<string> Devolucoes = ["201", "202", "203", "204", "410", "411", "412", "413", "660", "661", "662"];

    private static readonly HashSet<string> Transferencias = ["151", "152", "153", "154", "155", "156", "408", "409", "552", "557", "658", "659"];

    public static Movimento Ler(string cfop)
    {
        if (cfop.Length != 4)
        {
            return Movimento.Outro;
        }
        var fim = cfop[1..];
        var entra = cfop[0] is '1' or '2' or '3';
        return cfop[0] switch
        {
            _ when Transferencias.Contains(fim) => Movimento.Transferencia,
            _ when Devolucoes.Contains(fim) => entra ? Movimento.DevolucaoDeVenda : cfop[0] is '5' or '6' or '7' ? Movimento.DevolucaoDeCompra : Movimento.Outro,
            '7' => Vendas.Contains(fim) ? Movimento.Exportacao : Movimento.Outro,
            '5' or '6' => Vendas.Contains(fim) ? Movimento.Venda : fim is "501" or "502" ? Movimento.Exportacao : Movimento.Outro,
            '1' or '2' or '3' => fim is "407" or "556" or "653" ? Movimento.UsoEConsumo : fim is "406" or "551" ? Movimento.Ativo : Compras.Contains(fim) ? Movimento.Compra : Movimento.Outro,
            _ => Movimento.Outro,
        };
    }

    /// <summary>ICMS cobrado antes, ou por quem vende, em nome dos outros.</summary>
    public static bool TemSt(string cfop, string cst = "") =>
        cfop.Length == 4 && cfop[1..] is "401" or "402" or "403" or "404" or "405" or "410" or "411" or "413" || (cst.Length >= 2 && cst[^2..] is "10" or "30" or "60" or "70");

    /// <summary>Cancelada, denegada ou com o número inutilizado.</summary>
    internal static bool NaoVale(string situacao) => situacao is "02" or "03" or "04" or "05";
}
