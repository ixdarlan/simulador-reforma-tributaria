using System.Globalization;

namespace Simulador.Motor;

/// <summary>Que regra valeu, e o que muda em relação ao que a EFD declarou.</summary>
internal static class AvisosDoPisCofins
{
    private static readonly NumberFormatInfo Br = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

    private const string DasAMais = "o DAS mostrado está a mais: na revenda de monofásico, o PIS e a Cofins saem do DAS (LC 123, art. 18, § 4º-A, I), e o programa ainda não faz essa separação.";

    public static IEnumerable<Aviso> Da(Operacao op, Apuracao hoje, Hipoteses h, ITabelas t)
    {
        if (op.Tipo != TipoOperacao.Mercadoria)
        {
            yield break;
        }
        if (op.Vendedor == RegimeVendedor.SimplesNacional)
        {
            // A regra por produto não muda o DAS desta conta, mas a lei tira o PIS e a Cofins do monofásico revendido.
            if (op.Papel == PapelDoVendedor.Revende && t.RegraDoPisCofins(op.Produto) is { Tipo: { } tipo } doProduto
                && (!doProduto.Confirmar || op.Hoje.RegraDoPisCofins == doProduto.Id))
            {
                var mes = Comparador.UltimoMesDoMonofasico(h);
                // Em bebidas o zero é só do varejista: o atacado paga dentro do DAS (Lei 13.097, arts. 25, § 2º, e 28).
                if (tipo != PisCofinsDeHoje.Bebidas || op.Revenda == TipoDeRevenda.Varejo)
                {
                    yield return new("simples-monofasico", $"Até {mes}, {DasAMais}");
                }
                else if (op.Revenda is null)
                {
                    yield return new("simples-monofasico-bebidas", $"Se a venda de bebidas é no varejo, o DAS mostrado está a mais até {mes}. O PIS e a Cofins saem do DAS (Lei 13.097, art. 28, § 2º), e o programa ainda não faz essa separação.");
                }
            }
            yield break;
        }
        var usado = PisCofinsDeHoje.Da(op, t, h);
        if (usado.Regra is { } regra)
        {
            var quanto = usado.Modo switch
            {
                PisCofinsHoje.Zero => "alíquota zero",
                PisCofinsHoje.ZeroComCorte => "alíquota zero com o corte de 10% da LC 224",
                _ => "alíquota própria do produto",
            };
            yield return new("pis-cofins-regra", $"PIS e Cofins pela regra do produto: {quanto} ({regra.Lei}: {regra.Nome}).");
        }
        // Trocar o imposto de hoje por zero sem mexer no custo faz a reforma parecer pior do que é.
        if (usado is { Regra.Tipo: not null, Pendencia: null } && op.Papel == PapelDoVendedor.Revende && usado.Modo != PisCofinsHoje.Informado)
        {
            yield return new("monofasico-revenda", "O PIS e a Cofins deste produto já vêm no preço do fornecedor e saem em março de 2027. A comparação com a reforma usa o custo de compra de hoje: falta o novo preço do fornecedor.");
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
        if (usado.Regra is null || usado.Pendencia is not null)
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
        if (antes < depois && antes > 0)
        {
            return "A EFD traz este produto com alíquota menor que a da lei. A conta usa a lei. Confira com o contador.";
        }
        if (antes < depois && usado.Modo != PisCofinsHoje.ZeroComCorte)
        {
            return "A EFD traz este produto com alíquota zero, e pela lei ele paga. A conta usa a lei. Confira com o contador.";
        }
        if (antes < depois)
        {
            return "A EFD traz este produto com alíquota zero. Pela lei, ele paga 10% da alíquota normal, e esse corte não aparece no item da EFD (NT 012/2026). A conta usa a lei.";
        }
        var pago = hoje.Memoria.First(l => l.Id == "basePisCofins").Valor * antes / 100;
        var daLei = usado.Modo switch
        {
            PisCofinsHoje.Zero => "zero",
            PisCofinsHoje.ZeroComCorte => "de 10% da normal",
            _ => $"de {depois.ToString("0.##", Br)}%",
        };
        return $"A EFD traz este produto como tributado (R$ {pago.ToString("#,##0.00", Br)}). Pela lei, a alíquota é {daLei}. A conta usa a lei. Confira com o contador: pode haver imposto pago a mais.";
    }
}
