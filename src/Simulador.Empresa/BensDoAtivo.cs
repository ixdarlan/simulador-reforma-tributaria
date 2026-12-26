using Simulador.Motor;
using static Simulador.Motor.Operando;

namespace Simulador.Empresa;

/// <param name="CreditoNaHora">CBS e IBS, inteiros, na compra. Hoje, PIS e Cofins de quem está no Lucro Real.</param>
/// <param name="IcmsPorMes">O crédito de ICMS, que vem em 48 parcelas. Não está no custo.</param>
public sealed record BemNoPeriodo(string Periodo, decimal Preco, decimal CreditoNaHora, decimal IcmsPorMes, Situacao Situacao, IReadOnlyList<LinhaDeMemoria> Memoria)
{
    public decimal Custo => Preco - CreditoNaHora;
}

/// <summary>Uma máquina comprada em cada período: o preço, o que volta na hora e o que volta aos poucos.</summary>
public static class BensDoAtivo
{
    public const int MesesDoIcms = 48;

    /// <summary>Hoje e depois cada período. O bem precisa ter conta: quem chama confere antes.</summary>
    public static IReadOnlyList<BemNoPeriodo> Calcular(Grupo bem, DadosDaEmpresa e, Hipoteses h, ITabelas t)
    {
        var dele = bem.Operacao.Creditos;
        // Máquina da produção dá PIS e Cofins no Lucro Real, mesmo sem ser para revenda (Lei 10.637, art. 3º, VI). O ICMS vai à parte.
        var g = CalculoDaEmpresa.DaEmpresa(bem with { Operacao = bem.Operacao with { Creditos = new(false, dele?.PisCofins ?? true, dele?.CbsEIbs) } }, e);
        var tomaIcms = e.Regime != RegimeVendedor.SimplesNacional && !bem.FaltaResponder && (dele?.Icms ?? true);
        string[] periodos = [CalculoHoje.Id, .. t.Periodos(h.InicioDaCobranca).Select(p => p.Id)];
        return [.. CalculoDaEmpresa.DaCompra(g, e, h, t).Select((l, i) =>
        {
            var m = new Memoria();
            var icms = tomaIcms ? l.Icms : 0;
            var porMes = m.Registrar("bem.icms", $"Crédito de ICMS por mês, em {MesesDoIcms} vezes", icms == 0 ? "nenhum" : $"{{0}} ÷ {MesesDoIcms}", icms == 0 ? [] : [Reais("ICMS da nota", icms)],
                decimal.Round(icms / MesesDoIcms, 2, MidpointRounding.AwayFromZero), l.Situacao, [t.Norma("lc87.20")]);
            return new BemNoPeriodo(periodos[i], l.Preco, l.Preco - l.Fica, porMes, l.Situacao, [.. l.Memoria, .. m.Linhas]);
        })];
    }
}
