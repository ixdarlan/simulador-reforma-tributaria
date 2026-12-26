using System.Globalization;

namespace Simulador.Motor;

/// <summary>Que regra valeu, e o que muda em relação ao que a EFD declarou.</summary>
internal static class AvisosDoPisCofins
{
    private static readonly NumberFormatInfo Br = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

    public static IEnumerable<Aviso> Da(Operacao op, Apuracao hoje, ITabelas t)
    {
        if (op.Vendedor == RegimeVendedor.SimplesNacional || op.Tipo != TipoOperacao.Mercadoria)
        {
            yield break;
        }
        var usado = PisCofinsDeHoje.Da(op, t);
        if (usado.Regra is { } regra)
        {
            var quanto = usado.Modo == PisCofinsHoje.Zero ? "alíquota zero" : "alíquota zero com o corte de 10% da LC 224";
            yield return new("pis-cofins-regra", $"PIS e Cofins pela regra do produto: {quanto} ({regra.Lei}: {regra.Nome}).");
        }
        if (DaEfd(op, hoje, usado, t) is { } texto)
        {
            yield return new("pis-cofins-efd", texto);
        }
    }

    private static string? DaEfd(Operacao op, Apuracao hoje, PisCofinsDeHoje usado, ITabelas t)
    {
        var marca = PisCofinsDeHoje.Marca(op);
        if (marca == PisCofinsDeHoje.DaOperacao)
        {
            return op.Hoje.RegraDoPisCofins switch
            {
                "operacao.07" => "A EFD traz esta venda como isenta (CST 07), e vale o declarado. O corte de 10% da LC 224 pode existir e não aparece no item (NT 012/2026).",
                "operacao.zonaFranca" => "Venda para a Zona Franca ou área de livre comércio: vale o que a EFD declarou. Falta resposta sobre o corte de 10% da LC 224 nessas vendas.",
                _ => "O PIS e a Cofins são os que a EFD declarou: o benefício é daquela venda, e não do produto.",
            };
        }
        if (marca != PisCofinsDeHoje.Declarado)
        {
            return null;
        }
        if (usado.Regra is null)
        {
            // Antes da 2.6.0, a alíquota do CST 02 era calculada errada, e o arquivo não guarda a base para refazer.
            if (op.Hoje.RegraDoPisCofins == "declarado.antigo" && op.Hoje.PisCofins == PisCofinsHoje.Informado)
            {
                return "A alíquota de PIS e Cofins deste produto veio de uma EFD importada em versão anterior, que a calculava errada. Importe a EFD de novo.";
            }
            return op.Hoje.PisCofins == PisCofinsHoje.Normal ? null
                : "O PIS e a Cofins vêm da EFD: as tabelas do programa não têm regra para este produto. Confira com o contador.";
        }
        var declarado = PisCofinsDeHoje.DaVenda(op, t);
        var (antes, depois) = (declarado.Pis.Valor + declarado.Cofins.Valor, usado.Pis.Valor + usado.Cofins.Valor);
        if (antes == depois)
        {
            return null;
        }
        if (antes < depois)
        {
            return "A EFD traz este produto com alíquota zero. Pela lei, ele paga 10% da alíquota normal, e esse corte não aparece no item da EFD (NT 012/2026). A conta usa a lei.";
        }
        var pago = hoje.Memoria.First(l => l.Id == "basePisCofins").Valor * antes / 100;
        var daLei = depois == 0 ? "zero" : "de 10% da normal";
        return $"A EFD traz este produto como tributado (R$ {pago.ToString("#,##0.00", Br)}). Pela lei, a alíquota é {daLei}. A conta usa a lei. Confira com o contador: pode haver imposto pago a mais.";
    }
}
