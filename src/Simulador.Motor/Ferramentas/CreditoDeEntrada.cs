using static Simulador.Motor.Operando;

namespace Simulador.Motor;

/// <summary>As compras de uma venda, pelo valor da nota, de fornecedor do regime normal e para revenda ou insumo.</summary>
/// <param name="SemPisCofins">Alíquota zero, isento ou monofásico: hoje não há crédito de PIS e Cofins.</param>
public sealed record ComprasDaVenda(decimal ValorNasNotas, decimal Icms, bool SemPisCofins = false);

/// <param name="Usado">O que abate o imposto da venda.</param>
/// <param name="Saldo">O que passa do débito, por tributo. Não abate os outros nem vira dinheiro.</param>
public sealed record CreditoDeEntrada(decimal Usado, IReadOnlyDictionary<string, decimal> Saldo)
{
    public const string Icms = "ICMS", PisCofins = "PIS e Cofins", Cbs = "CBS", Ibs = "IBS";

    private static readonly (string Nome, Tributo[] Tributos)[] Grupos =
    [
        (Icms, [Tributo.Icms]),
        (PisCofins, [Tributo.Pis, Tributo.Cofins]),
        (Cbs, [Tributo.Cbs]),
        (Ibs, [Tributo.IbsEstado, Tributo.IbsMunicipio, Tributo.IbsDoDas]),
    ];

    /// <summary>
    /// Quem revende monofásico não credita a compra (Leis 10.637 e 10.833, art. 3º, I, "b"), e o que tem alíquota zero não
    /// pagou PIS e Cofins na entrada (art. 3º, § 2º, II). Só muda a conta de quem é do Lucro Real, que é quem tem esse crédito.
    /// Quem fabrica compra outra coisa, e o produto da venda não diz nada da compra dele.
    /// </summary>
    public static bool ProdutoSemCreditoDePisCofins(Operacao op, Hipoteses h, ITabelas t) =>
        op.Vendedor == RegimeVendedor.LucroReal && op.Tipo == TipoOperacao.Mercadoria && op.Papel == PapelDoVendedor.Revende
        && PisCofinsDeHoje.Da(op, t, h) is { Pendencia: null } venda
        // Só o zero que vem da regra do produto: o escolhido à mão pode ser só da venda, e aí a compra foi tributada (Lei 11.033, art. 17).
        && venda.Regra?.Tratamento is TratamentoDoPisCofins.Monofasico or TratamentoDoPisCofins.Zero or TratamentoDoPisCofins.ZeroComCorte;

    /// <summary>O que dizer na comparação quando o produto muda o crédito das compras. Cada frase diz o lado, se for só um.</summary>
    public static string AvisoDoProduto(Operacao a, Hipoteses ha, Operacao b, Hipoteses hb, ITabelas t)
    {
        (bool SemCredito, bool Atacado) Ver(Operacao op, Hipoteses h) => !ProdutoSemCreditoDePisCofins(op, h, t) ? default
            : op.Revenda == TipoDeRevenda.Atacado && PisCofinsDeHoje.Da(op, t, h).Regra?.Tipo == PisCofinsDeHoje.Bebidas ? (false, true) : (true, false);
        static string Lado(bool deA, bool deB) => deA && deB ? "" : deA ? " Em A." : " Em B.";
        var (x, y) = (Ver(a, ha), Ver(b, hb));
        var aviso = x.SemCredito || y.SemCredito
            ? " O produto é monofásico ou tem alíquota zero: a compra para revender não dá crédito de PIS e Cofins, mesmo sem marcar \"Sem PIS e Cofins\"." + Lado(x.SemCredito, y.SemCredito)
            : "";
        return x.Atacado || y.Atacado
            ? aviso + " Na bebida no atacado há crédito pelo valor da nota (Lei 13.097, art. 30), que esta conta não calcula: o imposto a pagar pode estar a mais." + Lado(x.Atacado, y.Atacado)
            : aviso;
    }

    /// <summary>O crédito que a compra dá a quem faz esta venda, tributo por tributo. O preço do fornecedor é o informado em todos os períodos.</summary>
    /// <param name="impostos">Os impostos da venda que entram na comparação, antes do crédito.</param>
    internal static (CreditoDeEntrada Credito, IReadOnlyList<LinhaDeMemoria> Memoria) Calcular(
        Apuracao venda, decimal impostos, Operacao op, ComprasDaVenda compras, Periodo? periodo, Hipoteses h, ITabelas t)
    {
        var comprador = op.Vendedor switch
        {
            RegimeVendedor.LucroReal => TipoComprador.LucroReal,
            RegimeVendedor.LucroPresumido => TipoComprador.LucroPresumido,
            _ => TipoComprador.SimplesNacional,
        };
        var compra = new Operacao
        {
            Tipo = TipoOperacao.Mercadoria,
            Valor = compras.ValorNasNotas,
            Vendedor = RegimeVendedor.LucroReal,
            Comprador = comprador,
            CompradorRevende = true,
            Origem = "",
            Destino = "",
            Creditos = compras.SemPisCofins || ProdutoSemCreditoDePisCofins(op, h, t) ? new(null, false, null) : null,
            Hoje = new() { Icms = compras.Icms },
        };
        var nota = periodo is null
            ? CalculoHoje.Calcular(compra, h, t)
            : CalculoReforma.CalcularComPrecoFinal(compras.ValorNasNotas, compra, periodo, h, t);
        var doFornecedor = CreditosDoComprador.Calcular(nota, periodo?.EhTeste ?? true, compra, t);

        var m = new Memoria();
        IReadOnlyList<Fonte> fontes = [.. doFornecedor.Memoria.SelectMany(l => l.Fontes).Append(t.Norma("metodo")).Distinct()];
        var situacao = venda.Situacao > nota.Situacao ? venda.Situacao : nota.Situacao;
        var usados = new List<Operando>();
        var saldo = new Dictionary<string, decimal>();
        foreach (var (nome, tributos) in Grupos)
        {
            var credito = tributos.Sum(x => doFornecedor.PorTributo.GetValueOrDefault(x));
            var debito = tributos.Sum(venda.Valor);
            // Sem ICMS na venda, o da compra não entra (LC 87, art. 20, § 3º).
            if (credito == 0 || (nome == Icms && debito == 0))
            {
                continue;
            }
            var abate = m.Registrar($"credito.{nome}", $"{nome}: crédito das compras que abate", "menor entre {0} e {1}",
                [Reais("débito da venda", debito), Reais("crédito das compras", credito)], Math.Min(credito, debito), situacao, fontes);
            usados.Add(Reais(nome, abate));
            if (credito > debito)
            {
                saldo[nome] = m.Registrar($"saldo.{nome}", $"{nome}: saldo credor, que não abate outro tributo", "{0} − {1}",
                    [Reais("crédito das compras", credito), Reais("débito da venda", debito)], credito - debito, situacao, fontes);
            }
        }
        var usado = m.Somar("creditoDasCompras", "Crédito das compras usado nesta venda", usados, "as compras não dão crédito a este regime", situacao, fontes);
        var aPagar = m.Registrar("aPagar", "Impostos da venda depois do crédito", "{0} − {1}", [Reais("impostos da venda", impostos), Reais("crédito usado", usado)], impostos - usado, situacao, fontes);
        m.Registrar("sobraDepoisDoCredito", "Sobra depois do crédito, sem descontar as compras", "{0} − {1}",
            [Reais("preço final", venda.PrecoFinal), Reais("impostos depois do crédito", aPagar)], venda.PrecoFinal - aPagar, situacao, fontes);
        return (new(usado, saldo), m.Linhas);
    }
}
