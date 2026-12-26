using System.Text.RegularExpressions;
using Simulador.Relatorio;

namespace Simulador.Empresa.Planilha;

/// <summary>Aviso entra na conta. As outras ficam de fora, mas à vista.</summary>
public enum SituacaoDaLinha { Certa, Aviso, Problema, Total, Fora, Oculta }

/// <param name="Codigo">Como está na planilha.</param>
/// <param name="Valor">Como está na planilha.</param>
/// <param name="Linha">O que entra. Nulo quando não há o que trazer.</param>
public sealed record LinhaConferida(int Numero, string Nome, string Codigo, string Valor, SituacaoDaLinha Situacao, IReadOnlyList<string> Problemas, LinhaColada? Linha)
{
    public bool Entra => Situacao is SituacaoDaLinha.Certa or SituacaoDaLinha.Aviso;

    /// <summary>A alíquota estava como 0,18.</summary>
    internal bool EraFracao { get; init; }
}

public enum TipoDasCompras { PeloNome, Mercadorias, Despesas }

/// <summary>O que só a pessoa sabe da planilha.</summary>
/// <param name="Fracao">0,18 é 18%. Nulo para o programa decidir.</param>
public sealed record EscolhasDaPlanilha(bool? Fracao = null, TipoDasCompras Compras = TipoDasCompras.PeloNome, bool ComOcultas = false);

/// <summary>Diz, linha por linha, o que entra e por que o resto fica de fora. A colagem e a janela de abrir planilha usam a mesma regra.</summary>
public static partial class Conferidor
{
    private const int Ncm = 8, Nbs = 9;
    private const decimal MaiorValor = 999_999_999.99m, MaiorAliquota = 40, Centavos = 0.05m;

    private static readonly string[] DeTotal = ["total", "totais", "subtotal", "subtotais", "soma"];
    private static readonly string[] DepoisDeTotal = ["de", "do", "da", "dos", "das", "e", "geral", "gerais", "mes", "ano", "periodo", "estoque", "venda", "vendas", "compra", "compras", "produto", "produtos", "itens", "parcial", "r$", "grupo", "despesas", "servicos"];

    // Vão em Outras despesas: a reforma não muda o que se paga, e nada disto dá crédito.
    private static readonly string[] ForaDasCompras =
        ["salario", "salarios", "folha", "inss", "fgts", "prolabore", "ferias", "rescisao", "rescisoes", "juros", "iptu", "ipva", "das", "darf", "irpj", "csll", "emprestimo", "emprestimos", "financiamento", "financiamentos"];
    private static readonly string[] Despesas =
        ["energia", "luz", "aluguel", "alugueis", "condominio", "contador", "contabilidade", "contabil", "contabeis", "internet", "telefone", "telefonia", "honorarios", "consultoria", "publicidade", "marketing"];

    public static IReadOnlyList<LinhaConferida> Conferir(IReadOnlyList<LinhaDaPlanilha> linhas, Palpite palpite, OndeColar onde, EscolhasDaPlanilha? escolhas = null)
    {
        escolhas ??= new();
        string Na(LinhaDaPlanilha linha, Campo campo) => palpite.Colunas.TryGetValue(campo, out var i) ? linha.Na(i) : "";
        var dados = linhas.Skip(palpite.Titulo + 1).ToList();
        if (onde == OndeColar.Cadastros)
        {
            return [.. dados.Select(l => DoCadastro(l, Na(l, Campo.Nome), Na(l, Campo.Codigo), escolhas)).OfType<LinhaConferida>()];
        }
        var fracao = escolhas.Fracao ?? PareceFracao(linhas, palpite);
        var tudoDespesa = palpite.Titulo >= 0 && Palpite.Palavras(Na(linhas[palpite.Titulo], Campo.Nome)).FirstOrDefault()?.StartsWith("despesa", StringComparison.Ordinal) == true;
        List<LinhaConferida> conferidas = [];
        // Para reconhecer o total: a soma de tudo, e a do que veio depois do último subtotal.
        var (soma, desdeOTotal) = (0m, 0m);
        foreach (var linha in dados)
        {
            List<string> problemas = [];
            var (nome, codigo, escrito) = (Na(linha, Campo.Nome), Na(linha, Campo.Codigo), Na(linha, Campo.Valor));
            var valor = FormatoBr.Ler(escrito);
            var oculta = linha.Oculta && !escolhas.ComOcultas;
            var total = EhTotal(linha, palpite.Colunas.ContainsKey(Campo.Nome) && nome.Length == 0, Codigo(codigo, _ => { }), valor, soma, desdeOTotal);
            LinhaConferida Conferida(SituacaoDaLinha situacao, LinhaColada? lida) => new(linha.Numero, nome, codigo, escrito, situacao, problemas, lida);
            if (valor is not { } v || v is <= 0 or > MaiorValor)
            {
                if (!total && !oculta)
                {
                    problemas.Add(PorQueNao(escrito, valor));
                }
                conferidas.Add(Conferida(total ? SituacaoDaLinha.Total : oculta ? SituacaoDaLinha.Oculta : SituacaoDaLinha.Problema, null));
                desdeOTotal = total ? 0 : desdeOTotal;
                continue;
            }
            v = decimal.Round(v, 2, MidpointRounding.ToEven);
            var palavras = Palpite.Palavras(nome);
            var daAliquota = Na(linha, Campo.Aliquota);
            var comSinal = daAliquota.Contains('%', StringComparison.Ordinal);
            var aliquota = FormatoBr.Ler(daAliquota) * (fracao && !comSinal ? 100 : 1);
            if (aliquota is < 0 or > MaiorAliquota || (aliquota is null && daAliquota.Length > 0))
            {
                problemas.Add($"não usei a alíquota \"{daAliquota}\".");
                aliquota = null;
            }
            var lida = new LinhaColada(nome, Codigo(codigo, problemas.Add), v, aliquota)
            {
                Despesa = onde == OndeColar.Compras && EhDespesa(Na(linha, Campo.Tipo), palavras, tudoDespesa, escolhas.Compras),
                Vigencia = onde == OndeColar.Contratos ? LerVigencia(Na(linha, Campo.Inicio), Na(linha, Campo.Fim), problemas.Add) : null,
            };
            if (total || oculta)
            {
                problemas.Clear();
                desdeOTotal = total ? 0 : desdeOTotal;
                conferidas.Add(Conferida(total ? SituacaoDaLinha.Total : SituacaoDaLinha.Oculta, lida));
                continue;
            }
            soma += v;
            desdeOTotal += v;
            if (onde == OndeColar.Compras && (palavras.Any(ForaDasCompras.Contains) || palavras is ["pro", "labore", ..]))
            {
                problemas.Clear();
                conferidas.Add(Conferida(SituacaoDaLinha.Fora, lida with { Despesa = true }));
                continue;
            }
            conferidas.Add(Conferida(problemas.Count > 0 ? SituacaoDaLinha.Aviso : SituacaoDaLinha.Certa, lida) with { EraFracao = fracao && !comSinal && aliquota is > 0 });
        }
        return conferidas;
    }

    /// <summary>O Excel guarda 18% como 0,18, e é assim que a coluna sai quando ninguém pôs o formato.</summary>
    public static bool PareceFracao(IReadOnlyList<LinhaDaPlanilha> linhas, Palpite palpite) =>
        palpite.Colunas.TryGetValue(Campo.Aliquota, out var i)
        && linhas.Skip(palpite.Titulo + 1).Select(l => l.Na(i)).Where(a => !a.Contains('%', StringComparison.Ordinal)).Select(FormatoBr.Ler).Where(a => a is not null and not 0).ToList() is { Count: > 0 } numeros
        && numeros.TrueForAll(a => a is > 0 and <= MaiorAliquota / 100);

    /// <summary>O mesmo produto em várias linhas vira um, com o valor somado. O que muda no código, na alíquota ou no prazo continua separado.</summary>
    public static IReadOnlyList<LinhaColada> Somar(IEnumerable<LinhaColada> linhas)
    {
        List<LinhaColada> somadas = [];
        Dictionary<LinhaColada, int> onde = [];
        foreach (var l in linhas)
        {
            var chave = l with { Nome = l.Nome.ToUpperInvariant(), Valor = 0 };
            if (onde.TryGetValue(chave, out var i) && somadas[i].Valor + l.Valor <= MaiorValor)
            {
                somadas[i] = somadas[i] with { Valor = somadas[i].Valor + l.Valor };
            }
            else
            {
                onde[chave] = somadas.Count;
                somadas.Add(l);
            }
        }
        return somadas;
    }

    private static string PorQueNao(string escrito, decimal? valor) =>
        valor is <= 0 ? "o valor precisa ser maior que zero."
        : valor is not null ? "o valor passa de R$ 999.999.999,99."
        : escrito.Length == 0 ? "está sem valor."
        : escrito == ArquivoDePlanilha.FormulaSemValor ? "a fórmula não tem resultado guardado. Abra no Excel e salve."
        : escrito[0] == '#' ? $"a célula do valor tem um erro do Excel, {escrito}."
        : $"não entendi o valor \"{escrito}\".";

    private static LinhaConferida? DoCadastro(LinhaDaPlanilha linha, string nome, string escrito, EscolhasDaPlanilha escolhas)
    {
        if (nome.Length == 0 && escrito.Length == 0)
        {
            return null;
        }
        List<string> problemas = [];
        var codigo = Codigo(escrito, problemas.Add);
        var situacao = SoTotal(linha) ? SituacaoDaLinha.Total : linha.Oculta && !escolhas.ComOcultas ? SituacaoDaLinha.Oculta : problemas.Count > 0 ? SituacaoDaLinha.Aviso : SituacaoDaLinha.Certa;
        return new(linha.Numero, nome, escrito, "", situacao, situacao == SituacaoDaLinha.Aviso ? problemas : [], new(nome, codigo ?? (escrito.Length > 0 ? escrito : null), 0, null));
    }

    /// <summary>Diz total, ou não tem nome nem código e o valor é a soma do que veio antes.</summary>
    private static bool EhTotal(LinhaDaPlanilha linha, bool faltaNome, string? codigo, decimal? valor, decimal soma, decimal desdeOTotal)
    {
        if (codigo is not null)
        {
            return false;
        }
        var fecha = valor is > 0 && soma > 0 && (Math.Abs(valor.Value - soma) <= Centavos || Math.Abs(valor.Value - desdeOTotal) <= Centavos);
        return SoTotal(linha) || (fecha && (faltaNome || linha.Celulas.Any(ComecaComTotal)));
    }

    // "Total do mês" é um total. "Total Flex, óleo de motor" é um produto.
    private static bool SoTotal(LinhaDaPlanilha linha) => linha.Celulas.Any(c => ComecaComTotal(c) && Palpite.Palavras(c).Skip(1).All(p => DepoisDeTotal.Contains(p) || DeTotal.Contains(p)));

    private static bool ComecaComTotal(string celula) => Palpite.Palavras(celula) is [var primeira, .. var resto] && (DeTotal.Contains(primeira) || (primeira is "sub" or "valor" && resto is ["total", ..]));

    private static bool EhDespesa(string tipo, string[] nome, bool tudoDespesa, TipoDasCompras todas) =>
        Palpite.Palavras(tipo) is { Length: > 0 } t ? t.Any(p => p.StartsWith("despesa", StringComparison.Ordinal) || p.StartsWith("servico", StringComparison.Ordinal))
        : todas != TipoDasCompras.PeloNome ? todas == TipoDasCompras.Despesas
        : tudoDespesa || (nome.Length > 0 && Despesas.Contains(nome[0]));

    private static Vigencia? LerVigencia(string inicio, string fim, Action<string> problema)
    {
        if (inicio.Length == 0 && fim.Length == 0)
        {
            return null;
        }
        if (Datas.LerMes(inicio) is { } de && Datas.LerMes(fim) is { } ate && ate >= de)
        {
            return new(de, ate.AddMonths(1).AddDays(-1));
        }
        problema($"não entendi as datas \"{inicio}\" e \"{fim}\".");
        return null;
    }

    private static string? Codigo(string celula, Action<string> problema)
    {
        // Vindo como número, "10063021.0" ainda é o mesmo código.
        var numeros = SoNumeros(ZeroDecimal().Replace(celula, ""));
        switch (numeros.Length)
        {
            case Ncm or Nbs:
                return numeros;
            // O Excel trata o código como número e apaga o zero da frente.
            case Ncm - 1:
                problema($"li o código {celula} como 0{numeros}. O Excel apaga o zero da frente.");
                return "0" + numeros;
            case 0 when celula.Length == 0:
                return null;
            default:
                problema($"não entendi o código \"{celula}\". O NCM tem 8 números, e a NBS, 9.");
                return null;
        }
    }

    private static string SoNumeros(string texto) => string.Concat(texto.Where(char.IsAsciiDigit));

    [GeneratedRegex(@"(?<=^\d{7,9})[.,]0+$")]
    private static partial Regex ZeroDecimal();
}
