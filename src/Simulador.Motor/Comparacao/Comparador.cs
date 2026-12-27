namespace Simulador.Motor;

/// <summary>A venda hoje e em cada período da transição.</summary>
public static class Comparador
{
    public static Resultado Comparar(Operacao op, Hipoteses h, ITabelas t)
    {
        var hoje = CalculoHoje.Calcular(op, h, t);
        if (MotivoSemConta(op, h, t) is { } motivo)
        {
            return new Resultado(hoje, [], [], [], [new Aviso("sem-conta", motivo)]);
        }
        var periodos = Periodos(op, h, t);
        var teste = t.Periodos(h.InicioDaCobranca).Where(p => p.EhTeste).Select(p => p.Id).ToHashSet();
        return new Resultado(
            hoje,
            periodos,
            [CreditosDoComprador.Calcular(hoje, true, op, t), .. periodos.Select(a => CreditosDoComprador.Calcular(a, teste.Contains(a.Periodo), op, t))],
            EfeitoDosPontos.Calcular(op, h, t, periodos),
            Avisos(op, h, t, hoje));
    }

    /// <summary>Só a venda, sem o comprador nem os avisos. Quem chama confere antes se há conta.</summary>
    public static IReadOnlyList<Apuracao> Periodos(Operacao op, Hipoteses h, ITabelas t)
    {
        var hoje = CalculoHoje.Calcular(op, h, t);
        return [.. t.Periodos(h.InicioDaCobranca).Select(p => h.Preco == HipoteseDePreco.SegurarPreco
            ? CalculoReforma.CalcularComPrecoFinal(hoje.PrecoFinal, op, p, h, t)
            : CalculoReforma.Calcular(hoje.PrecoLiquido, op, p, h, t))];
    }

    /// <summary>O que a conta da empresa precisa avisar sobre o PIS e a Cofins desta venda. Vazio quando nada.</summary>
    public static IReadOnlyList<Aviso> AvisosDaEmpresa(Operacao op, Hipoteses h, ITabelas t) =>
        // Só a venda que veio da EFD ou é monofásica tem o que dizer: nas outras, a conta não é refeita.
        PisCofinsDeHoje.Marca(op) is PisCofinsDeHoje.Declarado or PisCofinsDeHoje.DaOperacao || t.RegraDoPisCofins(op.Produto)?.Tipo is not null
            ? [.. AvisosDoPisCofins.Da(op, CalculoHoje.Calcular(op, h, t), h, t).Where(a => a.Codigo is "pis-cofins-efd" or "monofasico-revenda" || a.Codigo.StartsWith("simples-monofasico", StringComparison.Ordinal))]
            : [];

    /// <summary>O que o DAS desta venda não mostra: o Seletivo de quem fabrica e o ISS que o serviço não paga.</summary>
    public static IReadOnlyList<Aviso> AvisosDoDas(Operacao op, Hipoteses h, ITabelas t) =>
        [.. AvisosDaEmpresa(op, h, t).Where(a => a.Codigo is "simples-monofasico-bebidas" or "simples-monofasico-fabrica" or "simples-monofasico-anexo" or "simples-monofasico-confirmar"),
            .. ForaDoDas(op, h, t)];

    private static List<Aviso> ForaDoDas(Operacao op, Hipoteses h, ITabelas t)
    {
        var avisos = new List<Aviso>();
        if (op.Vendedor != RegimeVendedor.SimplesNacional)
        {
            return avisos;
        }
        if (op.Papel == PapelDoVendedor.Fabrica && SeletivoDoProduto(op, h, t) is not null)
        {
            avisos.Add(new("seletivo-simples", "O Seletivo é pago fora do DAS. Esta conta mostra só o DAS."));
        }
        if (op.Tipo == TipoOperacao.Servico && t.RegraDoServico(op.Produto) is not null)
        {
            avisos.Add(new("simples-sem-iss", "O DAS desta conta traz a parte do ISS, que este serviço não paga. Confira o anexo e as regras do Simples para ele."));
        }
        return avisos;
    }

    /// <summary>Só o que se avisa do crédito de quem compra: na compra de uma empresa, o DAS do fornecedor não é assunto.</summary>
    public static IReadOnlyList<Aviso> AvisosDoCredito(Operacao op, Hipoteses h, ITabelas t) => [.. AvisosDoPisCofins.DoCredito(op, h, t)];

    /// <summary>O monofásico do PIS e da Cofins vale até o mês anterior ao começo da CBS.</summary>
    public static string UltimoMesDoMonofasico(Hipoteses h) => h.InicioDaCobranca == Hipoteses.Marco ? "fevereiro de 2027" : "dezembro de 2026";

    /// <summary>A resposta sobre o PIS e a Cofins que falta. Sem ela, nem a conta de hoje existe.</summary>
    public static string? FaltaDoPisCofins(Operacao op, Hipoteses h, ITabelas t) => PisCofinsDeHoje.Da(op, t, h).Pendencia;

    /// <summary>Nulo quando a venda pode ser calculada.</summary>
    public static string? MotivoSemConta(Operacao op, Hipoteses h, ITabelas t)
    {
        var classe = t.Classificacao(op.Classificacao);
        if (!classe.TemConta)
        {
            return classe.MotivoSemConta;
        }
        if (PisCofinsDeHoje.Da(op, t, h).Pendencia is { } semResposta)
        {
            return semResposta;
        }
        return op.Papel == PapelDoVendedor.Fabrica ? SeletivoDoProduto(op, h, t)?.MotivoSemConta : null;
    }

    private static ProdutoDoSeletivo? SeletivoDoProduto(Operacao op, Hipoteses h, ITabelas t) =>
        op.Tipo == TipoOperacao.Mercadoria ? t.Seletivo(op.Produto, op.CategoriaDoSeletivo, t.Periodos(h.InicioDaCobranca)[^1]) : null;

    private static List<Aviso> Avisos(Operacao op, Hipoteses h, ITabelas t, Apuracao hoje)
    {
        var avisos = new List<Aviso>();
        void Avisar(bool quando, string codigo, string texto)
        {
            if (quando)
            {
                avisos.Add(new Aviso(codigo, texto));
            }
        }

        var classe = t.Classificacao(op.Classificacao);
        var simples = op.Vendedor == RegimeVendedor.SimplesNacional;
        var seletivo = SeletivoDoProduto(op, h, t) is not null;
        var servico = op.Tipo == TipoOperacao.Servico;
        var zero = classe is { ReducaoCbs: 100, ReducaoIbs: 100 };
        var barOuHotel = classe.Codigo is "200047" or "200048";

        Avisar(zero && !simples, "reducao-100", "Este produto não paga CBS nem IBS. Quem compra também não toma crédito deles.");
        Avisar(!zero && !classe.DaCreditoAoComprador && op.CompradorEhEmpresa && !simples, "sem-credito", barOuHotel
            ? "Quem compra de bares e hotéis não toma crédito de CBS e IBS."
            : "Pela regra deste produto, quem compra não toma crédito de CBS e IBS.");
        Avisar(classe.Ressalva is not null && !simples, "ressalva", classe.Ressalva ?? "");
        Avisar(seletivo && op.Papel == PapelDoVendedor.Revende, "seletivo-revenda", "O Seletivo já foi pago pelo fabricante. Aqui ele faz parte do custo.");
        Avisar(seletivo && op.Papel == PapelDoVendedor.Importa, "seletivo-importacao", "O Seletivo foi pago na entrada no país. Aqui ele faz parte do custo.");
        Avisar(op.TemDifal && op.CompradorEhEmpresa && !simples, "difal-comprador", "Se a empresa que compra for contribuinte do ICMS, é ela quem paga o DIFAL.");
        Avisar(servico && op.PagaIcms && op.Origem != op.Destino && !simples, "servico-entre-estados", "De um estado para outro, vale a alíquota do campo ICMS. Se houver DIFAL, ele fica de fora desta conta.");
        // A ordem é a que o CSV e o PDF da venda sempre tiveram.
        avisos.AddRange(ForaDoDas(op, h, t));
        Avisar(simples && op.Simples!.Receita12Meses > SimplesNacional.Sublimite, "sublimite", "Nessa faixa, ICMS, ISS e IBS não entram no DAS. Esta conta mostra só a parte de dentro.");
        Avisar(!simples && CalculoHoje.AliquotaDoIpi(op) != 0, "ipi", "O IPI vai a zero quando a CBS começa, menos para produtos da Zona Franca. A lista ainda não saiu.");
        avisos.AddRange(AvisosDoPisCofins.Da(op, hoje, h, t));
        return avisos;
    }
}
