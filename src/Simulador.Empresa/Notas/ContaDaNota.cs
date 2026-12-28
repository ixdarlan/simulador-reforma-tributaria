using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Empresa.Notas;

/// <summary>O que a nota não diz. A sugestão sai do que ela traz; a pessoa troca.</summary>
/// <param name="Regime">Só quando a nota não diz: Lucro Real ou Presumido. Nulo: ninguém respondeu.</param>
/// <param name="Receita12Meses">Só no Simples.</param>
public sealed record RespostasDaNota(RegimeVendedor? Regime, AnexoSimples Anexo, decimal? Receita12Meses, TipoComprador Comprador, bool CompradorRevende)
{
    public static RespostasDaNota Sugeridas(NotaFiscal n)
    {
        // As alíquotas de cada regime aparecem na nota de quem vende produto comum.
        var real = n.Itens.Any(i => i is { Pis: 1.65m, Cofins: 7.6m });
        var presumido = n.Itens.Any(i => i is { Pis: 0.65m, Cofins: 3 });
        var consumidor = n is { ConsumidorFinal: true, Contribuinte: false };
        return new(
            real == presumido ? null : real ? RegimeVendedor.LucroReal : RegimeVendedor.LucroPresumido,
            n.Itens.Any(ContaDaNota.EhDeFabrica) ? AnexoSimples.II : AnexoSimples.I,
            null,
            consumidor ? TipoComprador.ConsumidorFinal : TipoComprador.LucroReal,
            // Quem tem inscrição e compra como consumidor final é empresa que usa o que compra.
            !n.ConsumidorFinal);
    }
}

/// <summary>Um item, ou a nota inteira, em um período.</summary>
/// <param name="Preco">O que o cliente paga.</param>
/// <param name="Credito">O que o cliente recupera. Zero para quem não toma crédito.</param>
public sealed record ValoresDaNota(decimal Preco, decimal Imposto, decimal Credito);

/// <param name="Periodos">Na ordem de <see cref="ContaCalculada.Periodos"/>.</param>
public sealed record ItemCalculado(ItemDaNota Item, IReadOnlyList<ValoresDaNota> Periodos);

public sealed record ItemFora(ItemDaNota Item, string Motivo);

/// <param name="Periodos">"hoje" e cada período da transição.</param>
/// <param name="Falta">O que responder para haver conta. Com algo aqui, não há itens calculados.</param>
/// <param name="Diferenca">O total que a nota diz menos a soma dos itens que entram nele.</param>
public sealed record ContaCalculada(
    IReadOnlyList<string> Periodos,
    IReadOnlyList<Situacao> Situacoes,
    IReadOnlyList<ItemCalculado> Itens,
    IReadOnlyList<ItemFora> Fora,
    IReadOnlyList<string> Falta,
    IReadOnlyList<string> Avisos,
    decimal Diferenca)
{
    public decimal NaConta => Itens.Sum(i => i.Item.NaNota);

    public decimal ForaDaConta => Fora.Where(f => f.Item.NoTotal).Sum(f => f.Item.NaNota);

    public ValoresDaNota Total(int periodo) => Somar(Itens, periodo);

    public static ValoresDaNota Somar(IEnumerable<ItemCalculado> itens, int periodo) => itens.Aggregate(
        new ValoresDaNota(0, 0, 0),
        (soma, i) => new(soma.Preco + i.Periodos[periodo].Preco, soma.Imposto + i.Periodos[periodo].Imposto, soma.Credito + i.Periodos[periodo].Credito));
}

/// <summary>
/// A nota como uma soma de vendas do motor de sempre (decisão 12): cada item é uma operação, com os valores e as
/// alíquotas que a nota declara. Item que o programa não sabe calcular fica fora, com o motivo.
/// </summary>
public static class ContaDaNota
{
    /// <summary>CFOP de venda de produção própria, pelos três últimos números.</summary>
    private static readonly HashSet<string> DeFabrica = ["101", "103", "105", "109", "111", "113", "116", "118", "122", "124", "125", "401", "402"];

    internal static bool EhDeFabrica(ItemDaNota i) => i.Cfop.Length == 4 && DeFabrica.Contains(i.Cfop[1..]);

    public static ContaCalculada Calcular(NotaFiscal n, RespostasDaNota r, Hipoteses h, TabelasEmbutidas t)
    {
        IReadOnlyList<string> periodos = [CalculoHoje.Id, .. t.Periodos(h.InicioDaCobranca).Select(p => p.Id)];
        var simples = !n.VendedorPessoa && n.Crt is 1 or 2;
        List<string> falta = [];
        if (!n.VendedorPessoa && n.Crt == 3 && r.Regime is not (RegimeVendedor.LucroReal or RegimeVendedor.LucroPresumido))
        {
            falta.Add("Falta dizer o regime de quem emitiu: Lucro Real ou Presumido.");
        }
        if (simples && r.Receita12Meses is not (>= 0 and <= Validador.LimiteDoSimples))
        {
            falta.Add(r.Receita12Meses is null
                ? "Falta dizer a receita de quem emitiu nos últimos 12 meses."
                : "O Simples vai até R$ 4.800.000,00 em 12 meses.");
        }
        List<ItemCalculado> itens = [];
        List<ItemFora> fora = [];
        SortedDictionary<string, List<string>> avisos = new(StringComparer.Ordinal);
        var situacoes = periodos.Select(_ => Situacao.Oficial).ToArray();
        foreach (var item in n.Itens)
        {
            if (PorQueFora(n, item) is { } motivo)
            {
                fora.Add(new(item, motivo));
                continue;
            }
            if (falta.Count > 0)
            {
                continue;
            }
            var op = Operacao(n, item, r, t);
            if (Validador.Validar(op, h) is [var erro, ..])
            {
                fora.Add(new(item, erro.Texto));
                continue;
            }
            var conta = Comparador.Comparar(op, h, t);
            if (conta.Periodos.Count == 0)
            {
                fora.Add(new(item, conta.Avisos[0].Texto));
                continue;
            }
            Apuracao[] apuracoes = [conta.Hoje, .. conta.Periodos];
            itens.Add(new(item, [.. apuracoes.Select((a, i) =>
            {
                situacoes[i] = (Situacao)Math.Max((int)situacoes[i], (int)a.Situacao);
                return new ValoresDaNota(a.PrecoFinal, a.TotalTributos, conta.Custos[i].Creditos);
            })]));
            foreach (var aviso in Avisos(conta, op, item, t))
            {
                if (!avisos.TryGetValue(aviso, out var de))
                {
                    avisos[aviso] = de = [];
                }
                de.Add(item.Nome);
            }
        }
        return new(periodos, situacoes, itens, fora, falta,
            [.. DaNota(n), .. avisos.Select(a => $"{Quais(a.Value)}: {a.Key}")],
            n.Total - n.Itens.Where(i => i.NoTotal).Sum(i => i.NaNota));
    }

    private static string Quais(List<string> nomes) => nomes.Count <= 3 ? string.Join(", ", nomes) : $"{string.Join(", ", nomes.Take(3))} e mais {nomes.Count - 3}";

    // Os do PIS e Cofins que falam da EFD não valem para a nota.
    private static IEnumerable<string> Avisos(Resultado conta, Operacao op, ItemDaNota item, ITabelas t)
    {
        foreach (var aviso in conta.Avisos.Where(a => a.Codigo != "pis-cofins-efd"))
        {
            yield return aviso.Texto;
        }
        if (op.Vendedor != RegimeVendedor.SimplesNacional && op.Papel == PapelDoVendedor.Revende && item.CstDoPis == "04"
            && t.RegraDoPisCofins(op.Produto)?.Tipo is not null)
        {
            yield return "O PIS e a Cofins deste produto já vêm no preço do fornecedor e saem em março de 2027. A comparação com a reforma usa o custo de compra de hoje: falta o novo preço do fornecedor.";
        }
    }

    /// <summary>O que se supõe de quem vende sem CNPJ, e o que fica fora da conta por isso.</summary>
    internal const string AvisoDoVendedorPessoa =
        "Vendedor pessoa física: sem crédito de PIS, Cofins, CBS e IBS nesta conta. Supusemos que não é contribuinte de CBS e IBS, e o preço dele fica igual ao de hoje. "
        + "Se for produtor rural não contribuinte, quem está no regime regular pode ter crédito presumido (LC 214, art. 168), que o programa não calcula. "
        + "A agroindústria pode ter crédito presumido de PIS e Cofins (Lei 10.925, art. 8º), também não calculado. O custo pode estar a mais.";

    private static IEnumerable<string> DaNota(NotaFiscal n)
    {
        if (n.VendedorPessoa)
        {
            yield return AvisoDoVendedorPessoa;
        }
        if (n.DeTeste)
        {
            yield return "Esta é uma nota de teste da Sefaz, sem valor fiscal.";
        }
        if (!n.DePlanilha)
        {
            yield return n.Autorizada
                ? "O XML da nota não mostra se ela foi cancelada depois. Confira no seu emissor."
                : "O arquivo não traz o protocolo de autorização. Pode ser uma nota que não foi enviada ou foi recusada.";
        }
        if (n.Crt == 2)
        {
            yield return "Quem emitiu passou do sublimite do Simples: o ICMS é pago fora do DAS, e esta conta mostra só o DAS.";
        }
    }

    /// <summary>O que já se sabe pela nota, sem perguntar nada. Nulo: o item entra na conta.</summary>
    /// <param name="compra">A empresa é quem recebe.</param>
    internal static string? PorQueFora(NotaFiscal n, ItemDaNota i, bool compra = false)
    {
        if (!i.NoTotal)
        {
            return "Este item não entra no total da nota.";
        }
        if (n.Crt == 4)
        {
            return "Quem emitiu é MEI, que paga um valor fixo por mês.";
        }
        var movimento = Movimentos.Ler(i.Cfop);
        if (n.Devolucao || movimento is Movimento.DevolucaoDeVenda or Movimento.DevolucaoDeCompra)
        {
            return "Devolução: não é venda.";
        }
        if (n.Finalidade == 3)
        {
            return "Nota de ajuste: não é venda.";
        }
        // Na planilha, a compra é uma linha de entrada.
        if (n.Entrada && !(compra && n.DePlanilha))
        {
            return "Nota de entrada: o programa calcula a venda, pela nota de quem vende.";
        }
        if (PorQueOProdutoFicaFora(n, i) is { } produto)
        {
            return produto;
        }
        if (movimento is not Movimento.Venda && !(compra && movimento is Movimento.Compra))
        {
            return movimento switch
            {
                Movimento.Exportacao => "Exportação não entra nesta conta.",
                Movimento.Transferencia => "Transferência entre filiais não é venda.",
                _ => $"O CFOP {i.Cfop} não é de venda.",
            };
        }
        // A UF de fora na compra gravaria uma empresa que depois não abre.
        if (compra && (n.UfDoEmitente == "EX" || n.UfDoDestino is "EX" or ""))
        {
            return "Compra sem a UF, ou de fora do país, não entra nesta conta.";
        }
        if (!compra && n.UfDoDestino.Length == 0)
        {
            return "Sem a UF do cliente, não dá para saber o ICMS desta venda.";
        }
        return !compra && n.UfDoDestino == "EX" ? "Exportação não entra nesta conta." : i.CstDoPis == "03" ? "PIS e Cofins por unidade: o programa não calcula." : null;
    }

    /// <summary>O que é do produto, e vale também para a devolução dele.</summary>
    internal static string? PorQueOProdutoFicaFora(NotaFiscal n, ItemDaNota i)
    {
        if (i.Servico)
        {
            return "Serviço com ISS dentro da NF-e ainda não é calculado.";
        }
        // CSOSN tem três números, e os dois últimos não querem dizer o mesmo que no CST: 102 não é combustível.
        var cst = i.CstDoIcms.Length == 2 ? i.CstDoIcms : "";
        if (i.Combustivel || CstDoIcms.DeCombustivel(cst))
        {
            return "Combustível, com imposto cobrado uma vez só: o programa não calcula.";
        }
        if (TemSt(i))
        {
            return "ICMS com substituição tributária: o programa não calcula.";
        }
        // Sem o código, a conta daria a alíquota cheia a um produto que pode ter outra.
        return n.DePlanilha && i.Ncm.Length == 0 ? "Falta a regra do produto: a planilha não traz o NCM." : null;
    }

    internal static bool TemSt(ItemDaNota i) =>
        i.St != 0 || i.CstDoIcms is "201" or "202" or "203" or "500" || Movimentos.TemSt(i.Cfop, i.CstDoIcms.Length == 2 ? i.CstDoIcms : "");

    internal static Operacao Operacao(NotaFiscal n, ItemDaNota i, RespostasDaNota r, TabelasEmbutidas t)
    {
        // Pessoa não é do Simples nem tem regime a perguntar: o PIS e a Cofins dela são zero, seja qual for.
        var vendedor = n.VendedorPessoa ? RegimeVendedor.LucroPresumido : n.Crt is 1 or 2 ? RegimeVendedor.SimplesNacional : r.Regime!.Value;
        var valor = i.Valor + i.Frete + i.Seguro + i.Outras - i.Desconto;
        var op = new Operacao
        {
            Tipo = TipoOperacao.Mercadoria,
            Valor = i.Valor,
            Frete = i.Frete,
            Seguro = i.Seguro,
            Outras = i.Outras,
            Desconto = i.Desconto,
            Vendedor = vendedor,
            VendedorNaoContribuinte = n.VendedorPessoa,
            // Compra de pessoa física não dá crédito de PIS e Cofins (Leis 10.637 e 10.833, art. 3º, § 3º, I).
            Creditos = n.VendedorPessoa ? new(null, false, null) : null,
            // IPI em venda que não é de produção própria é de quem importou.
            Papel = EhDeFabrica(i) ? PapelDoVendedor.Fabrica : i.Ipi > 0 ? PapelDoVendedor.Importa : PapelDoVendedor.Revende,
            Comprador = r.Comprador,
            CompradorRevende = r.Comprador != TipoComprador.ConsumidorFinal && r.CompradorRevende,
            Origem = n.UfDoEmitente,
            Destino = n.UfDoDestino,
            Hoje = new()
            {
                Icms = i.IcmsNoDestino ?? i.Icms,
                IcmsInterestadual = n.UfDoEmitente == n.UfDoDestino ? null : i.Icms,
                Fcp = i.Fcp,
                ReducaoDaBase = i.ReducaoDaBase,
                // Pelo valor, para valer também o IPI cobrado por unidade.
                Ipi = valor > 0 ? decimal.Round(i.Ipi / valor * 100, 6) : 0,
            },
            Simples = vendedor == RegimeVendedor.SimplesNacional ? new(r.Anexo, r.Receita12Meses!.Value, decimal.Round(r.Receita12Meses!.Value / 12, 2)) : null,
        };
        if (i.Ncm.Length > 0 && t.Busca.PorCodigo(i.Ncm, null) is { Servico: false } p)
        {
            op = op with { Produto = p.Codigo, Classificacao = p.Classificacao.Codigo, CategoriaDoSeletivo = p.Seletivo?.Id };
        }
        return op with { Hoje = PisCofins(op, i, t) };
    }

    // O que a nota declara é o PIS e a Cofins de hoje: a marca "operacao" impede a regra do produto de trocar.
    // O ".nota" separa da EFD, para a tela não citar um arquivo que a pessoa não importou.
    private static TributosDeHoje PisCofins(Operacao op, ItemDaNota i, ITabelas t)
    {
        if (op.Vendedor == RegimeVendedor.SimplesNacional)
        {
            // Vai dentro do DAS. Da nota só interessa se quem vende diz que o produto é monofásico, quando o código não responde.
            return i.CstDoPis == "04" && t.RegraDoPisCofins(op.Produto) is { Confirmar: true } regra ? op.Hoje with { RegraDoPisCofins = regra.Id } : op.Hoje;
        }
        var declarado = op.Hoje with { RegraDoPisCofins = "operacao.nota" };
        // Pessoa física não paga PIS e Cofins sobre o que vende.
        if (op.VendedorNaoContribuinte)
        {
            return declarado with { PisCofins = PisCofinsHoje.Zero };
        }
        if (i is { Pis: 0, Cofins: 0 })
        {
            // Sem alíquota e sem um CST que diga por quê, vale a regra do produto.
            return i.CstDoPis is "04" or "05" or "06" or "07" or "08" or "09" ? declarado with { PisCofins = PisCofinsHoje.Zero } : op.Hoje;
        }
        var doRegime = (t.Pis(op.Vendedor, PisCofinsHoje.Normal).Valor, t.Cofins(op.Vendedor, PisCofinsHoje.Normal).Valor);
        return (i.Pis, i.Cofins) == doRegime ? declarado : declarado with { PisCofins = PisCofinsHoje.Informado, PisInformado = i.Pis, CofinsInformado = i.Cofins };
    }
}
