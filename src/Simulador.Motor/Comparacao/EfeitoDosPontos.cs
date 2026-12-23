namespace Simulador.Motor;

/// <summary>Refaz a conta trocando uma hipótese por vez e guarda quanto o preço muda.</summary>
public static class EfeitoDosPontos
{
    public static IReadOnlyList<EfeitoDePonto> Calcular(Operacao op, Hipoteses h, ITabelas t, IReadOnlyList<Apuracao> atual)
    {
        var alternativas = new (string Ponto, Hipoteses[] Trocas)[]
        {
            ("A1", [h with { InicioDaCobranca = h.InicioDaCobranca == Hipoteses.Marco ? Hipoteses.Janeiro : Hipoteses.Marco }]),
            ("A4", [.. new[] { "teto", "cgibs", "mantida" }.Where(c => c != h.Cenario).Select(c => h with { Cenario = c })]),
            ("A9", [h with { NovosNaBaseDoIcmsEIss = !h.NovosNaBaseDoIcmsEIss }]),
            ("A14", [h with { IssForaDoPisCofins = !h.IssForaDoPisCofins }]),
            ("A17", [h with { Arredondamento = h.Arredondamento == MidpointRounding.ToEven ? MidpointRounding.AwayFromZero : MidpointRounding.ToEven }]),
        };
        var efeitos = new List<EfeitoDePonto>();
        foreach (var (ponto, trocas) in alternativas)
        {
            var outros = trocas.Select(troca => Comparador.Periodos(op, troca, t)).ToList();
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

    /// <summary>Repassando, o que varia é o preço final. Segurando, é o que sobra para quem vende.</summary>
    private static decimal Preco(Apuracao a, Hipoteses h) => h.Preco == HipoteseDePreco.RepassarTudo ? a.PrecoFinal : a.PrecoLiquido;

    // Com início em janeiro, 2027 é um período só.
    private static Apuracao Correspondente(IReadOnlyList<Apuracao> outros, string periodo) =>
        outros.FirstOrDefault(o => o.Periodo == periodo)
        ?? outros.First(o => o.Periodo == (periodo == "2027" ? "2027-01" : "2027"));
}
