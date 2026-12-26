using System.Text.RegularExpressions;
using Simulador.Relatorio;

namespace Simulador.Empresa.Planilha;

/// <summary>Aviso entra na conta. As outras ficam de fora, mas à vista.</summary>
public enum SituacaoDaLinha { Certa, Aviso, Problema, Total, Fora, SubstituicaoTributaria, Oculta }

/// <param name="Codigo">Como está na planilha.</param>
/// <param name="Valor">Como está na planilha.</param>
/// <param name="Linha">O que entra. Nulo quando não há o que trazer.</param>
public sealed record LinhaConferida(int Numero, string Nome, string Codigo, string Valor, SituacaoDaLinha Situacao, IReadOnlyList<string> Problemas, LinhaColada? Linha)
{
    public bool Entra => Situacao is SituacaoDaLinha.Certa or SituacaoDaLinha.Aviso;

    /// <summary>Quanto a linha tira do total e o programa não desconta.</summary>
    public decimal Devolvido { get; init; }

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
        // Numa coluna com 0,18 e 12, não dá para saber o que é o 0,18. No estoque, 0,65% de PIS é comum.
        var duvidaNaFracao = escolhas.Fracao is null && !fracao && onde != OndeColar.Estoque;
        var vendaOuCompra = onde is OndeColar.Vendas or OndeColar.Compras;
        var (temNome, temCodigo) = (palpite.Colunas.ContainsKey(Campo.Nome), palpite.Colunas.ContainsKey(Campo.Codigo));
        var tudoDespesa = palpite.Titulo >= 0 && Palpite.Palavras(Na(linhas[palpite.Titulo], Campo.Nome)).FirstOrDefault()?.StartsWith("despesa", StringComparison.Ordinal) == true;
        List<LinhaConferida> conferidas = [];
        // Para reconhecer o total: a soma de tudo, e a do que veio depois do último subtotal.
        Somas soma = default, desdeOTotal = default;
        foreach (var linha in dados)
        {
            List<string> problemas = [];
            var (nome, codigo, escrito) = (Na(linha, Campo.Nome), Na(linha, Campo.Codigo), Na(linha, Campo.Valor));
            var valor = FormatoBr.Ler(escrito);
            var oculta = linha.Oculta && !escolhas.ComOcultas;
            var total = EhTotal(linha, temNome && nome.Length == 0, Codigo(codigo, _ => { }), valor, soma, desdeOTotal);
            LinhaConferida Conferida(SituacaoDaLinha situacao, LinhaColada? lida) => new(linha.Numero, nome, codigo, escrito, situacao, problemas, lida);
            // A soma vai pelo que está escondido no Excel, e não pela escolha de incluir: o total da planilha não muda com ela.
            void Acumular(decimal quanto)
            {
                soma = soma.Mais(quanto, linha.Oculta);
                desdeOTotal = desdeOTotal.Mais(quanto, linha.Oculta);
            }
            if (valor is not { } v || v is <= 0 or > MaiorValor)
            {
                if (!total && !oculta)
                {
                    problemas.Add(PorQueNao(escrito, valor));
                }
                var devolvido = valor is < 0 and >= -MaiorValor ? decimal.Round(-valor.Value, 2, MidpointRounding.ToEven) : 0;
                conferidas.Add(Conferida(total ? SituacaoDaLinha.Total : oculta ? SituacaoDaLinha.Oculta : SituacaoDaLinha.Problema, null) with { Devolvido = total || oculta ? 0 : devolvido });
                if (total)
                {
                    desdeOTotal = default;
                }
                else
                {
                    Acumular(-devolvido);
                }
                continue;
            }
            v = decimal.Round(v, 2, MidpointRounding.ToEven);
            var palavras = Palpite.Palavras(nome);
            var daAliquota = Na(linha, Campo.Aliquota);
            var comSinal = daAliquota.Contains('%', StringComparison.Ordinal);
            var escrita = FormatoBr.Ler(daAliquota);
            var aliquota = escrita * (fracao && !comSinal ? 100 : 1);
            if (aliquota is < 0 or > MaiorAliquota || (aliquota is null && daAliquota.Length > 0))
            {
                problemas.Add($"não usei a alíquota \"{daAliquota}\".");
                aliquota = null;
            }
            else if (duvidaNaFracao && !comSinal && escrita is > 0 and < 1)
            {
                var comoEsta = FormatoBr.Porcento(escrita.Value);
                problemas.Add($"não sei se {comoEsta.TrimEnd('%')} é {FormatoBr.Porcento(escrita.Value * 100)} ou {comoEsta}: ficou a alíquota do estado.");
                aliquota = null;
            }
            var lida = new LinhaColada(nome, Codigo(codigo, problemas.Add), v, aliquota)
            {
                Despesa = onde == OndeColar.Compras && EhDespesa(Na(linha, Campo.Tipo), palavras, tudoDespesa, escolhas.Compras),
                Vigencia = onde == OndeColar.Contratos ? LerVigencia(Na(linha, Campo.Inicio), Na(linha, Campo.Fim), problemas.Add) : null,
            };
            if (total)
            {
                desdeOTotal = default;
            }
            else
            {
                Acumular(v);
            }
            if (total || oculta)
            {
                problemas.Clear();
                conferidas.Add(Conferida(total ? SituacaoDaLinha.Total : SituacaoDaLinha.Oculta, lida));
                continue;
            }
            if (onde == OndeColar.Compras && (palavras.Any(ForaDasCompras.Contains) || palavras is ["pro", "labore", ..]))
            {
                problemas.Clear();
                conferidas.Add(Conferida(SituacaoDaLinha.Fora, lida with { Despesa = true }));
                continue;
            }
            var cst = string.Concat(Na(linha, Campo.Cst).TakeWhile(char.IsAsciiDigit));
            if (EhSt(cst))
            {
                problemas.Clear();
                problemas.Add("o programa ainda não faz a conta da substituição tributária.");
                conferidas.Add(Conferida(SituacaoDaLinha.SubstituicaoTributaria, lida));
                continue;
            }
            if (temNome && nome.Length == 0 && codigo.Length == 0)
            {
                problemas.Add("está sem nome nem código. Confira se não é um total.");
            }
            if (vendaOuCompra && temCodigo && codigo.Length == 0 && !lida.Despesa)
            {
                problemas.Add("sem código: entra com a tributação integral.");
            }
            // Com NBS é serviço, e a alíquota é a de ISS.
            if (vendaOuCompra && aliquota == 0 && cst.Length == 0 && lida.Codigo?.Length != Nbs)
            {
                problemas.Add("alíquota zero. Se for substituição tributária, o programa não calcula.");
            }
            conferidas.Add(Conferida(problemas.Count > 0 ? SituacaoDaLinha.Aviso : SituacaoDaLinha.Certa, lida) with { EraFracao = fracao && !comSinal && aliquota is > 0 });
        }
        return conferidas;
    }

    /// <summary>O que ficou de fora e a pessoa precisa saber em reais. A colagem e a janela dizem o mesmo.</summary>
    public static IEnumerable<string> DoQueFicouDeFora(IEnumerable<LinhaConferida> deFora)
    {
        var linhas = deFora.ToList();
        var devolvido = linhas.Sum(l => l.Devolvido);
        if (devolvido > 0)
        {
            yield return $"{FormatoBr.Reais(devolvido)} de devolução não foram descontados.";
        }
        var substituicao = linhas.Where(l => l.Situacao == SituacaoDaLinha.SubstituicaoTributaria).Sum(l => l.Linha!.Valor);
        if (substituicao > 0)
        {
            yield return $"Ficou de fora o que tem substituição tributária, {FormatoBr.Reais(substituicao)}. O programa ainda não faz essa conta.";
        }
    }

    // CST do ICMS, com ou sem a origem na frente: a mesma lista do SPED (Movimento.TemSt).
    // 201, 202, 203 e 500 são CSOSN, o código de quem está no Simples (Ajuste SINIEF 3/2010).
    private static bool EhSt(string cst) => cst is "201" or "202" or "203" or "500" || (cst.Length is 2 or 3 && cst[^2..] is "10" or "30" or "60" or "70");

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
        valor is < 0 ? "o valor é negativo: o programa não desconta devolução."
        : valor is 0 ? "o valor precisa ser maior que zero."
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

    /// <summary>O que já passou: o que está à vista e o que está escondido no Excel, e as devoluções de cada um, sem o sinal.</summary>
    private readonly record struct Somas(decimal AVista, decimal Escondido, decimal Devolvido, decimal DevolvidoEscondido)
    {
        public Somas Mais(decimal valor, bool escondida) => (valor < 0, escondida) switch
        {
            (false, false) => this with { AVista = AVista + valor },
            (false, true) => this with { Escondido = Escondido + valor },
            (true, false) => this with { Devolvido = Devolvido - valor },
            _ => this with { DevolvidoEscondido = DevolvidoEscondido - valor },
        };

        // O total da planilha pode contar ou não as escondidas, e descontar ou não as devoluções.
        public bool Fecha(decimal valor)
        {
            decimal[] possiveis = [AVista, AVista - Devolvido, AVista + Escondido, AVista + Escondido - Devolvido - DevolvidoEscondido];
            return possiveis.Any(soma => soma > 0 && Math.Abs(valor - soma) <= Centavos);
        }
    }

    /// <summary>Diz total, ou não tem nome nem código e o valor é a soma do que veio antes.</summary>
    private static bool EhTotal(LinhaDaPlanilha linha, bool faltaNome, string? codigo, decimal? valor, Somas soma, Somas desdeOTotal)
    {
        if (codigo is not null)
        {
            return false;
        }
        var fecha = valor is > 0 && (soma.Fecha(valor.Value) || desdeOTotal.Fecha(valor.Value));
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
