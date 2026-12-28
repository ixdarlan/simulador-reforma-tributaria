namespace Simulador.Motor;

public sealed record Fonte(string Norma, string Url, DateOnly LidoEm)
{
    public override string ToString() => Norma;
}

public sealed record Parametro<T>(string Id, T Valor, Situacao Situacao, string Regra, IReadOnlyList<Fonte> Fontes);

public sealed record Periodo(string Id, string Rotulo, DateOnly Inicio, DateOnly Fim, bool EhTeste);

/// <summary>O fator vem em porcentagem: 100, 90 … 0.</summary>
public sealed record AliquotasDoPeriodo(
    Parametro<decimal> Cbs,
    Parametro<decimal> IbsEstado,
    Parametro<decimal> IbsMunicipio,
    Parametro<decimal> FatorIcmsIss);

public sealed record Classificacao(
    string Codigo,
    string Descricao,
    decimal ReducaoCbs,
    decimal ReducaoIbs,
    bool DaCreditoAoComprador,
    bool TemConta,
    string? MotivoSemConta,
    string? Ressalva,
    IReadOnlyList<Fonte> Fontes)
{
    public override string ToString() => Descricao;
}

/// <summary>Produto do Imposto Seletivo. Sem alíquota quando a conta dele não está no programa.</summary>
public sealed record ProdutoDoSeletivo(string Id, string Nome, Parametro<decimal>? Aliquota, string? MotivoSemConta);

/// <summary>Um produto que a lei põe numa classificação, e a base oficial não aceita nela.</summary>
public sealed record DuvidaDoProduto(string Classificacao, string Ponto);

/// <summary>Um serviço que hoje não paga ISS, e o que muda na conta por isso. O ponto é o código do que está em aberto.</summary>
public sealed record RegraDoServico(
    ServicoSemIss SemIss,
    bool Cumulativo,
    bool Telecomunicacao,
    string Explicacao,
    Situacao Situacao,
    IReadOnlyList<Fonte> Fontes,
    string? Ponto)
{
    /// <summary>
    /// O regime de PIS e Cofins depois de trocar o imposto. Telecomunicação paga ICMS e é cumulativa; sem ICMS, vale o normal.
    /// A alíquota zero e a informada são escolha de quem usa, e ficam.
    /// </summary>
    public PisCofinsHoje PisCofins(ServicoSemIss? imposto, PisCofinsHoje atual) =>
        !Telecomunicacao || atual is not (PisCofinsHoje.Normal or PisCofinsHoje.Cumulativo) ? atual
        : imposto == ServicoSemIss.Icms ? PisCofinsHoje.Cumulativo
        : PisCofinsHoje.Normal;
}

/// <summary>O que a lei faz hoje com o PIS e a Cofins do produto. Em Escolher, o código sozinho não responde.</summary>
public enum TratamentoDoPisCofins { Zero, ZeroComCorte, Escolher, Monofasico }

/// <param name="Confirmar">A lei cobre só parte do código: quem vende precisa dizer que é o produto dela.</param>
public sealed record RegraDoPisCofins(string Id, string Nome, TratamentoDoPisCofins Tratamento, bool Confirmar, string Lei, IReadOnlyList<Fonte> Fontes)
{
    /// <summary>Só nos monofásicos: perfumaria, remedios, autopecas, pneus ou bebidasFrias. A empresa responde o papel dela por tipo.</summary>
    public string? Tipo { get; init; }
}

public sealed record FaixaDoSimples(decimal Ate, decimal Nominal, decimal Deduzir, IReadOnlyDictionary<Tributo, decimal> Reparticao);

public sealed record TabelaDoSimples(
    IReadOnlyList<FaixaDoSimples> Faixas,
    decimal? TetoDoIss,
    IReadOnlyDictionary<Tributo, decimal>? AcimaDoTeto,
    IReadOnlyList<Fonte> Fontes);

/// <summary>Tudo o que vem da lei. O motor não tem alíquota escrita dentro dele.</summary>
public interface ITabelas
{
    /// <summary>O dia da última leitura das normas, como "2026-12-24".</summary>
    string Versao { get; }
    IReadOnlyList<Periodo> Periodos(DateOnly inicioDaCobranca);
    AliquotasDoPeriodo Aliquotas(Periodo periodo, Hipoteses hipoteses);
    Parametro<decimal> RedutorDoGoverno(Periodo periodo);

    /// <summary>Alíquotas, presunções e limites de IRPJ, CSLL e contribuição sobre a folha, vigentes no dia.</summary>
    Parametro<decimal> Encargo(string nome, DateOnly dia);
    Classificacao Classificacao(string codigo);
    IReadOnlyList<Classificacao> ClassificacoesDoProduto(string ncmOuNbs);

    /// <summary>Nulo quando a lei e a base oficial dizem o mesmo.</summary>
    DuvidaDoProduto? DuvidaDoProduto(string? ncm);

    /// <summary>Nulo quando o produto não paga Seletivo.</summary>
    ProdutoDoSeletivo? Seletivo(string? ncm, string? categoria, Periodo periodo);

    /// <summary>Nulo quando vale a regra comum: serviço paga ISS.</summary>
    RegraDoServico? RegraDoServico(string? nbs);

    /// <summary>O ICMS e o FCP a sugerir para um serviço. De um estado para outro, cada um tem a sua regra.</summary>
    (decimal Icms, decimal Fcp) IcmsDoServico(string? nbs, string origem, string destino);
    Parametro<decimal> IcmsInterno(string uf);
    Parametro<decimal> Fcp(string uf);
    decimal IcmsInterestadual(string origem, string destino, bool importado);
    /// <summary>Nulo quando o NCM não está em nenhuma lista de PIS e Cofins: vale a alíquota comum.</summary>
    RegraDoPisCofins? RegraDoPisCofins(string? ncm);

    RegraDoPisCofins? RegraDoPisCofinsPorId(string id);

    /// <summary>A alíquota de quem paga o monofásico. A menor é a de autopeça para fabricante e a de bebida para varejista ou consumidor.</summary>
    (Parametro<decimal> Pis, Parametro<decimal> Cofins) PisCofinsMonofasico(string tipo, bool menor);
    /// <summary>O crédito de quem é atacadista ou fabricante e compra bebida fria de fornecedor do Simples.</summary>
    (Parametro<decimal> Pis, Parametro<decimal> Cofins) PisCofinsDaBebidaDoSimples();
    Parametro<decimal> Pis(RegimeVendedor regime, PisCofinsHoje modo);
    Parametro<decimal> Cofins(RegimeVendedor regime, PisCofinsHoje modo);
    TabelaDoSimples Simples(AnexoSimples anexo, Periodo periodo);

    /// <summary>Uma norma pelo apelido, como "lc87". É a fonte das linhas de memória.</summary>
    Fonte Norma(string id);

    /// <summary>Os dias já marcados para pagar CBS e IBS. Dos outros meses, só a regra existe.</summary>
    IReadOnlyList<Vencimento> Vencimentos { get; }
}

/// <param name="Imposto">"cbs" ou "ibs".</param>
/// <param name="Mes">O primeiro dia do mês da venda.</param>
public sealed record Vencimento(string Imposto, DateOnly Mes, DateOnly Dia);
