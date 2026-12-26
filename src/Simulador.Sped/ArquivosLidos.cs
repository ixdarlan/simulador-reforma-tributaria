namespace Simulador.Sped;

/// <summary>Os arquivos de uma empresa, juntos. Não guarda os arquivos: só o que foi lido deles.</summary>
public sealed record ArquivosLidos
{
    /// <summary>Os oito primeiros são da empresa; o resto é da filial.</summary>
    private const int Raiz = 8;

    public Ecd? Ecd { get; init; }
    public IReadOnlyList<EfdContribuicoes> Contribuicoes { get; init; } = [];
    public IReadOnlyList<EfdIcmsIpi> IcmsIpi { get; init; } = [];

    public int Quantos => (Ecd is null ? 0 : 1) + Contribuicoes.Count + IcmsIpi.Count;

    public bool Vazio => Quantos == 0;

    /// <summary>O da contabilidade. Sem ela, o da matriz, se algum for.</summary>
    public string Cnpj => Ecd?.Cnpj ?? Contribuicoes.Select(c => c.Cnpj).FirstOrDefault() ?? IcmsIpi.Select(i => i.Cnpj).Order(StringComparer.Ordinal).FirstOrDefault() ?? "";

    public ArquivosLidos Com(Ecd ecd) => Conferir(ecd.Cnpj) with { Ecd = ecd };

    /// <summary>Do mesmo mês fica um só: a retificadora, ou o último.</summary>
    public ArquivosLidos Com(EfdContribuicoes efd) =>
        Conferir(efd.Cnpj) with { Contribuicoes = Juntar(Contribuicoes, efd, e => (e.Cnpj, e.Inicio), e => e.Retificadora) };

    /// <summary>Uma para cada filial e mês.</summary>
    public ArquivosLidos Com(EfdIcmsIpi efd) =>
        Conferir(efd.Cnpj) with { IcmsIpi = Juntar(IcmsIpi, efd, e => (e.Cnpj, e.Inicio), e => e.Retificadora) };

    public static bool MesmaEmpresa(string um, string outro) =>
        um.Length >= Raiz && outro.Length >= Raiz ? string.Equals(um[..Raiz], outro[..Raiz], StringComparison.OrdinalIgnoreCase) : um == outro;

    private ArquivosLidos Conferir(string cnpj) => Vazio || MesmaEmpresa(cnpj, Cnpj) ? this
        : throw new ErroDoSped("Este arquivo é de outra empresa: o CNPJ é outro. Para importar a outra, cancele e comece por ela.");

    private static IReadOnlyList<T> Juntar<T>(IReadOnlyList<T> antes, T novo, Func<T, (string, DateOnly)> chave, Func<T, bool> retifica)
    {
        var igual = antes.FirstOrDefault(a => chave(a) == chave(novo));
        return igual is not null && retifica(igual) && !retifica(novo) ? antes
            : [.. antes.Where(a => chave(a) != chave(novo)).Append(novo).OrderBy(a => chave(a).Item2).ThenBy(a => chave(a).Item1, StringComparer.Ordinal)];
    }
}
