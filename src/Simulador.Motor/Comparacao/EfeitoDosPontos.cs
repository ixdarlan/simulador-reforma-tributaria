namespace Simulador.Motor;

/// <summary>Refaz a conta trocando uma escolha por vez e guarda quanto o preço muda.</summary>
public static class EfeitoDosPontos
{
    public static IReadOnlyList<EfeitoDePonto> Calcular(Operacao op, Hipoteses h, ITabelas t, IReadOnlyList<Apuracao> atual)
    {
        IEnumerable<(string Ponto, IEnumerable<(Operacao Op, Hipoteses H)> Trocas)> alternativas =
        [
            ("A1", [(op, h with { InicioDaCobranca = h.InicioDaCobranca == Hipoteses.Marco ? Hipoteses.Janeiro : Hipoteses.Marco })]),
            ("A4", new[] { "teto", "cgibs", "mantida" }.Where(c => c != h.Cenario).Select(c => (op, h with { Cenario = c }))),
            ("A9", [(op, h with { NovosNaBaseDoIcmsEIss = !h.NovosNaBaseDoIcmsEIss })]),
            ("A14", [(op, h with { IssForaDoPisCofins = !h.IssForaDoPisCofins })]),
            ("A17", [(op, h with { Arredondamento = h.Arredondamento == MidpointRounding.ToEven ? MidpointRounding.AwayFromZero : MidpointRounding.ToEven })]),
            // Só muda o preço na revenda de monofásico: nas outras vendas o efeito é zero e o ponto não aparece.
            ("A41", [(op, h with { CorteNaRevendaDeMonofasicos = h.CorteNaRevendaDeMonofasicos == true ? null : true })]),
            .. DoProduto(op, t).Select(p => (p.Ponto, p.Trocas.Select(o => (o, h)))),
        ];
        var efeitos = new List<EfeitoDePonto>();
        foreach (var (ponto, trocas) in alternativas)
        {
            var outros = trocas.Select(troca => Comparador.Periodos(troca.Op, troca.H, t)).ToList();
            foreach (var a in atual)
            {
                var mudancas = outros.Select(o => Preco(Correspondente(o, a.Periodo), h) - Preco(a, h)).ToList();
                var (menor, maior) = (Math.Min(0, mudancas.Min()), Math.Max(0, mudancas.Max()));
                if (menor != maior)
                {
                    efeitos.Add(new EfeitoDePonto(ponto, a.Periodo, menor, maior));
                }
            }
        }
        return efeitos;
    }

    /// <summary>O que está em aberto por causa do produto: a alíquota zero de um peixe ou o ICMS da internet.</summary>
    private static IEnumerable<(string Ponto, IEnumerable<Operacao> Trocas)> DoProduto(Operacao op, ITabelas t)
    {
        if (op.Tipo == TipoOperacao.Mercadoria && t.DuvidaDoProduto(op.Produto) is { } duvida)
        {
            yield return (duvida.Ponto, new[] { duvida.Classificacao, "000001" }.Where(c => c != op.Classificacao).Select(c => op with { Classificacao = c }));
        }
        if (op.Tipo == TipoOperacao.Servico && t.RegraDoServico(op.Produto) is { Ponto: { } ponto } regra)
        {
            var (icms, fcp) = t.IcmsDoServico(op.Produto, op.Origem, op.Destino);
            Operacao[] possiveis =
            [
                op with { SemIss = ServicoSemIss.Icms, Hoje = op.Hoje with { Icms = icms, Fcp = fcp } },
                op with { SemIss = ServicoSemIss.Nenhum },
            ];
            yield return (ponto, possiveis
                .Where(o => o.SemIss != op.SemIss)
                .Select(o => o with { Hoje = o.Hoje with { PisCofins = regra.PisCofins(o.SemIss, o.Hoje.PisCofins) } }));
        }
    }

    /// <summary>Repassando, o que varia é o preço final. Segurando, é o que sobra para quem vende.</summary>
    private static decimal Preco(Apuracao a, Hipoteses h) => h.Preco == HipoteseDePreco.RepassarTudo ? a.PrecoFinal : a.PrecoLiquido;

    // Com início em janeiro, 2027 é um período só.
    private static Apuracao Correspondente(IReadOnlyList<Apuracao> outros, string periodo) =>
        outros.FirstOrDefault(o => o.Periodo == periodo)
        ?? outros.First(o => o.Periodo == (periodo == "2027" ? "2027-01" : "2027"));
}
