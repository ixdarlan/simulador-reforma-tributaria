using System.Globalization;
using System.Text.RegularExpressions;
using Simulador.Relatorio;

namespace Simulador.Empresa.Planilha;

/// <summary>Aviso entra na conta. As outras ficam de fora, mas à vista.</summary>
public enum SituacaoDaLinha { Certa, Aviso, Problema, Total, Fora, SubstituicaoTributaria, Oculta, Combustivel, DevolucaoDeVenda, NaoEVenda }

/// <param name="Codigo">Como está na planilha.</param>
/// <param name="Valor">Como está na planilha.</param>
/// <param name="Linha">O que entra. Nulo quando não há o que trazer.</param>
public sealed record LinhaConferida(int Numero, string Nome, string Codigo, string Valor, SituacaoDaLinha Situacao, IReadOnlyList<string> Problemas, LinhaColada? Linha)
{
    public bool Entra => Situacao is SituacaoDaLinha.Certa or SituacaoDaLinha.Aviso;

    /// <summary>Quanto a linha tira do total e o programa não desconta.</summary>
    public decimal Devolvido { get; init; }

    /// <summary>O problema que vale para a coluna toda: o resumo da colagem diz uma vez só.</summary>
    internal string? DaColuna { get; init; }

    /// <summary>O que dizer da coluna lida, sem pôr a linha em dúvida: a janela mostra, a colagem não repete.</summary>
    public string? AvisoDaColuna { get; init; }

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
        ["salario", "salarios", "inss", "fgts", "prolabore", "ferias", "rescisao", "rescisoes", "juros", "iptu", "ipva", "darf", "irpj", "csll", "emprestimo", "emprestimos", "financiamento", "financiamentos"];
    private static readonly string[] DaFolha = ["pagamento", "pagto", "pgto", "salarial", "funcionarios", "empregados", "colaboradores", "encargos"];
    private static readonly string[] Despesas =
        ["energia", "luz", "aluguel", "alugueis", "condominio", "contador", "contabilidade", "contabil", "contabeis", "internet", "telefone", "telefonia", "honorarios", "consultoria", "publicidade", "marketing"];

    // O motivo se repete em cada linha da tela: um título enorme, vezes milhares de linhas, derrubaria o programa.
    private static string Curto(string titulo) => titulo.Length <= 60 ? titulo : $"{titulo[..60]}…";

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
        var codigosDoSimples = palpite.Colunas.TryGetValue(Campo.Cst, out var doCst) && ColunaDeCsosn(linhas, palpite.Titulo, doCst);
        var doPreco = vendaOuCompra && palpite.Titulo >= 0 && Na(linhas[palpite.Titulo], Campo.Valor) is var titulo && Palpite.EhPrecoDeVendaOuCompra(titulo)
            ? $"\"{Curto(titulo)}\" pode ser o preço de uma unidade, e entrou como o valor do mês. Confira."
            : null;
        var doPrecoSozinho = vendaOuCompra && palpite.Titulo >= 0 && Na(linhas[palpite.Titulo], Campo.Valor) is var sozinho && Palpite.EhPrecoSozinho(sozinho)
            ? $"Li \"{Curto(sozinho)}\" como o valor do mês de cada linha. Se for o preço de uma unidade, troque pela coluna do total."
            : null;
        var ficouNaAliquota = onde == OndeColar.Contratos ? "a alíquota padrão" : "a alíquota do estado";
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
            var total = EhTotal(linha, nome, temNome, Codigo(codigo, _ => { }), valor, soma, desdeOTotal);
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
                problemas.Add($"não sei se {comoEsta.TrimEnd('%')} é {FormatoBr.Porcento(escrita.Value * 100)} ou {comoEsta}: ficou {ficouNaAliquota}.");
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
            if (onde == OndeColar.Compras && NaoDaCredito(palavras))
            {
                problemas.Clear();
                conferidas.Add(Conferida(SituacaoDaLinha.Fora, lida with { Despesa = true }));
                continue;
            }
            var cfop = "";
            if (onde == OndeColar.Vendas && Na(linha, Campo.Cfop) is { Length: > 0 } doCfop)
            {
                cfop = UmCfop().Match(doCfop) is { Success: true } achado ? achado.Groups[1].Value + achado.Groups[2].Value : "";
                // Com dois códigos diferentes, a linha não é excluída nem tratada por nenhum deles: quem confere é a pessoa.
                if (cfop.Length > 0 && OutroCfop().Match(doCfop) is { Success: true } outro && outro.Groups[1].Value + outro.Groups[2].Value != cfop)
                {
                    cfop = "";
                    problemas.Add($"há mais de um CFOP em \"{doCfop}\": entrou como venda. Confira.");
                }
                else if (cfop.Length == 0)
                {
                    problemas.Add($"não entendi o CFOP \"{doCfop}\": entrou como venda. Confira.");
                }
                else if (PorQueNaoEVenda(cfop) is var (situacao, motivo))
                {
                    problemas.Clear();
                    problemas.Add(motivo);
                    conferidas.Add(Conferida(situacao, lida));
                    continue;
                }
            }
            var cst = Digitos(Na(linha, Campo.Cst));
            // O Excel grava 02 como 2 numa coluna de número. O CST tem sempre dois dígitos; o CSOSN tem três e não muda.
            if (cst.Length == 1)
            {
                cst = "0" + cst;
            }
            var doSimples = codigosDoSimples && Csosn.Contains(cst);
            // 201, 202, 203 e 500 são CSOSN, o código de quem está no Simples (Ajuste SINIEF 3/2010).
            if (Movimentos.TemSt(cfop) || (doSimples ? cst is "201" or "202" or "203" or "500" : CstDoIcms.TemSt(cst)))
            {
                problemas.Clear();
                problemas.Add("o programa ainda não faz a conta da substituição tributária.");
                conferidas.Add(Conferida(SituacaoDaLinha.SubstituicaoTributaria, lida));
                continue;
            }
            // Com três dígitos, 102 e 202 terminam em 02: só o NCM diz que é combustível.
            if (!doSimples && CstDoIcms.DeCombustivel(cst) && (cst.Length == 2 || EhCombustivel(lida.Codigo)))
            {
                problemas.Clear();
                problemas.Add("combustível com ICMS cobrado uma vez só: o programa ainda não faz essa conta.");
                conferidas.Add(Conferida(SituacaoDaLinha.Combustivel, lida));
                continue;
            }
            if (!doSimples && CstDoIcms.PodeTerSt(cst))
            {
                problemas.Add($"o CST {cst} pode ter substituição tributária, que o programa não calcula. Confira.");
            }
            else if (!codigosDoSimples && cst == "500")
            {
                problemas.Add("li 500 como CST: origem 5, tributação normal. Se for CSOSN, é substituição tributária: desmarque.");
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
            if (vendaOuCompra && !lida.Despesa && aliquota == 0 && cst.Length == 0 && lida.Codigo?.Length != Nbs)
            {
                problemas.Add("alíquota zero. Se for substituição tributária, o programa não calcula.");
            }
            if (doPreco is not null)
            {
                problemas.Add(doPreco);
            }
            conferidas.Add(Conferida(problemas.Count > 0 ? SituacaoDaLinha.Aviso : SituacaoDaLinha.Certa, lida) with { EraFracao = fracao && !comSinal && aliquota is > 0, DaColuna = doPreco, AvisoDaColuna = doPrecoSozinho });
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
            yield return $"{FormatoBr.Reais(devolvido)} em linhas negativas, como devolução ou desconto, não foram descontados.";
        }
        var devolvidoPeloCfop = linhas.Where(l => l.Situacao == SituacaoDaLinha.DevolucaoDeVenda).Sum(l => l.Linha!.Valor);
        if (devolvidoPeloCfop > 0)
        {
            yield return $"{FormatoBr.Reais(devolvidoPeloCfop)} são devoluções de venda, pelo CFOP, e não foram descontados das vendas.";
        }
        var naoVenda = linhas.Where(l => l.Situacao == SituacaoDaLinha.NaoEVenda).Sum(l => l.Linha!.Valor);
        if (naoVenda > 0)
        {
            yield return $"Ficou de fora o que, pelo CFOP, não é venda, {FormatoBr.Reais(naoVenda)}.";
        }
        var substituicao = linhas.Where(l => l.Situacao == SituacaoDaLinha.SubstituicaoTributaria).Sum(l => l.Linha!.Valor);
        if (substituicao > 0)
        {
            yield return $"Ficou de fora o que tem substituição tributária, {FormatoBr.Reais(substituicao)}. O programa ainda não faz essa conta.";
        }
        var combustivel = linhas.Where(l => l.Situacao == SituacaoDaLinha.Combustivel).Sum(l => l.Linha!.Valor);
        if (combustivel > 0)
        {
            yield return $"Ficou de fora o combustível com ICMS cobrado uma vez só, {FormatoBr.Reais(combustivel)}. O programa ainda não faz essa conta.";
        }
    }

    // Nulo quando é venda. A regra é a da leitura do SPED, mais a venda de serviço, energia, comunicação e transporte.
    private static (SituacaoDaLinha, string)? PorQueNaoEVenda(string cfop)
    {
        var movimento = Movimentos.Ler(cfop);
        if (movimento == Movimento.Venda || (movimento == Movimento.Outro && cfop[0] is '5' or '6' && EhServico(cfop)))
        {
            return null;
        }
        if (movimento == Movimento.DevolucaoDeVenda)
        {
            return (SituacaoDaLinha.DevolucaoDeVenda, $"é devolução de venda (CFOP {cfop}): não é venda, e o programa não a desconta. Tire o valor da venda do mesmo produto.");
        }
        var motivo = movimento switch
        {
            Movimento.Exportacao => $"pelo CFOP {cfop}, é exportação, e não venda no Brasil.",
            Movimento.DevolucaoDeCompra => $"pelo CFOP {cfop}, é devolução de compra, e não venda.",
            Movimento.Transferencia => $"pelo CFOP {cfop}, é transferência entre estabelecimentos, e não venda.",
            Movimento.Compra or Movimento.UsoEConsumo or Movimento.Ativo => $"pelo CFOP {cfop}, é nota de entrada, e não venda.",
            _ => $"o CFOP {cfop} não é de venda (remessa, brinde, retorno e outros). Marque se for venda.",
        };
        return (SituacaoDaLinha.NaoEVenda, motivo);
    }

    // 5251 a 5258 (energia), 5301 a 5307 (comunicação), 5351 a 5360 e 5932 (transporte), 5933 (serviço com ISS).
    private static bool EhServico(string cfop) =>
        int.Parse(cfop.AsSpan(1), CultureInfo.InvariantCulture) is (>= 251 and <= 258) or (>= 301 and <= 307) or (>= 351 and <= 360) or 932 or 933;

    /// <summary>Os quatro números do CFOP da célula. Vazio quando não há, ou quando há dois diferentes.</summary>
    internal static string LerCfop(string celula)
    {
        var cfop = UmCfop().Match(celula) is { Success: true } achado ? achado.Groups[1].Value + achado.Groups[2].Value : "";
        return cfop.Length > 0 && OutroCfop().Match(celula) is { Success: true } outro && outro.Groups[1].Value + outro.Groups[2].Value != cfop ? "" : cfop;
    }

    // "5102", "5.102" ou "5102 - Venda de mercadoria".
    [GeneratedRegex(@"^\s*([123567])\.?([0-9]{3})(?!\d)")]
    private static partial Regex UmCfop();

    // Um segundo código logo depois do primeiro: "5102/6102", "5102 e 5405". Número no meio da descrição não conta.
    [GeneratedRegex(@"^\s*[123567]\.?[0-9]{3}(?:\s*(?:[-/;,|+&]|e\b|ou\b)\s*|\s+)([123567])\.?([0-9]{3})(?![0-9])")]
    private static partial Regex OutroCfop();

    private static readonly string[] Csosn = ["101", "102", "103", "201", "202", "203", "300", "400", "500", "900"];

    private static string Digitos(string celula) => string.Concat(celula.TakeWhile(char.IsAsciiDigit));

    // A coluna é de CSOSN quando o título diz, ou quando há um código que não existe como CST. "500" sozinho é CST.
    private static bool ColunaDeCsosn(IReadOnlyList<LinhaDaPlanilha> linhas, int titulo, int coluna) =>
        (titulo >= 0 && Palpite.Palavras(linhas[titulo].Na(coluna)).Contains("csosn"))
        || linhas.Skip(titulo + 1).Any(l => Digitos(l.Na(coluna)) is "101" or "102" or "103" or "201" or "202" or "203");

    // Capítulo 27, etanol e biodiesel.
    private static bool EhCombustivel(string? ncm) => ncm is { Length: Ncm } && (ncm.StartsWith("27", StringComparison.Ordinal) || ncm.StartsWith("2207", StringComparison.Ordinal) || ncm.StartsWith("3826", StringComparison.Ordinal));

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
        valor is < 0 ? "o valor é negativo, e o programa não desconta."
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

    /// <summary>
    /// Sem código: diz total; ou o valor é a soma do que veio antes e a linha não tem nome ou começa com total; ou o nome
    /// acaba em total, como no Subtotal do Excel, e o valor é a soma do que veio depois do último total.
    /// </summary>
    private static bool EhTotal(LinhaDaPlanilha linha, string nome, bool temNome, string? codigo, decimal? valor, Somas soma, Somas desdeOTotal)
    {
        if (codigo is not null)
        {
            return false;
        }
        var fechaOBloco = valor is > 0 && desdeOTotal.Fecha(valor.Value);
        var fecha = fechaOBloco || (valor is > 0 && soma.Fecha(valor.Value));
        return SoTotal(linha)
            || (fecha && ((temNome && nome.Length == 0) || linha.Celulas.Any(ComecaComTotal)))
            || (fechaOBloco && TerminaComTotal(nome));
    }

    private static bool TerminaComTotal(string nome) => Palpite.Palavras(nome) is [_, .., "total" or "totais" or "subtotal"];

    // "Total do mês" é um total. "Total Flex, óleo de motor" é um produto.
    private static bool SoTotal(LinhaDaPlanilha linha) => linha.Celulas.Any(c => ComecaComTotal(c) && Palpite.Palavras(c).Skip(1).All(p => DepoisDeTotal.Contains(p) || DeTotal.Contains(p)));

    private static bool ComecaComTotal(string celula) => Palpite.Palavras(celula) is [var primeira, .. var resto] && (DeTotal.Contains(primeira) || (primeira is "sub" or "valor" && resto is ["total", ..]));

    // "Folha de alumínio" é produto, e "das" também é preposição: a folha precisa ser a de pagamento, e o DAS abre ou fecha o nome.
    private static bool NaoDaCredito(string[] nome) =>
        nome.Any(ForaDasCompras.Contains)
        || nome is ["pro", "labore", ..] or ["das", ..] or [.., "das"] or ["folha"]
        || (nome.Contains("folha") && nome.Any(DaFolha.Contains));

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
