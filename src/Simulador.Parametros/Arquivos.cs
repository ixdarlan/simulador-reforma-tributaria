using System.Text.Json;

namespace Simulador.Parametros;

// O formato dos arquivos de dados/parametros. Número é sempre texto, com ponto decimal.
internal sealed record ArquivoDeNormas(List<NormaJson> Normas);

internal sealed record NormaJson(string Id, string Norma, string Url, DateOnly LidoEm);

internal sealed record ParametroJson(string Id, string Valor, string Unidade, DateOnly De, DateOnly Ate, string Situacao, string Regra, List<string> Fontes);

internal sealed record ArquivoDeVencimentos(string Fonte, List<VencimentoJson> Vencimentos);

internal sealed record VencimentoJson(string Imposto, string Mes, DateOnly Dia);

internal sealed record ArquivoDeParametros(List<ParametroJson> Parametros);

internal sealed record ArquivoDeCenarios(List<Cenario> Cenarios, List<ParametroJson> Parametros);

internal sealed record ArquivoDoIcms(List<string> Estados, List<string> OrigemCom7, List<string> DestinoSem7, List<ParametroJson> Parametros);

internal sealed record ArquivoDoSeletivo(List<SeletivoJson> Produtos);

internal sealed record ArquivoDoPisCofins(List<RegraDoPisCofinsJson> Regras);

internal sealed record RegraDoPisCofinsJson(string Id, string Nome, string Lei, string Tratamento, bool Confirmar, List<string> Fontes, List<AlcanceJson> Ncm, string? Tipo = null);

internal sealed record SeletivoJson(string Id, string Nome, List<string> Ncm, List<string>? Exceto, bool Especial, string? MotivoSemConta, List<ParametroJson> Parametros);

internal sealed record ArquivoDeClassificacoes(string Versao, List<ClassificacaoJson> Classificacoes);

internal sealed record ClassificacaoJson(string Codigo, string Descricao, string Artigo, string ReducaoCbs, string ReducaoIbs, bool Credito,
    bool TemConta, string? MotivoSemConta, string? Ressalva, List<AlcanceJson> Ncm, List<AlcanceJson> Nbs);

/// <summary>
/// Às vezes a lei só dá a regra a uma parte do que cabe no código. Quando a parte tem nome, ele vem em Nome ("Pão francês");
/// quando é um jeito do mesmo produto, em Condicao ("sem sal nem outro ingrediente").
/// O ponto, quando não dá para ter certeza da regra. Com ForaDaBase, a dúvida é só no que a base oficial tira e a lei não.
/// Com Opcao, a regra pode valer para o código, mas não é a que vem escolhida.
/// </summary>
internal sealed record AlcanceJson(string Codigo, List<string>? Exceto, string? Nome = null, string? Condicao = null, string? Ponto = null, List<string>? ForaDaBase = null,
    bool Opcao = false)
{
    public bool EhParte => Nome is not null || Condicao is not null;

    public bool SoOpcao => Opcao || EhParte;

    public bool Cobre(string produto) => produto.StartsWith(Codigo, StringComparison.Ordinal) && !Contem(Exceto, produto);

    public bool EmDuvida(string produto) => Cobre(produto) && (ForaDaBase is null || Contem(ForaDaBase, produto));

    private static bool Contem(List<string>? prefixos, string produto) => prefixos?.Any(p => produto.StartsWith(p, StringComparison.Ordinal)) == true;
}

internal sealed record ArquivoDeServicos(List<ServicoJson> Servicos);

/// <summary>EntreEstados diz de onde sai o ICMS de um estado para outro: "interestadual", "aereo" ou "origem". Sem ele, vale o do destino.</summary>
internal sealed record ServicoJson(string Id, List<AlcanceJson> Nbs, string Imposto, string? EntreEstados, bool Cumulativo, bool Telecomunicacao,
    string Situacao, string Explicacao, List<string> Fontes, string? Ponto);

internal sealed record ArquivoDoSimples(List<string> Limites, List<PeriodoDoSimplesJson> Periodos, List<TetoJson> TetoDoIss);

internal sealed record PeriodoDoSimplesJson(string Id, DateOnly De, DateOnly Ate, string Situacao, List<string> Fontes,
    Dictionary<string, List<FaixaJson>> Faixas, Dictionary<string, List<Dictionary<string, string>>> Reparticao);

internal sealed record FaixaJson(string Nominal, string Deduzir);

internal sealed record TetoJson(DateOnly De, DateOnly Ate, string Teto, Dictionary<string, string> III, Dictionary<string, string> IV);

internal sealed record ArquivoDePontos(List<PontoDaLei> Pontos);

/// <summary>Um ponto que a lei ainda não resolveu. O que se sabe de cada um, com as fontes, está em docs/pontos-em-aberto.md.</summary>
public sealed record PontoDaLei(string Codigo, string Duvida, string EnquantoIsso, string Decide)
{
    public override string ToString() => $"{Codigo}. {Duvida}";

    /// <summary>Todos, na ordem do documento.</summary>
    public static IReadOnlyList<PontoDaLei> Todos { get; } = LeitorDeTabelas.DoPrograma.Ler<ArquivoDePontos>("pontos.json").Pontos;
}

/// <summary>O que ajuda a achar um produto. Não muda regra nenhuma.</summary>
internal sealed record ArquivoDeAtalhos(List<AtalhoJson> Atalhos, List<SinonimoJson> Sinonimos);

/// <summary>
/// As chaves abrem o atalho; os extras e as palavras do nome só ajudam a escolher entre vários: "aluguel de carro" abre com "aluguel", não com "carro".
/// A classificação vem quando o atalho leva à parte do código que tem regra própria.
/// </summary>
internal sealed record AtalhoJson(List<string> Chaves, List<string>? Extras, string Codigo, string Nome, string? Classificacao);

/// <summary>A palavra do dia a dia e como a tabela oficial diz o mesmo.</summary>
internal sealed record SinonimoJson(string Palavra, string Oficial);

/// <summary>Um conjunto de alíquotas possível para 2029 a 2033.</summary>
public sealed record Cenario(string Id, string Nome, string Descricao);

/// <summary>Lê um arquivo de tabela, da pasta ou de dentro do programa.</summary>
internal sealed class LeitorDeTabelas(Func<string, Stream> abrir)
{
    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict,
    };

    /// <summary>As tabelas que vão dentro do programa.</summary>
    public static LeitorDeTabelas DoPrograma { get; } = new(nome =>
        typeof(LeitorDeTabelas).Assembly.GetManifestResourceStream($"dados/{nome}")
        ?? throw new FileNotFoundException($"Tabela que falta no programa: {nome}."));

    public T Ler<T>(string arquivo)
    {
        using var fluxo = abrir(arquivo);
        return JsonSerializer.Deserialize<T>(fluxo, Opcoes) ?? throw new InvalidDataException($"{arquivo} está vazio.");
    }
}
