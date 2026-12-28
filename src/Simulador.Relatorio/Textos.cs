using System.Text.RegularExpressions;
using Simulador.Motor;
using static Simulador.Relatorio.FormatoBr;

namespace Simulador.Relatorio;

/// <summary>Um ponto em aberto que mexe nesta venda, pronto para mostrar.</summary>
public sealed record PontoEmAberto(string Codigo, string Titulo, string Explicacao, string Efeito) : LinhaRefeita
{
    public override string ToString() => $"{Codigo}. {Titulo}";
}

/// <summary>Os nomes e as frases que a tela, o PDF e a linha de comando usam iguais.</summary>
public static partial class Textos
{
    public const string Aviso = "Este programa explica e estima. Não substitui o contador nem a legislação. Projeções não são alíquotas aprovadas.";

    public static string Nome(this Situacao s) => s switch
    {
        Situacao.Oficial => "oficial",
        Situacao.Informado => "informado",
        Situacao.Interpretacao => "interpretação",
        Situacao.EmDisputa => "em disputa",
        _ => "projeção",
    };

    /// <summary>"mar–dez/2027", para coluna de tabela.</summary>
    public static string Curto(string periodo) => periodo switch
    {
        CalculoHoje.Id => "Hoje",
        "2027-01" => "jan–fev/2027",
        "2027-03" => "mar–dez/2027",
        _ => periodo,
    };

    /// <summary>"mar–dez/27", embaixo de cada coluna do gráfico.</summary>
    public static string NaRegua(string periodo) => Curto(periodo).Replace("/2027", "/27", StringComparison.Ordinal);

    /// <summary>"mar/27": só o mês em que começa, onde o nome inteiro não cabe.</summary>
    public static string NaReguaCurto(string periodo) => periodo switch
    {
        "2027-01" => "jan/27",
        "2027-03" => "mar/27",
        _ => NaRegua(periodo),
    };

    /// <summary>"março de 2027", para o meio de uma frase.</summary>
    public static string NaFrase(string periodo) => periodo switch
    {
        "2027-01" => "janeiro de 2027",
        "2027-03" => "março de 2027",
        _ => periodo,
    };

    /// <summary>"março a dezembro de 2027", para título.</summary>
    public static string Longo(string periodo) => periodo switch
    {
        CalculoHoje.Id => "hoje",
        "2027-01" => "janeiro e fevereiro de 2027",
        "2027-03" => "março a dezembro de 2027",
        _ => periodo,
    };

    public static string Nome(this RegimeVendedor r) => r switch
    {
        RegimeVendedor.LucroReal => "Lucro Real",
        RegimeVendedor.LucroPresumido => "Lucro Presumido",
        _ => "Simples Nacional",
    };

    public static string Nome(this TipoComprador c) => c switch
    {
        TipoComprador.ConsumidorFinal => "Consumidor final",
        TipoComprador.LucroReal => "Empresa no Lucro Real",
        TipoComprador.LucroPresumido => "Empresa no Lucro Presumido",
        TipoComprador.SimplesNacional => "Empresa no Simples",
        _ => "Governo",
    };

    public static string Nome(this PapelDoVendedor p) => p switch
    {
        PapelDoVendedor.Revende => "Revendedor",
        PapelDoVendedor.Fabrica => "Fabricante",
        _ => "Importador",
    };

    /// <summary>O primeiro período em que CBS e IBS são cobrados de verdade.</summary>
    public static string InicioDaCobranca(Resultado r) => r.Periodos.Any(p => p.Periodo == "2027") ? "2027" : "2027-03";

    /// <summary>A resposta em uma ou duas frases.</summary>
    public static string Frase(Resultado r, Hipoteses h, string? periodo = null)
    {
        var (principal, apoio) = FraseEmDuas(r, h, periodo);
        return apoio.Length > 0 ? $"{principal} {apoio}" : principal;
    }

    // O ponto de "art. 1º", dentro dos parênteses da lei, não encerra a frase.
    private static int FimDaPrimeiraFrase(string texto)
    {
        var aberto = 0;
        for (var i = 0; i < texto.Length - 1; i++)
        {
            aberto += texto[i] switch { '(' => 1, ')' => -1, _ => 0 };
            if (aberto <= 0 && texto[i] == '.' && texto[i + 1] == ' ')
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>A resposta no período e, separado, aonde ela chega no último ano.</summary>
    public static (string Principal, string Apoio) FraseEmDuas(Resultado r, Hipoteses h, string? periodo = null)
    {
        if (r.Periodos.Count == 0)
        {
            // Primeiro o motivo; o resto do texto vai embaixo.
            var motivo = r.Avisos[0].Texto;
            var fimDoMotivo = FimDaPrimeiraFrase(motivo);
            return fimDoMotivo < 0 ? (motivo, "") : (motivo[..(fimDoMotivo + 1)], motivo[(fimDoMotivo + 2)..]);
        }
        periodo ??= InicioDaCobranca(r);
        var a = r.Periodos.First(p => p.Periodo == periodo);
        var fim = r.Periodos[^1];
        var quando = NaFrase(periodo) + (a.Situacao == Situacao.Projecao ? " (projeção)" : "");
        var segurando = h.Preco == HipoteseDePreco.SegurarPreco;
        decimal Valor(Apuracao x) => segurando ? x.PrecoLiquido : x.PrecoFinal;

        string frase;
        if (Math.Abs(Valor(a) - Valor(r.Hoje)) <= 0.01m)
        {
            frase = segurando
                ? $"Mantendo o preço em {Reais(r.Hoje.PrecoFinal)}, continuam sobrando {Reais(a.PrecoLiquido)} em {quando}."
                : $"O preço não muda em {quando}.";
        }
        else
        {
            frase = segurando
                ? $"Mantendo o preço em {Reais(r.Hoje.PrecoFinal)}, sobram {Reais(a.PrecoLiquido)} em {quando}, e não {Reais(r.Hoje.PrecoLiquido)}."
                : $"Repassando todo o imposto, o preço vai de {Reais(r.Hoje.PrecoFinal)} para {Reais(a.PrecoFinal)} em {quando}.";
        }
        if (!segurando && r.Periodos.All(p => Math.Abs(p.PrecoFinal - r.Hoje.PrecoFinal) <= 0.01m))
        {
            return ($"O preço não muda até {fim.Periodo}.", "");
        }
        return (frase, periodo == fim.Periodo ? "" : $"Em {fim.Periodo}, {Reais(Valor(fim))}{(fim.Situacao == Situacao.Projecao ? " (projeção)" : "")}.");
    }

    /// <summary>
    /// O ponto em aberto que deixa a venda sem conta. Só os combustíveis (620 e a mistura com gasolina) esperam a lei:
    /// nos outros casos ela já diz como é, e nulo quer dizer que é o programa que ainda não faz.
    /// </summary>
    public static string? PontoQueFalta(Operacao op) => op.Classificacao == "000005" || op.Classificacao.StartsWith("620", StringComparison.Ordinal) ? "A21" : null;

    /// <summary>"Valor", "Valor e ICMS" ou "Valor, Frete e ICMS".</summary>
    public static string Lista(IReadOnlyList<string> nomes) =>
        nomes.Count < 2 ? string.Concat(nomes) : $"{string.Join(", ", nomes.SkipLast(1))} e {nomes[^1]}";

    /// <summary>O que o comprador sente, em uma frase.</summary>
    public static string FraseDoComprador(Resultado r, Operacao op, string periodo)
    {
        var hoje = r.Custos[0].Custo;
        var depois = r.Custos.First(c => c.Periodo == periodo).Custo;
        var quem = op.Comprador switch
        {
            TipoComprador.ConsumidorFinal => "O consumidor não toma crédito",
            TipoComprador.Governo => "O governo não toma crédito",
            TipoComprador.SimplesNacional => "Quem está no Simples não toma crédito",
            _ => null,
        };
        var mudanca = Math.Abs(depois - hoje) <= 0.02m
            ? "não muda"
            : $"{(depois > hoje ? "sobe" : "cai")} {Reais(Math.Abs(depois - hoje))} em {NaFrase(periodo)}";
        return quem is null ? $"Depois dos créditos, o custo desta empresa {mudanca}." : $"{quem}: o custo é o preço, que {mudanca}.";
    }

    /// <summary>"cada ponto vale R$ 2,00", ao lado do título do gráfico. Onde não couber, "ponto: R$ 2,00".</summary>
    public static string CadaPonto(decimal ponto, bool curto = false) => (curto ? "ponto: " : "cada ponto vale ") + (ponto switch
    {
        < 1_000_000 => Reais(ponto),
        1_000_000 => "R$ 1 milhão",
        _ => $"R$ {SemZeros(ponto / 1_000_000)} milhões",
    });

    /// <summary>"2,78 a mais que hoje".</summary>
    public static string Contra(Referencia referencia, decimal diferenca) => diferenca switch
    {
        0 => referencia.Igual,
        > 0 => $"{Numero(diferenca)} a mais {referencia.QueEla}",
        _ => $"{Numero(-diferenca)} a menos {referencia.QueEla}",
    };

    /// <summary>O número num período contra o de hoje, sem chamar de perda o que é centavo de arredondamento.</summary>
    public static string Contra(Indicador i, decimal valor) =>
        valor != i.Hoje && Math.Abs(valor - i.Hoje) < i.Arredondamento ? $"quase {i.Referencia.Igual}" : Contra(i.Referencia, valor - i.Hoje);

    /// <summary>Uma coluna do gráfico para o leitor de tela, na ordem em que os olhos leem.</summary>
    public static string DoNumero(Indicador i, bool noGrafico) =>
        $"{i.Titulo}, {Numero(i.Valor)}, {Contra(i, i.Valor)}.{(noGrafico ? " Mostrado no gráfico." : "")}";

    /// <summary>O que o leitor de tela diz em cada coluna do gráfico.</summary>
    public static string DaColuna(Indicador i, string periodo)
    {
        var v = i.Serie.First(x => x.Periodo == periodo);
        var partes = (i.Partes?.First(s => s.Periodo == periodo).Partes ?? []).Where(p => p.Valor > 0)
            .Select(p => $"{(p.Camada == Camada.ImpostosDeHoje ? Minusculo(p.Camada.Nome()) : p.Camada.Nome())} {Numero(p.Valor)}").ToList();
        return $"{Maiusculo(Longo(periodo))}. {i.Titulo} {Numero(v.Valor)}{(partes.Count > 1 ? $": {string.Join(", ", partes)}" : "")}. {Maiusculo(Contra(i, v.Valor))}.{(v.Projecao ? " Projeção." : "")}";
    }

    /// <summary>A frase no lugar do gráfico quando nada muda.</summary>
    public static string SemGrafico(Indicador i, Resultado r, Hipoteses h)
    {
        var segurando = h.Preco == HipoteseDePreco.SegurarPreco;
        bool Muda(Func<Apuracao, decimal> valor) => r.Periodos.Any(a => Math.Abs(valor(a) - valor(r.Hoje)) > Indicador.Tolerancia);
        return i.Medida switch
        {
            Medida.Impostos => "Esta venda não paga imposto hoje nem na reforma.",
            Medida.PrecoFinal when segurando && Muda(a => a.PrecoLiquido) => $"Segurando o preço, ele fica em {Reais(i.Hoje)}. Escolha Repassar tudo para ver quanto ele mudaria.",
            Medida.PrecoFinal => $"O preço fica em {Reais(i.Hoje)} em todos os períodos.",
            Medida.Sobra when !segurando && Muda(a => a.PrecoFinal) => $"Repassando tudo, sobra sempre {Reais(i.Hoje)}. Escolha Segurar o preço para ver quanto dela iria embora.",
            Medida.Sobra => $"Sobra sempre {Reais(i.Hoje)}.",
            _ => $"O custo de quem compra fica em {Reais(i.Hoje)} em todos os períodos.",
        };
    }

    /// <summary>"Mercadoria de R$ 1.000,00", para o alto da janela.</summary>
    public static string NomeDaVenda(Operacao op) => $"{(op.Tipo == TipoOperacao.Servico ? "Serviço" : "Mercadoria")} de {Reais(op.ValorDaOperacao)}";

    public static string DescreverVenda(Operacao op)
    {
        var onde = op.PagaIcms ? $", de {op.Origem} para {op.Destino}" : "";
        return $"{NomeDaVenda(op)}, {op.Vendedor.Nome()}, para {Minusculo(op.Comprador.Nome())}{onde}";
    }

    /// <summary>"Produto: nome · NCM 2202.10.00 · cClassTrib 000001", para o relatório.</summary>
    public static string LinhaDoProduto(Operacao op, string? nome, string? codigo)
    {
        var tipo = op.Tipo == TipoOperacao.Servico ? "Serviço" : "Produto";
        string?[] partes = [$"{tipo}: {nome ?? "não informado"}", codigo, $"cClassTrib {op.Classificacao}"];
        return string.Join(" · ", partes.OfType<string>());
    }

    private static string Minusculo(string texto) => char.ToLowerInvariant(texto[0]) + texto[1..];

    /// <summary>Para começar uma frase ou um título.</summary>
    public static string Maiusculo(string texto) => char.ToUpperInvariant(texto[0]) + texto[1..];

    /// <summary>Cada escolha diferente do padrão, por extenso. Vazio quando nada foi mudado.</summary>
    public static IReadOnlyList<string> ForaDoPadrao(Hipoteses h) => [.. Trocadas(h).Select(t => t.Texto)];

    /// <summary>Cada hipótese fora do padrão, com as mesmas hipóteses voltando só ela ao padrão.</summary>
    private static List<(string Texto, Hipoteses NoPadrao)> Trocadas(Hipoteses h)
    {
        var padrao = new Hipoteses();
        var lista = new List<(string, Hipoteses)>();
        void Se(bool mudou, string texto, Hipoteses noPadrao)
        {
            if (mudou)
            {
                lista.Add((texto, noPadrao));
            }
        }
        Se(h.InicioDaCobranca != padrao.InicioDaCobranca, "cobrança desde janeiro de 2027", h with { InicioDaCobranca = padrao.InicioDaCobranca });
        Se(h.Cenario != padrao.Cenario, $"alíquota de 2029 a 2033: {NomeDoCenario(h)}", h with { Cenario = padrao.Cenario, CbsPersonalizada = null, IbsPersonalizado = null });
        Se(!h.NovosNaBaseDoIcmsEIss, "CBS e IBS fora da base do ICMS e do ISS", h with { NovosNaBaseDoIcmsEIss = true });
        Se(h.IssForaDoPisCofins, "ISS fora da base do PIS e da Cofins", h with { IssForaDoPisCofins = false });
        Se(h.CorteNaRevendaDeMonofasicos == true, "revenda de monofásicos com 10% da alíquota normal, pelo corte da LC 224", h with { CorteNaRevendaDeMonofasicos = null });
        Se(h.Arredondamento != padrao.Arredondamento, "metade do centavo para cima", h with { Arredondamento = padrao.Arredondamento });
        return lista;
    }

    /// <summary>
    /// As hipóteses de um PDF, uma por linha. A que está fora do padrão diz isso e o que muda em reais:
    /// <paramref name="efeito"/> compara a conta de agora com a que teria só aquela hipótese no padrão.
    /// </summary>
    public static IReadOnlyList<(string Texto, bool ForaDoPadrao)> HipotesesUsadas(Hipoteses h, Func<Hipoteses, string> efeito, bool revendeMonofasicos = false)
    {
        var trocadas = Trocadas(h);
        if (h.Preco != HipoteseDePreco.RepassarTudo)
        {
            trocadas.Add(("o preço final é mantido", h with { Preco = HipoteseDePreco.RepassarTudo }));
        }
        List<string> noPadrao =
        [
            $"Início da cobrança: {(h.InicioDaCobranca == Hipoteses.Marco ? "março" : "janeiro")} de 2027",
            $"Alíquota de 2029 a 2033: {NomeDoCenario(h)} (projeção)",
            $"CBS e IBS na base do ICMS e do ISS: {(h.NovosNaBaseDoIcmsEIss ? "entram" : "ficam fora")}",
            $"ISS na base do PIS e da Cofins: {(h.IssForaDoPisCofins ? "fora" : "dentro")}",
            $"Preço: {(h.Preco == HipoteseDePreco.RepassarTudo ? "o imposto é todo repassado" : "o preço final é mantido")}",
            // A leitura do corte só interessa a quem revende monofásico.
            .. revendeMonofasicos ? ["Revenda de monofásicos: alíquota zero, sem o corte de 10% da LC 224 (interpretação)"] : Array.Empty<string>(),
        ];
        return [.. noPadrao.Select(t => (t + ".", false)).Where(t => !trocadas.Exists(x => MesmoAssunto(t.Item1, x.Texto))),
            .. trocadas.Select(t => ($"Fora do padrão: {t.Texto}. {efeito(t.NoPadrao)}", true))];
    }

    /// <summary>A linha do padrão sai quando a mesma hipótese aparece entre as trocadas.</summary>
    private static bool MesmoAssunto(string linha, string trocada) => trocada switch
    {
        _ when trocada.StartsWith("cobrança", StringComparison.Ordinal) => linha.StartsWith("Início", StringComparison.Ordinal),
        _ when trocada.StartsWith("alíquota", StringComparison.Ordinal) => linha.StartsWith("Alíquota", StringComparison.Ordinal),
        _ when trocada.StartsWith("CBS", StringComparison.Ordinal) => linha.StartsWith("CBS", StringComparison.Ordinal),
        _ when trocada.StartsWith("ISS", StringComparison.Ordinal) => linha.StartsWith("ISS", StringComparison.Ordinal),
        _ when trocada.StartsWith("o preço", StringComparison.Ordinal) => linha.StartsWith("Preço", StringComparison.Ordinal),
        _ when trocada.StartsWith("revenda", StringComparison.Ordinal) => linha.StartsWith("Revenda", StringComparison.Ordinal),
        _ => false,
    };

    /// <summary>
    /// Quanto a venda muda por causa de uma hipótese. <paramref name="padrao"/> é a conta sem ela. Quando o período
    /// escolhido não muda, diz o primeiro e o último em que muda.
    /// </summary>
    public static string EfeitoNaVenda(Resultado agora, Resultado padrao, string periodo)
    {
        // Com a cobrança desde janeiro, 2027 é um período só; desde março, são dois. Cada parte se compara com o ano.
        static bool Cobre(string de, string parte) => de == parte || (de == "2027" && parte is "2027-01" or "2027-03");
        List<(Apuracao Agora, Apuracao Padrao, string Periodo)> pares =
        [
            .. from a in agora.Periodos.Prepend(agora.Hoje)
               from p in padrao.Periodos.Prepend(padrao.Hoje)
               where Cobre(a.Periodo, p.Periodo) || Cobre(p.Periodo, a.Periodo)
               select (a, p, a.Periodo == "2027" ? p.Periodo : a.Periodo),
        ];

        static string Diferencas(Apuracao a, Apuracao p)
        {
            List<string> partes = [];
            void Se(string nome, decimal diferenca)
            {
                if (diferenca != 0)
                {
                    partes.Add($"{nome} {FormatoBr.Reais(Math.Abs(diferenca))} {(diferenca > 0 ? "a mais" : "a menos")}");
                }
            }
            Se("imposto", a.TotalTributos - p.TotalTributos);
            Se("preço final", a.PrecoFinal - p.PrecoFinal);
            Se("para quem vende", a.PrecoLiquido - p.PrecoLiquido);
            return string.Join(", ", partes);
        }
        static string Efeito((Apuracao Agora, Apuracao Padrao, string Periodo) x) =>
            $"Efeito em {Longo(x.Periodo)}, contra o padrão: {Diferencas(x.Agora, x.Padrao)}.";

        var mudam = pares.Where(x => Diferencas(x.Agora, x.Padrao).Length > 0).ToList();
        if (mudam.Count == 0)
        {
            return "Não muda o valor desta venda em nenhum período.";
        }
        var noEscolhido = mudam.Where(x => Cobre(periodo, x.Periodo) || Cobre(x.Periodo, periodo)).ToList();
        if (noEscolhido.Count > 0)
        {
            return string.Join(' ', noEscolhido.Select(Efeito));
        }
        var emOutros = mudam.Count == 1 ? mudam : [mudam[0], mudam[^1]];
        return $"Não muda o valor em {Longo(periodo)}. {string.Join(' ', emOutros.Select(Efeito))}";
    }

    public static string NomeDoCenario(Hipoteses h) => h.Cenario switch
    {
        "teto" => "26,5%",
        "cgibs" => "27,91%",
        "mantida" => "29,2%",
        _ => Porcento((h.CbsPersonalizada ?? 0) + (h.IbsPersonalizado ?? 0)),
    };

    /// <summary>
    /// O que está em aberto e muda esta venda, do maior efeito para o menor.
    /// Com um período escolhido, vem antes o que pesa mais nele.
    /// </summary>
    public static IReadOnlyList<PontoEmAberto> Abertos(Resultado r, Operacao op, Hipoteses h, string? periodo = null)
    {
        static decimal Tamanho(EfeitoDePonto? e) => e is null ? 0 : e.Maior - e.Menor;
        return [.. r.Abertos.GroupBy(e => e.Ponto)
            .Select(g => (NoPeriodo: g.FirstOrDefault(e => e.Periodo == periodo), Maior: g.MaxBy(Tamanho)!))
            .OrderByDescending(p => Tamanho(p.NoPeriodo)).ThenByDescending(p => Tamanho(p.Maior))
            .Select(p => Aberto(p.NoPeriodo ?? p.Maior, r, op, h))];
    }

    private static PontoEmAberto Aberto(EfeitoDePonto e, Resultado r, Operacao op, Hipoteses h)
    {
        var (marco, entram, issFora, par) = (h.InicioDaCobranca == Hipoteses.Marco, h.NovosNaBaseDoIcmsEIss, h.IssForaDoPisCofins, h.Arredondamento == MidpointRounding.ToEven);
        // Dúvida do produto: um desconto contra a tributação integral.
        (string Uso, string? SeTrocar) DoDesconto(string classe, string desconto) =>
            op.Classificacao == classe ? (desconto, "Com tributação integral")
            : op.Classificacao == "000001" ? ("tributação integral", $"Com {desconto}")
            : ("outra tributação", null);
        var (zero, pescado, casca) = (DoDesconto("200003", "alíquota zero"), DoDesconto("200036", "redução de 60%"), DoDesconto("200034", "redução de 60%"));
        // Sem o "Se...", há mais de um outro jeito, e o efeito é uma faixa.
        var (titulo, explicacao, uso, seTrocar) = e.Ponto switch
        {
            "A1" => ("O início da cobrança pode mudar", "O acordo no STF ainda vai ao Plenário.",
                $"{(marco ? "março" : "janeiro")} de 2027", $"Se começar em {(marco ? "janeiro" : "março")}"),
            "A4" => ("A alíquota de 2029 a 2033 não foi fixada", "O Senado decide a partir de 2028.", NomeDoCenario(h), null),
            "A9" => ($"CBS e IBS na base do {(op is { Tipo: TipoOperacao.Servico, SemIss: null } ? "ISS" : "ICMS")} estão em disputa", "Nenhuma lei trata. Fiscos estaduais dizem que entram.",
                entram ? "entram" : "ficam fora", entram ? "Se ficarem fora" : "Se entrarem"),
            "A14" => ("O ISS na base do PIS e da Cofins está em disputa", "O STF ainda não terminou o Tema 118.",
                issFora ? "ISS fora da base" : "ISS dentro da base", issFora ? "Se continuar dentro" : "Se sair"),
            "A41" => ("O corte da LC 224 na revenda de monofásicos está em dúvida", "A lei corta 10% dos benefícios federais e não diz se a alíquota zero da revenda entra.",
                h.CorteNaRevendaDeMonofasicos == true ? "10% da alíquota normal" : "alíquota zero",
                h.CorteNaRevendaDeMonofasicos == true ? "Se a revenda ficar em zero" : "Se o corte alcançar a revenda"),
            "A31" => ("A alíquota zero deste peixe está em dúvida", "A lei dá alíquota zero. A calculadora oficial ainda não aceita.", zero.Uso, zero.SeTrocar),
            "A33" => ("O desconto deste pescado está em dúvida", "A lei tira este pescado da cesta e dá 60% de desconto ao pescado in natura, sem dizer se ele entra.",
                pescado.Uso, pescado.SeTrocar),
            "A34" => ("O desconto desta fruta está em dúvida", "A lei dá 60% de desconto à fruta de casca rija regional, sem dizer quais são.", casca.Uso, casca.SeTrocar),
            "A32" => ("O ICMS na internet está em disputa", "Os estados cobram. A Súmula 334 do STJ diz que não cabe no provedor de acesso.",
                op.SemIss switch { ServicoSemIss.Icms => "ICMS", ServicoSemIss.Nenhum => "nem ICMS nem ISS", _ => "ISS" },
                op.SemIss switch { ServicoSemIss.Icms => "Sem ICMS nem ISS", ServicoSemIss.Nenhum => "Com ICMS", _ => null }),
            _ => ("Nenhuma norma diz como arredondar", "A calculadora oficial leva a metade de um centavo para o par.",
                par ? "metade para o par" : "metade para cima", par ? "Se for para cima" : "Se for para o par"),
        };
        // Com a cobrança desde janeiro, 2027 é um período só, mas o que muda são os dois primeiros meses.
        var quando = e.Ponto == "A1" ? "janeiro de 2027" : NaFrase(e.Periodo);
        var segurando = h.Preco == HipoteseDePreco.SegurarPreco;
        var oQue = segurando ? $"o que sobra em {quando}" : $"o preço de {quando}";
        var a = r.Periodos.First(p => p.Periodo == e.Periodo);
        var valor = segurando ? a.PrecoLiquido : a.PrecoFinal;
        var outros = e.Ponto == "A4" ? "Com os outros cenários" : "Nos outros jeitos";
        var (sentido, tamanho) = (e.Maior > 0 ? "sobe" : "cai", Reais(Math.Max(e.Maior, -e.Menor)));
        var efeito = seTrocar is not null ? $"{seTrocar}, {oQue} {sentido} {tamanho}."
            : e.Menor < 0 && e.Maior > 0 ? $"{outros}, {oQue} vai de {Reais(valor + e.Menor)} a {Reais(valor + e.Maior)}."
            : $"{outros}, {oQue} {sentido} no máximo {tamanho}.";
        return new(e.Ponto, titulo, $"{explicacao} Você está usando: {uso}.", efeito);
    }

    /// <summary>A conta de uma linha com os números no lugar: "744,15 × 10,4%".</summary>
    public static string Conta(LinhaDeMemoria linha) => linha.Operandos.Count == 0
        ? linha.Formula
        : string.Format(System.Globalization.CultureInfo.InvariantCulture, linha.Formula,
            [.. linha.Operandos.Select(o => (object)(o.Unidade == Operando.Real ? Numero(o.Valor) : Porcento(o.Valor)))]);

    /// <summary>A mesma conta com o nome de cada número no lugar do valor. Vazio quando a linha não tem números.</summary>
    public static string EmPalavras(LinhaDeMemoria linha) => linha.Operandos.Count == 0 ? ""
        : "= " + string.Format(System.Globalization.CultureInfo.InvariantCulture, linha.Formula, [.. linha.Operandos.Select(o => (object)NomeDoOperando(o.Nome))]);

    // O total soma os tributos pelo nome que o programa usa por dentro.
    private static string NomeDoOperando(string nome) => Enum.TryParse<Tributo>(nome, ignoreCase: true, out var tributo) && Enum.IsDefined(tributo)
        ? tributo switch
        {
            Tributo.IbsEstado => "IBS do estado",
            Tributo.IbsMunicipio => "IBS do município",
            Tributo.IbsDoDas => "IBS do DAS",
            Tributo.Seletivo => "Imposto Seletivo",
            Tributo.Pis => "PIS",
            Tributo.Cofins => "Cofins",
            Tributo.Difal => "DIFAL",
            _ => tributo.ToString().ToUpperInvariant(),
        }
        : nome;

    /// <summary>Por que a conta é essa, nas poucas linhas em que a fórmula sozinha não se explica.</summary>
    public static string PorQue(LinhaDeMemoria linha) => linha.Id switch
    {
        "baseVelha" when linha.Formula.Contains('÷', StringComparison.Ordinal) =>
            $"O {(linha.Titulo.Contains("ISS", StringComparison.Ordinal) ? "ISS" : "ICMS")} faz parte do preço sobre o qual é cobrado. Por isso a conta divide.",
        "precoLiquido" => "É o preço sem os impostos.",
        "percentual" => "Soma de todos os impostos sobre o preço sem eles. Por isso passa da alíquota de cada um.",
        _ => "",
    };

    /// <summary>Para a tela: o WPF separaria o R do $ no fim da linha, e abriria "(1 − 18%)" ao meio.</summary>
    public static string SemQuebra(string texto) => EntreParenteses().Replace(texto.Replace("R$ ", "R\u2060$\u00A0"), m => m.Value.Replace(' ', '\u00A0'));

    [GeneratedRegex(@"\([^()]{1,24}\)")]
    private static partial Regex EntreParenteses();

    public static string Valor(LinhaDeMemoria linha) => linha.Unidade == Operando.Real ? Numero(linha.Valor) : Porcento(linha.Valor);
}
