using System.Text;
using Simulador.Motor;

namespace Simulador.Parametros;

/// <summary>Um produto ou serviço com uma das tributações que ele pode ter.</summary>
public sealed record ProdutoEncontrado(string Codigo, string Nome, bool Servico, Classificacao Classificacao, ProdutoDoSeletivo? Seletivo)
{
    /// <summary>"1006.30" ou "1.2201.11.00".</summary>
    public string CodigoFormatado => Servico ? Pontuar(Codigo, 1, 5, 7) : Pontuar(Codigo, 4, 6);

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
    /// <summary>A classificação só vem quando o produto é a parte do código que tem regra própria.</summary>
    private sealed record Item(string Codigo, string Nome, bool Servico, string[] Palavras, string[] PalavrasDoCaminho, bool NaBusca, Classificacao? Propria = null);

    private const string RegraGeral = "000001";

    // Combustível e livro vêm na frente mesmo sem conta: mostrar a tributação integral seria pior.
    private static readonly string[] NaFrenteSemConta = ["620001", "410008"];

    // Reduções que valem pelo que o produto é. As outras dependem de quem compra, de quem vende ou do uso.
    private static readonly string[] DoProprioProduto =
        ["200003", "200014", "200027", "200028", "200029", "200032", "200034", "200035", "200046", "200047", "200048"];

    // O nome do dia a dia e o nome da tabela oficial.
    private static readonly Dictionary<string, string> Sinonimos = new()
    {
        ["notebook"] = "maquina automatica processamento dados portateis",
        ["celular"] = "telefone inteligente",
        ["smartphone"] = "telefone inteligente",
        ["televisao"] = "aparelho receptor televisao",
        ["tv"] = "televisao",
        ["geladeira"] = "refrigerador",
        ["carro"] = "automo passageiro",
        ["moto"] = "motocicleta",
        ["remedio"] = "medicamento",
        ["hotel"] = "hospedagem visitante",
        ["pousada"] = "hospedagem visitante",
        ["escola"] = "ensino",
        ["educacao"] = "ensino",
        ["faculdade"] = "educacional superior",
        ["advogado"] = "juridico",
        ["contador"] = "contabil",
        ["dentista"] = "odontologico",
        ["lanchonete"] = "refeicao",
        ["diesel"] = "oleo diesel",
        ["etanol"] = "alcool etilico",
        ["refrigerante"] = "agua adicionada acucar",
        ["pinga"] = "cachaca",
        ["absorvente"] = "absorvente higienico",
        ["revista"] = "publicacao periodica",
        ["aluguel"] = "locacao",
        ["frete"] = "transporte carga",
        ["passagem"] = "transporte nacional passageiro",
        ["aerea"] = "aere",
        ["internet"] = "rede mundial computador",
    };

    private readonly TabelasEmbutidas _tabelas;
    private readonly Lazy<List<Item>> _itens;

    public BuscaDeProdutos(TabelasEmbutidas tabelas)
    {
        _tabelas = tabelas;
        _itens = new(() => [.. Indexar(tabelas.Ncm, servico: false), .. Indexar(tabelas.Nbs, servico: true)]);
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
            var digitadas = Palavras(texto);
            string[] oficiais = [.. digitadas.SelectMany(p => Sinonimos.TryGetValue(p, out var oficial) ? oficial.Split(' ').Select(Singular) : [p])];
            achados = PorNome(oficiais).Concat(PorNome(digitadas)).Distinct();
        }
        return [.. achados.Take(maximo).SelectMany(Principais).Take(maximo)];
    }

    private IEnumerable<Item> PorNome(string[] palavras) => _itens.Value
        .Where(i => i.NaBusca)
        .Select(i => (Item: i, Nota: Nota(i, palavras)))
        .Where(x => x.Nota > 0)
        .OrderByDescending(x => x.Nota)
        .ThenBy(x => x.Item.Codigo.Length)
        .ThenBy(x => x.Item.Codigo, StringComparer.Ordinal)
        .Select(x => x.Item);

    /// <summary>Todas as tributações possíveis de um código. A primeira é a que vale se ninguém escolher.</summary>
    public IReadOnlyList<Classificacao> Tributacoes(string codigo)
    {
        var classes = _tabelas.ClassificacoesDoProduto(codigo);
        if (classes.FirstOrDefault(c => NaFrenteSemConta.Contains(c.Codigo)) is { } semConta)
        {
            return [semConta, _tabelas.Classificacao(RegraGeral)];
        }
        // A regra que a lei só dá a uma parte do código fica como opção: o resto paga a geral.
        var deParte = _tabelas.Partes(codigo).Select(p => p.Classificacao.Codigo);
        var comConta = classes.Where(c => c.TemConta).ToList();
        var proprias = DoProprioProduto.Except(deParte).Select(p => comConta.Find(c => c.Codigo == p)).OfType<Classificacao>().ToList();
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

    /// <summary>O produto com a tributação principal. Quando o Seletivo depende do tipo, um resultado para cada.</summary>
    private IEnumerable<ProdutoEncontrado> Principais(Item item)
    {
        if (item.Propria is not null)
        {
            return [new ProdutoEncontrado(item.Codigo, item.Nome, item.Servico, item.Propria, null)];
        }
        var classe = Tributacoes(item.Codigo)[0];
        var seletivos = item.Servico ? [] : _tabelas.OpcoesDoSeletivo(item.Codigo);
        return seletivos.Count == 0
            ? [new ProdutoEncontrado(item.Codigo, item.Nome, item.Servico, classe, null)]
            : seletivos.Select((s, i) => new ProdutoEncontrado(item.Codigo, i == 0 ? item.Nome : s.Nome, item.Servico, classe, s));
    }

    // A busca só mostra o código que tem uma resposta: se a regra depende de mais dígitos, quem aparece são os filhos.
    // O grupo fica guardado para abrir um arquivo salvo quando a regra ainda não descia tanto.
    private IEnumerable<Item> Indexar(IReadOnlyDictionary<string, string> nomes, bool servico)
    {
        var ambiguos = _tabelas.PrefixosComRegra(servico).SelectMany(c => Enumerable.Range(1, c.Length - 1).Select(n => c[..n])).ToHashSet();
        foreach (var (codigo, nome) in nomes)
        {
            if (codigo.Length < 4)
            {
                continue;
            }
            var pais = Enumerable.Range(2, codigo.Length - 2).Reverse().Select(n => nomes.GetValueOrDefault(codigo[..n])).OfType<string>().ToList();
            var visivel = nome;
            if (PrecisaDoPai(nome) && pais.Find(p => !PrecisaDoPai(p)) is { } pai)
            {
                visivel = Juntar(pai.TrimEnd('.', ':'), nome);
            }
            visivel = visivel.TrimEnd('.', ':');
            var caminho = Palavras(string.Join(' ', pais));
            var naBusca = !ambiguos.Contains(codigo);
            yield return new Item(codigo, visivel, servico, Palavras(nome), caminho, naBusca);
            foreach (var (classe, proprio, condicao) in _tabelas.Partes(codigo))
            {
                yield return proprio is null
                    ? new Item(codigo, Juntar(char.ToUpperInvariant(condicao![0]) + condicao[1..], visivel), servico, Palavras($"{nome} {condicao}"), caminho, naBusca, classe)
                    : new Item(codigo, proprio, servico, Palavras(proprio), [], naBusca, classe);
            }
        }
    }

    private static string Juntar(string antes, string nome) => $"{antes}: {char.ToLowerInvariant(nome[0])}{nome[1..]}";

    /// <summary>"Outros" ou "Com motor a gasolina" não dizem de que produto se trata.</summary>
    private static bool PrecisaDoPai(string nome) =>
        nome.Split(' ')[0] is "Outro" or "Outros" or "Outra" or "Outras" or "Outros," or "Outras," or "De" or "Do" or "Da" or "Com" or "Sem" or "Para" or "Que" or "Em" or "Não" or "Próprios" or "Próprias";

    /// <summary>Todas as palavras precisam aparecer. Vale mais no nome do que no grupo, e mais no começo.</summary>
    private static int Nota(Item item, string[] palavras)
    {
        var nota = 0;
        foreach (var palavra in palavras)
        {
            var posicao = Array.FindIndex(item.Palavras, p => p.StartsWith(palavra, StringComparison.Ordinal));
            if (posicao >= 0)
            {
                nota += 100 - Math.Min(posicao, 20) * 3 + (item.Palavras[posicao] == palavra ? 20 : 0);
            }
            else if (item.PalavrasDoCaminho.Any(p => p.StartsWith(palavra, StringComparison.Ordinal)))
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
        { Length: > 4 } when p.EndsWith("oes", StringComparison.Ordinal) || p.EndsWith("aes", StringComparison.Ordinal) => p[..^3] + "ao",
        { Length: > 4 } when p.EndsWith("ais", StringComparison.Ordinal) => p[..^2] + "l",
        { Length: > 4 } when p.EndsWith("eis", StringComparison.Ordinal) => p[..^2] + "l",
        { Length: > 4 } when p.EndsWith("res", StringComparison.Ordinal) || p.EndsWith("zes", StringComparison.Ordinal) => p[..^2],
        { Length: > 3 } when p.EndsWith('s') && !p.EndsWith("ss", StringComparison.Ordinal) => p[..^1],
        _ => p,
    };
}
