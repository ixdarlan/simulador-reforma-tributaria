using System.Text;
using Simulador.Motor;

namespace Simulador.Parametros;

/// <summary>
/// Um produto ou serviço com uma das tributações que ele pode ter.
/// O nome pode ser curto ("Sofá e poltrona de madeira"); aí o oficial traz o texto da tabela.
/// </summary>
public sealed record ProdutoEncontrado(string Codigo, string Nome, bool Servico, Classificacao Classificacao, ProdutoDoSeletivo? Seletivo, string? NomeOficial = null)
{
    /// <summary>"1006.30" ou "1.2201.11.00".</summary>
    public string CodigoFormatado => Servico ? Pontuar(Codigo, 1, 5, 7) : Pontuar(Codigo, 4, 6);

    public string CodigoComSigla => $"{(Servico ? "NBS" : "NCM")} {CodigoFormatado}";

    /// <summary>O nome e, na linha de baixo, o texto da tabela oficial.</summary>
    public string NomeInteiro => NomeOficial is null ? Nome : $"{Nome}\n{(Servico ? "NBS" : "NCM")} {CodigoFormatado}: {NomeOficial}";

    public override string ToString() => $"{Nome}, {CodigoFormatado}";

    private static string Pontuar(string codigo, params int[] cortes)
    {
        var texto = new StringBuilder();
        for (var i = 0; i < codigo.Length; i++)
        {
            if (cortes.Contains(i))
            {
                texto.Append('.');
            }
            texto.Append(codigo[i]);
        }
        return texto.ToString();
    }
}

/// <summary>Acha produto por nome ou código, sem acento e sem diferença de maiúscula.</summary>
public sealed class BuscaDeProdutos
{
    /// <summary>
    /// Palavras é o nome com o grupo que o explica; Proprias, só o nome deste código; DoCaminho, os grupos acima dele.
    /// A classificação só vem quando o produto é a parte do código que tem regra própria.
    /// </summary>
    private sealed record Item(string Codigo, string Nome, string Oficial, bool Servico, string[] Palavras, string[] Proprias, string[] DoCaminho,
        bool NaBusca, Classificacao? Propria, Atalho? Atalho);

    /// <summary>A palavra do dia a dia que leva a um código. Só ajuda a achar: a regra continua a da tabela. A chave pode ter mais de uma palavra: "batata frita".</summary>
    private sealed record Atalho(int Ordem, string Nome, string[][] Chaves, string[] Todas);

    private const string RegraGeral = "000001";

    // Combustível, livro, banco, seguro, ônibus e metrô vêm na frente mesmo sem conta: mostrar a tributação integral seria pior.
    private static readonly string[] NaFrenteSemConta = ["620001", "410008", "010002", "400001"];

    // Regras que valem pelo que o produto é, na ordem em que uma passa na frente da outra. As demais dependem de quem compra, de quem vende ou do uso.
    private static readonly string[] DoProprioProduto =
        ["200003", "200014", "200018", "200021", "200053", "200027", "200028", "200029", "200032", "200034", "200035", "200036", "200041", "200046", "200047", "200048",
            "200049", "200051", "011002", "011003", "011005"];

    // No começo do nome, estas palavras não dizem de que produto se trata: "Outros", "De algodão", "Congelado".
    private static readonly HashSet<string> NaoDizemNada = [.. Palavras("""
        a à ao aos as às até com contra da das de do dos em na nas no nos noutra noutro para por que sem tendo não unicamente simplesmente especialmente biaxialmente
        outro outra próprio própria inferior superior total capaz aberto acondicionado acondicionada acrílico acrílica adicionado adicionada alimentado alimentada anidro
        apresentado apresentada automático automática autopropulsado autopropulsada baritado bifásico branco branqueado bruto calcinado calcinada cardado circular cobrindo
        combinado combinada concebido concebida congelado congelada constituído constituída corado crepado crepada cru crua curtido descafeinado descascado desossado desossada
        destinado destinada digital dividido elétrico eletrolítico equipado estampado estanhado estirado estofado eviscerado eviscerada feito fixo forjado forjada fresco fresca
        frigorífico funcionando fundido galvanizado galvanizada híbrido horizontal impregnado impregnada industrial inteiro inteira isotérmico lavado lavada liquefeito líquido
        manual mecânico mecânica metalizado moído monocilíndrico monofásico montado montada munido munida obtido obtida oco ondulado parboilizado penteado pintado piquelado
        piquelada plena polido portátil prateado pré prenhe quebrado recoberto reforçado reforçada refinado reforma retorcido revestido revestida saturado seco seca semibranqueado
        semibranqueada sensibilizado simples síncrono soldado sólido tinto torrado trifásico triturado triturada tubular vivo viva vulcanizado
        """)];

    // Entre as palavras digitadas, estas só ligam as outras.
    private static readonly HashSet<string> Ligacoes = [.. Palavras("a ao aos as com da das de do dos e em na nas no nos o os ou para pra por um uma")];

    private readonly TabelasEmbutidas _tabelas;
    private readonly Lazy<List<Item>> _itens;
    private readonly Lazy<ILookup<string, Item>> _porCodigo;
    private readonly Lazy<HashSet<string>> _palavras;
    private readonly List<(string Palavra, string[] Oficial)> _sinonimos;

    public BuscaDeProdutos(TabelasEmbutidas tabelas)
    {
        _tabelas = tabelas;
        var arquivo = LeitorDeTabelas.DoPrograma.Ler<ArquivoDeAtalhos>("atalhos.json");
        _sinonimos = [.. arquivo.Sinonimos.Select(s => (Palavras(s.Palavra)[0], Palavras(s.Oficial)))];
        var atalhos = arquivo.Atalhos.Select((a, i) =>
        {
            string[][] chaves = [.. a.Chaves.Select(Palavras)];
            return (Produto: (a.Codigo, a.Classificacao), Atalho: new Atalho(i, a.Nome, chaves, [.. chaves.SelectMany(c => c), .. (a.Extras ?? []).Append(a.Nome).SelectMany(Palavras)]));
        }).ToDictionary(x => x.Produto, x => x.Atalho);
        _itens = new(() => [.. Indexar(tabelas.Ncm, servico: false, atalhos), .. Indexar(tabelas.Nbs, servico: true, atalhos)]);
        _porCodigo = new(() => _itens.Value.ToLookup(i => i.Codigo));
        _palavras = new(() => [.. _itens.Value.SelectMany(i => i.Palavras), .. _sinonimos.Select(s => s.Palavra)]);
    }

    /// <summary>Monta a lista antes de alguém procurar. Leva meio segundo: o programa chama fora da tela, depois de abrir.</summary>
    public void Preparar() => _ = _itens.Value;

    public IReadOnlyList<ProdutoEncontrado> Buscar(string texto, int maximo = 8)
    {
        var digitos = new string([.. texto.Where(char.IsAsciiDigit)]);
        var ehCodigo = digitos.Length >= 2 && texto.All(c => char.IsAsciiDigit(c) || c is '.' or ' ' or '-');
        IEnumerable<Item> achados;
        if (ehCodigo)
        {
            achados = _itens.Value
                .Where(i => i.NaBusca && i.Codigo.StartsWith(digitos, StringComparison.Ordinal))
                .OrderBy(i => i.Codigo.Length)
                .ThenBy(i => i.Codigo, StringComparer.Ordinal);
        }
        else
        {
            var digitadas = SemLigacao(Palavras(texto));
            achados = PelasPalavras(digitadas);
            if (!achados.Any())
            {
                achados = PelasPalavras([.. digitadas.Select(Consertar)]);
            }
            achados = RemedioAntesDaSubstancia([.. achados]);
        }
        return [.. achados.Take(maximo).SelectMany(Principais).Take(maximo)];
    }

    private IEnumerable<Item> PelasPalavras(string[] digitadas)
    {
        string[] oficiais = [.. digitadas.SelectMany(p => _sinonimos.Find(s => Reconhece(s.Palavra, p)).Oficial ?? [p])];
        var achados = PeloAtalho(digitadas).Concat(PorNome(oficiais));
        if (!oficiais.SequenceEqual(digitadas))
        {
            achados = achados.Concat(PorNome(digitadas));
        }
        return achados.Distinct();
    }

    /// <summary>
    /// "Aroz" é arroz: com uma letra a mais, a menos ou trocada. Só quando nada foi achado, e só para a palavra que as tabelas não conhecem.
    /// A do dia a dia vale a partir de quatro letras; a da tabela oficial, de seis, para "uber" não virar outra coisa.
    /// </summary>
    private string Consertar(string digitada)
    {
        if (digitada.Length < 4 || _palavras.Value.Any(p => Comeca(p, digitada)))
        {
            return digitada;
        }
        var doDiaADia = _itens.Value.Where(i => i.Atalho is not null).OrderBy(i => i.Atalho!.Ordem)
            .SelectMany(i => i.Atalho!.Chaves).SelectMany(c => c)
            .FirstOrDefault(p => UmaLetra(p, digitada));
        return doDiaADia
            ?? (digitada.Length < 6 ? null : _palavras.Value.Where(p => UmaLetra(p, digitada)).Order(StringComparer.Ordinal).FirstOrDefault())
            ?? digitada;
    }

    private static bool UmaLetra(string a, string b)
    {
        if (a.Length < b.Length)
        {
            (a, b) = (b, a);
        }
        if (a.Length - b.Length > 1)
        {
            return false;
        }
        var i = 0;
        while (i < b.Length && a[i] == b[i])
        {
            i++;
        }
        // Do primeiro tropeço em diante, o resto é igual: pulando a letra que sobra, ou a trocada dos dois lados.
        return a.AsSpan(Math.Min(i + 1, a.Length)).SequenceEqual(b.AsSpan(Math.Min(a.Length == b.Length ? i + 1 : i, b.Length)));
    }

    /// <summary>Quem escreve o nome do princípio ativo procura o remédio (posição 3004), e não o produto químico (capítulo 29).</summary>
    private static IEnumerable<Item> RemedioAntesDaSubstancia(List<Item> achados) =>
        achados is [var primeiro, ..] && (Substancia(primeiro) || ComecaPor(primeiro, "3003")) && achados.Exists(Substancia)
            ? achados.OrderBy(i => ComecaPor(i, "3004") ? 0 : Substancia(i) ? 2 : 1)
            : achados;

    private static bool Substancia(Item item) => ComecaPor(item, "29");

    private static bool ComecaPor(Item item, string codigo) => !item.Servico && item.Codigo.StartsWith(codigo, StringComparison.Ordinal);

    /// <summary>O atalho só abre com todas as palavras digitadas: "aluguel de carro" não abre o do aluguel de casa.</summary>
    private IEnumerable<Item> PeloAtalho(string[] digitadas) => _itens.Value
        .Where(i => i.Atalho is { } a && a.Chaves.Any(c => c.All(p => digitadas.Any(d => Reconhece(p, d)))) && digitadas.All(d => a.Todas.Any(p => Comeca(p, d))))
        .OrderBy(i => i.Atalho!.Ordem);

    /// <summary>Quem fica longe do primeiro só tem a palavra de passagem: a tabela cita "pós de arroz" no estojo de maquiagem.</summary>
    private IEnumerable<Item> PorNome(string[] palavras)
    {
        var notas = _itens.Value.Where(i => i.NaBusca).Select(i => (Item: i, Nota: Nota(i, palavras))).Where(x => x.Nota > 0).ToList();
        var maior = notas.Select(x => x.Nota).DefaultIfEmpty().Max();
        return notas
            .Where(x => x.Nota * 5 >= maior * 3)
            .OrderByDescending(x => x.Nota)
            .ThenBy(x => x.Item.Codigo.Length)
            .ThenBy(x => x.Item.Codigo, StringComparer.Ordinal)
            .Select(x => x.Item);
    }

    /// <summary>Todas as tributações possíveis de um código. A primeira é a que vale se ninguém escolher.</summary>
    public IReadOnlyList<Classificacao> Tributacoes(string codigo)
    {
        var classes = _tabelas.ClassificacoesDoProduto(codigo);
        if (classes.FirstOrDefault(c => NaFrenteSemConta.Contains(c.Codigo)) is { } semConta)
        {
            return [semConta, _tabelas.Classificacao(RegraGeral)];
        }
        // A regra que a lei só dá a uma parte do código fica como opção: o resto paga a geral.
        var comConta = classes.Where(c => c.TemConta).ToList();
        var proprias = DoProprioProduto.Except(_tabelas.SoOpcao(codigo)).Select(p => comConta.Find(c => c.Codigo == p)).OfType<Classificacao>().ToList();
        return [.. proprias, _tabelas.Classificacao(RegraGeral), .. comConta.Except(proprias).Where(c => c.Codigo != RegraGeral)];
    }

    /// <summary>O produto de um caso guardado. Nulo se o código não está nas tabelas.</summary>
    public ProdutoEncontrado? PorCodigo(string codigo, string? categoria, string? classificacao = null)
    {
        var opcoes = _itens.Value.Where(i => i.Codigo == codigo).SelectMany(Principais).ToList();
        return opcoes.Find(o => o.Seletivo?.Id == categoria && o.Classificacao.Codigo == classificacao)
            ?? opcoes.Find(o => o.Seletivo?.Id == categoria)
            ?? opcoes.FirstOrDefault();
    }

    /// <summary>O que o código pode ser: "Fralda" e "Absorvente higiênico" têm o mesmo. Vazio se ele não está nas tabelas.</summary>
    public IReadOnlyList<ProdutoEncontrado> Opcoes(string codigo) =>
        [.. _porCodigo.Value[codigo].SelectMany(Principais).DistinctBy(p => (p.Classificacao.Codigo, p.Seletivo?.Id))];

    /// <summary>O produto com a tributação principal. Quando o Seletivo depende do tipo, um resultado para cada.</summary>
    private IEnumerable<ProdutoEncontrado> Principais(Item item)
    {
        var classe = item.Propria ?? Tributacoes(item.Codigo)[0];
        var seletivos = item.Servico || item.Propria is not null ? [] : _tabelas.OpcoesDoSeletivo(item.Codigo);
        return seletivos.Count == 0
            ? [Produto(item.Nome, null)]
            : seletivos.Select((s, i) => Produto(i == 0 ? item.Nome : s.Nome, s));

        ProdutoEncontrado Produto(string nome, ProdutoDoSeletivo? seletivo) =>
            new(item.Codigo, nome, item.Servico, classe, seletivo, item.Oficial == nome ? null : item.Oficial);
    }

    // A busca só mostra o código que tem uma resposta: se a regra depende de mais dígitos, quem aparece são os filhos.
    // O grupo fica guardado para abrir um arquivo salvo quando a regra ainda não descia tanto.
    private IEnumerable<Item> Indexar(IReadOnlyDictionary<string, string> nomes, bool servico, Dictionary<(string, string?), Atalho> atalhos)
    {
        var posicao = servico ? 5 : 4; // antes da posição só há capítulo, e capítulo não é produto
        var ambiguos = _tabelas.PrefixosComRegra(servico).SelectMany(c => Enumerable.Range(1, c.Length - 1).Select(n => c[..n])).ToHashSet();
        var repetidos = nomes.Where(n => n.Key.Length >= posicao).GroupBy(n => n.Value.TrimEnd('.', ':'), n => n.Key).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        foreach (var codigo in nomes.Keys.Where(c => c.Length >= posicao))
        {
            string[] Nomes(int de) => [.. Enumerable.Range(de, codigo.Length - de + 1).Select(n => nomes.GetValueOrDefault(codigo[..n])).OfType<string>().Select(n => n.TrimEnd('.', ':'))];
            string[] caminho = Nomes(posicao);
            var (proprio, visivel, naTela, naLista) = NomeNaBusca(caminho, repetidos);
            var oficial = caminho.Distinct().Aggregate(Juntar);
            var grupos = Palavras(string.Join(' ', Nomes(2)[..^1]));
            var naBusca = !ambiguos.Contains(codigo);
            var atalho = atalhos.GetValueOrDefault((codigo, null));
            var nome = atalho?.Nome ?? naLista;
            var semGrupo = atalho?.Nome ?? (PrecisaDoGrupo(proprio) ? naTela : proprio); // a condição já diz de qual dos dois se trata
            yield return new Item(codigo, nome, oficial, servico, Palavras(visivel), Palavras(proprio), grupos, naBusca, null, atalho);
            foreach (var (classe, nomeDaParte, condicao) in _tabelas.Partes(codigo))
            {
                var daParte = atalhos.GetValueOrDefault((codigo, classe.Codigo));
                yield return nomeDaParte is null
                    ? new Item(codigo, daParte?.Nome ?? Juntar(char.ToUpperInvariant(condicao![0]) + condicao[1..], semGrupo), oficial, servico,
                        Palavras($"{visivel} {condicao}"), Palavras($"{proprio} {condicao}"), grupos, naBusca, classe, daParte)
                    : new Item(codigo, daParte?.Nome ?? nomeDaParte, oficial, servico, Palavras(nomeDaParte), Palavras(nomeDaParte), [], naBusca, classe, daParte);
            }
        }
    }

    /// <summary>
    /// O nome da tabela pressupõe o do grupo: "Congelado" é suco de laranja. Quando o nome sozinho não diz nada, o grupo vem antes.
    /// Quando diz, mas aparece em mais de um lugar ("Batatas" frescas, congeladas e em conserva), o grupo vem depois.
    /// </summary>
    private static (string Proprio, string Visivel, string NaTela, string NaLista) NomeNaBusca(string[] caminho, HashSet<string> repetidos)
    {
        var (proprio, grupos) = (caminho[^1], caminho[..^1]);
        if (grupos.Length > 0 && PrecisaDoGrupo(proprio))
        {
            var grupo = Array.FindLast(grupos, g => !PrecisaDoGrupo(g)) ?? grupos[0];
            // "Polido ou brunido" há no arroz parboilizado e no não parboilizado: aí os grupos do meio vão junto, ou as duas linhas ficam iguais.
            var inteiro = proprio;
            if (repetidos.Contains(proprio))
            {
                foreach (var meio in grupos[(Array.LastIndexOf(grupos, grupo) + 1)..].Reverse().Where(g => g != proprio && Palavras(g) is not ["outro" or "outra"]))
                {
                    inteiro = Juntar(meio, inteiro);
                }
            }
            return (proprio, Juntar(grupo, proprio), Juntar(Encurtar(grupo), proprio), Juntar(Encurtar(grupo), inteiro));
        }
        if (repetidos.Contains(proprio) && Array.FindLast(grupos, g => g != proprio && Palavras(g) is not ["outro" or "outra"]) is { } outro)
        {
            return (proprio, Juntar(proprio, outro), Juntar(proprio, outro), Juntar(proprio, outro));
        }
        return (proprio, proprio, proprio, proprio);
    }

    private static string Juntar(string antes, string nome) => $"{antes}: {char.ToLowerInvariant(nome[0])}{nome[1..]}";

    /// <summary>Há grupo com um parágrafo de nome. Na lista vai o começo; o texto inteiro fica na dica.</summary>
    private static string Encurtar(string grupo)
    {
        if (grupo.Length <= 60)
        {
            return grupo;
        }
        var pausa = grupo.LastIndexOfAny([',', ';', '('], 45);
        return grupo[..(pausa >= 20 ? pausa : grupo.LastIndexOf(' ', 45))].TrimEnd() + "…";
    }

    private static bool PrecisaDoGrupo(string nome) => Palavras(nome) is not [var primeira, ..] || NaoDizemNada.Contains(primeira);

    /// <summary>Todas as palavras precisam aparecer. Vale mais no começo do nome, inteira e no nome do próprio código; quase nada no grupo.</summary>
    private static int Nota(Item item, string[] palavras)
    {
        var nota = 0;
        foreach (var palavra in palavras)
        {
            var posicao = Array.FindIndex(item.Palavras, p => Comeca(p, palavra));
            if (posicao >= 0)
            {
                nota += 100 - Math.Min(posicao, 20) * 3 + (Igual(item.Palavras[posicao], palavra) ? 20 : 0) + (item.Proprias.Any(p => Comeca(p, palavra)) ? 10 : 0);
            }
            else if (item.DoCaminho.Any(p => Comeca(p, palavra)))
            {
                nota += 10;
            }
            else
            {
                return 0;
            }
        }
        return nota;
    }

    /// <summary>
    /// A chave ou o sinônimo, mesmo pela metade: "sabon" já é sabonete. Mas a palavra que a tabela tem inteira vale por ela mesma: "bola" não é bolacha.
    /// </summary>
    private bool Reconhece(string palavra, string digitada) =>
        Igual(palavra, digitada) || (digitada.Length > 2 && Comeca(palavra, digitada) && !_palavras.Value.Contains(digitada));

    /// <summary>A palavra digitada pode estar pela metade.</summary>
    private static bool Comeca(string palavra, string digitada) => palavra.StartsWith(digitada, StringComparison.Ordinal) || Igual(palavra, digitada);

    /// <summary>Sem o plural, "cofres" vira "cofr" e "perfis" vira "perfi": quem digita "cofre" ou "perfil" está certo.</summary>
    private static bool Igual(string palavra, string digitada) => palavra == digitada
        || (digitada.Length == palavra.Length + 1 && digitada.StartsWith(palavra, StringComparison.Ordinal) && (palavra[^1], digitada[^1]) is ('r' or 'z', 'e') or ('i', 'l'));

    private static string[] SemLigacao(string[] palavras) => palavras.Where(p => !Ligacoes.Contains(p)).ToArray() is { Length: > 0 } certas ? certas : palavras;

    private static string[] Palavras(string texto)
    {
        var limpo = new StringBuilder(texto.Length);
        foreach (var c in texto)
        {
            limpo.Append(char.IsLetterOrDigit(c) ? SemAcento(char.ToLowerInvariant(c)) : ' ');
        }
        return [.. limpo.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Singular)];
    }

    // string.Normalize não tira acento quando o programa roda sem as tabelas de idioma do sistema.
    private static char SemAcento(char c)
    {
        const string com = "áàâãäéèêëíìîïóòôõöúùûüçñ";
        const string sem = "aaaaaeeeeiiiiooooouuuucn";
        var i = com.IndexOf(c);
        return i < 0 ? c : sem[i];
    }

    /// <summary>De "feijoes" para "feijao", já sem acento. Serve só para comparar.</summary>
    private static string Singular(string p) => p switch
    {
        { Length: > 3 } when p.EndsWith("oes", StringComparison.Ordinal) || p.EndsWith("aes", StringComparison.Ordinal) => p[..^3] + "ao",
        { Length: > 4 } when p.EndsWith("ais", StringComparison.Ordinal) || p.EndsWith("eis", StringComparison.Ordinal) || p.EndsWith("ois", StringComparison.Ordinal) => p[..^2] + "l",
        { Length: > 4 } when p.EndsWith("ns", StringComparison.Ordinal) => p[..^2] + "m",
        { Length: > 4 } when p.EndsWith("res", StringComparison.Ordinal) || p.EndsWith("zes", StringComparison.Ordinal) => p[..^2],
        { Length: > 3 } when p.EndsWith('s') && !p.EndsWith("ss", StringComparison.Ordinal) => p[..^1],
        _ => p,
    };
}
