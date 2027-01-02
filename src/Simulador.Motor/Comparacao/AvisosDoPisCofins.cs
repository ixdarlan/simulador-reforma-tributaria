using System.Globalization;

namespace Simulador.Motor;

/// <summary>Que regra valeu, e o que muda em relação ao que a EFD declarou.</summary>
internal static class AvisosDoPisCofins
{
    private static readonly NumberFormatInfo Br = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

    public static IEnumerable<Aviso> Da(Operacao op, Apuracao hoje, Hipoteses h, ITabelas t)
    {
        if (op.Tipo != TipoOperacao.Mercadoria)
        {
            yield break;
        }
        if (op is { Tipo: TipoOperacao.Mercadoria, Comprador: TipoComprador.LucroReal or TipoComprador.LucroPresumido, CompradorRevende: true, AtividadeDoComprador: AtividadeDoComprador.Varejo }
            && SimplesNacional.Monofasico(op, t) == PisCofinsDeHoje.Bebidas && h.InicioDaCobranca > Hipoteses.Janeiro)
        {
            yield return new("bebida-varejo-2027", "A proibição de o varejista de bebida fria tomar crédito de PIS e Cofins (Lei 13.097, art. 29) fala em revenda até 31/12/2026, e não há ato para janeiro e fevereiro de 2027. A conta segue sem o crédito.");
        }
        if (op.Vendedor == RegimeVendedor.SimplesNacional)
        {
            foreach (var aviso in DoSimples(op, h, t))
            {
                yield return aviso;
            }
            foreach (var doCredito in DoCredito(op, h, t))
            {
                yield return doCredito;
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

    /// <summary>O que o crédito mostrado a quem compra deixa em dúvida.</summary>
    public static IEnumerable<Aviso> DoCredito(Operacao op, Hipoteses h, ITabelas t)
    {
        if (op is not { Tipo: TipoOperacao.Mercadoria, Vendedor: RegimeVendedor.SimplesNacional, Comprador: TipoComprador.LucroReal or TipoComprador.LucroPresumido, CompradorRevende: true }
            || op.Creditos?.PisCofins is not null || t.RegraDoPisCofins(op.Produto) is not { Tipo: { } tipo } regra)
        {
            yield break;
        }
        var mes = Comparador.UltimoMesDoMonofasico(h);
        if (regra.Confirmar && op.Hoje.RegraDoPisCofins != regra.Id)
        {
            // "manual" é o Não de quem respondeu: o produto não é da lista, e o crédito não está em dúvida.
            // Os 9,25% só existem no Lucro Real.
            if (op.Comprador == TipoComprador.LucroReal && op.Hoje.RegraDoPisCofins != PisCofinsDeHoje.Manual)
            {
                yield return new("simples-monofasico-credito", $"Se o produto é mesmo monofásico, quem compra para revender não toma os 9,25% de PIS e Cofins até {mes}: o custo mostrado está a menos.");
            }
        }
        else if (tipo == PisCofinsDeHoje.Bebidas && op.AtividadeDoComprador is null)
        {
            yield return new("simples-monofasico-atacado", $"Bebida fria de fornecedor do Simples dá crédito de 1,98% de PIS e Cofins a quem é atacadista ou fabricante no Lucro Real ou Presumido (Lei 13.097, arts. 30 e 31). Responda se quem compra é fabricante, atacado ou varejo: sem a resposta, a conta não credita, e o custo pode estar a mais até {mes}.");
        }
    }

    /// <summary>O que o monofásico faz com o DAS desta venda, ou o que a conta não consegue dizer dele.</summary>
    private static IEnumerable<Aviso> DoSimples(Operacao op, Hipoteses h, ITabelas t)
    {
        if (t.RegraDoPisCofins(op.Produto) is not { Tipo: { } tipo } regra)
        {
            yield break;
        }
        var mes = Comparador.UltimoMesDoMonofasico(h);
        if (regra.Confirmar && op.Hoje.RegraDoPisCofins != regra.Id)
        {
            // "manual" é o Não de quem respondeu.
            if (op.Hoje.RegraDoPisCofins != PisCofinsDeHoje.Manual)
            {
                // Na bebida, o atacado paga dentro do DAS.
                var saem = tipo == PisCofinsDeHoje.Bebidas ? "podem sair" : "saem";
                yield return new("simples-monofasico-confirmar", $"Se o produto é mesmo de \"{regra.Nome}\" ({regra.Lei}), o PIS e a Cofins {saem} do DAS até {mes}, e o imposto mostrado pode estar errado. Responda em \"É da lista?\".");
            }
            yield break;
        }
        if (op.Papel == PapelDoVendedor.Revende)
        {
            if (DaRevenda(op, tipo, mes, t) is { } revenda)
            {
                yield return revenda;
            }
            yield break;
        }
        yield return DeQuemFabrica(op, regra, mes, t);
        if (op.Simples?.Anexo == AnexoSimples.I)
        {
            yield return new("simples-monofasico-anexo", "A Receita manda quem fabrica ou importa monofásico calcular o DAS pelo Anexo II (Perguntas e Respostas do Simples, 7.3). A conta está no Anexo I: confira o anexo.");
        }
    }

    private static Aviso DeQuemFabrica(Operacao op, RegraDoPisCofins regra, string mes, ITabelas t)
    {
        if (SimplesNacional.PagaPisCofinsAParte(op, t))
        {
            return new("simples-monofasico", $"Até {mes}, o PIS e a Cofins saem do DAS e são pagos à parte, pelas alíquotas do produto ({regra.Lei}), sobre o preço inteiro. Não tirar o ICMS dessa base é interpretação: não há norma sobre o ICMS pago no DAS. Confira com o contador.");
        }
        var inicio = $"Até {mes}, quem fabrica ou importa e é do Simples também tira o PIS e a Cofins do DAS";
        // Fora das bebidas, o que se paga à parte é mais do que o que sai do DAS.
        return new("simples-monofasico-fabrica", regra.Tipo == PisCofinsDeHoje.Bebidas
            ? $"{inicio}, que são pagos à parte, e a alíquota está em aberto. O programa ainda não faz essa conta."
            : $"{inicio} e os paga à parte. {PisCofinsDeHoje.Monofasico(op, regra, t, null).Pendencia} O imposto mostrado está a menos.");
    }

    private static Aviso? DaRevenda(Operacao op, string tipo, string mes, ITabelas t)
    {
        if (SimplesNacional.SemPisCofinsNoDas(op, t))
        {
            return new("simples-monofasico", $"Até {mes}, o DAS sai sem o PIS e a Cofins: na revenda de monofásico, quem fabrica ou importa já os recolheu (LC 123, art. 18, § 4º-A, I). A comparação com a reforma usa o custo de compra de hoje: falta o novo preço do fornecedor.");
        }
        // Em bebidas o zero é só do varejista: o atacado paga dentro do DAS (Lei 13.097, arts. 25, § 2º, e 28).
        return tipo == PisCofinsDeHoje.Bebidas && op.Revenda is null
            ? new("simples-monofasico-bebidas", $"Se a venda de bebidas é no varejo, o PIS e a Cofins saem do DAS até {mes} (Lei 13.097, art. 28, § 2º), e o DAS de hoje é menor que o mostrado. Responda se a venda é no atacado ou no varejo para a conta separar.")
            : null;
    }

    private const string DaNota = "O PIS e a Cofins são os da nota fiscal: valem para aquela venda, e não para o produto.";

    private static string? DaEfd(Operacao op, Apuracao hoje, PisCofinsDeHoje usado, ITabelas t)
    {
        var marca = PisCofinsDeHoje.Marca(op);
        if (marca == PisCofinsDeHoje.DaOperacao)
        {
            // Na alíquota comum do regime, a venda não tem tratamento próprio: não há o que avisar.
            if (op.Hoje.RegraDoPisCofins is "operacao" or "operacao.nota" && op.Hoje.PisCofins == PisCofinsHoje.Normal)
            {
                return null;
            }
            return op.Hoje.RegraDoPisCofins switch
            {
                "operacao.07" => "A EFD traz esta venda como isenta (CST 07), e vale o declarado. O corte de 10% da LC 224 pode existir e não aparece no item (NT 012/2026).",
                "operacao.zonaFranca" => "Venda para a Zona Franca ou área de livre comércio: vale o que a EFD declarou. Falta resposta sobre o corte de 10% da LC 224 nessas vendas.",
                // Sem o ".nota", alíquota informada só vem de nota somada em versão anterior.
                "operacao.nota" => DaNota,
                "operacao" when op.Hoje.PisCofins == PisCofinsHoje.Informado => DaNota,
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
