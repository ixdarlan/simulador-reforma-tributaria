using System.Collections.Concurrent;
using System.Globalization;
using Simulador.Motor;

namespace Simulador.Parametros;

/// <summary>Um parâmetro como aparece na tela Tabelas.</summary>
public sealed record ParametroListado(string Assunto, string Id, decimal Valor, string Unidade, DateOnly De, DateOnly Ate, Situacao Situacao, string Regra, IReadOnlyList<Fonte> Fontes);

/// <summary>As tabelas da lei, lidas dos arquivos de dados/parametros.</summary>
public sealed class TabelasEmbutidas : ITabelas
{
    private static readonly DateOnly Fim = new(2033, 12, 31);
    private static readonly NumberFormatInfo Br = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

    private readonly Dictionary<string, Fonte> _normas;
    private readonly Dictionary<string, List<(DateOnly De, DateOnly Ate, Parametro<decimal> Parametro)>> _series = [];
    private readonly List<ParametroListado> _todos = [];
    private readonly ArquivoDoIcms _icms;
    private readonly ArquivoDoSimples _simples;
    private readonly Dictionary<string, Classificacao> _classificacoes;
    private readonly List<ClassificacaoJson> _alcances;
    private readonly List<ClassificacaoJson> _comOpcoes;
    private readonly List<(AlcanceJson Alcance, DuvidaDoProduto Duvida)> _duvidas;
    private readonly List<SeletivoJson> _seletivo;
    private readonly List<(AlcanceJson Alcance, RegraDoPisCofins Regra)> _pisCofins;

    // A conta de uma empresa grande pergunta o mesmo código milhares de vezes, e fora da linha da janela também.
    private readonly ConcurrentDictionary<string, RegraDoPisCofins?> _regraDoCodigo = new(StringComparer.Ordinal);
    private readonly List<(ServicoJson Linha, RegraDoServico Regra)> _servicos;

    private TabelasEmbutidas(LeitorDeTabelas leitor)
    {
        Busca = new(this);
        _normas = leitor.Ler<ArquivoDeNormas>("normas.json").Normas.ToDictionary(n => n.Id, n => new Fonte(n.Norma, n.Url, n.LidoEm));
        var cenarios = leitor.Ler<ArquivoDeCenarios>("cenarios.json");
        _icms = leitor.Ler<ArquivoDoIcms>("icms.json");
        _simples = leitor.Ler<ArquivoDoSimples>("simples.json");
        _seletivo = leitor.Ler<ArquivoDoSeletivo>("seletivo.json").Produtos;
        Cenarios = cenarios.Cenarios;

        Acrescentar("CBS, IBS e transição", leitor.Ler<ArquivoDeParametros>("transicao.json").Parametros);
        Acrescentar("Cenários de 2029 a 2033", cenarios.Parametros);
        Acrescentar("ICMS", _icms.Parametros);
        Acrescentar("PIS e Cofins", leitor.Ler<ArquivoDeParametros>("federais.json").Parametros);
        _todos.AddRange(FaixasDoSimples());
        Acrescentar("Imposto Seletivo", _seletivo.SelectMany(s => s.Parametros));
        Acrescentar("IRPJ, CSLL e folha", leitor.Ler<ArquivoDeParametros>("encargos.json").Parametros);
        Acrescentar("Governo", leitor.Ler<ArquivoDeParametros>("regimes.json").Parametros);

        _alcances = leitor.Ler<ArquivoDeClassificacoes>("classificacao.json").Classificacoes;
        _classificacoes = _alcances.ToDictionary(c => c.Codigo, c => new Classificacao(
            c.Codigo, c.Descricao, Numero(c.ReducaoCbs), Numero(c.ReducaoIbs), c.Credito, c.TemConta, c.MotivoSemConta, c.Ressalva,
            [_normas["lc214"] with { Norma = c.Artigo }, _normas["baseOficial"]]));
        _comOpcoes = [.. _alcances.Where(c => c.Ncm.Concat(c.Nbs).Any(a => a.SoOpcao))];
        _duvidas = [.. from c in _alcances from a in c.Ncm where a.Ponto is not null select (a, new DuvidaDoProduto(c.Codigo, a.Ponto!))];
        _servicos = [.. leitor.Ler<ArquivoDeServicos>("servicos.json").Servicos.Select(s => (s, new RegraDoServico(
            Enum.Parse<ServicoSemIss>(s.Imposto, ignoreCase: true), s.Cumulativo, s.Telecomunicacao, s.Explicacao,
            Enum.Parse<Situacao>(s.Situacao, ignoreCase: true), [.. s.Fontes.Select(Norma)], s.Ponto)))];
        _pisCofins = [.. from r in leitor.Ler<ArquivoDoPisCofins>("pis-cofins.json").Regras
            let regra = new RegraDoPisCofins(r.Id, r.Nome, Enum.Parse<TratamentoDoPisCofins>(r.Tratamento, ignoreCase: true), r.Confirmar, r.Lei, [.. r.Fontes.Select(Norma)]) { Tipo = r.Tipo }
            from a in r.Ncm
            select (a, regra)];
        Vencimentos = [.. leitor.Ler<ArquivoDeVencimentos>("vencimentos.json").Vencimentos.Select(v =>
            new Vencimento(v.Imposto, DateOnly.ParseExact(v.Mes + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture), v.Dia))];
        Ncm = leitor.Ler<Dictionary<string, string>>("ncm.json");
        Nbs = leitor.Ler<Dictionary<string, string>>("nbs.json");
        Versao = _normas.Values.Max(n => n.LidoEm).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public string Versao { get; }

    /// <summary>Uma só para o programa inteiro: a lista dela demora a montar.</summary>
    public BuscaDeProdutos Busca { get; }

    public IReadOnlyList<Vencimento> Vencimentos { get; }

    public IReadOnlyList<Cenario> Cenarios { get; }
    public IReadOnlyList<string> Estados => _icms.Estados;
    public IReadOnlyList<ParametroListado> Todos => _todos;
    public IReadOnlyCollection<Classificacao> Classificacoes => _classificacoes.Values;
    public IReadOnlyDictionary<string, string> Ncm { get; }
    public IReadOnlyDictionary<string, string> Nbs { get; }

    /// <summary>As tabelas que vão dentro do programa.</summary>
    public static TabelasEmbutidas Carregar() => new(LeitorDeTabelas.DoPrograma);

    public static TabelasEmbutidas DePasta(string pasta) => new(new LeitorDeTabelas(nome => File.OpenRead(Path.Combine(pasta, nome))));

    public IReadOnlyList<Periodo> Periodos(DateOnly inicioDaCobranca)
    {
        static Periodo Ano(int ano) => new($"{ano}", $"{ano}", new(ano, 1, 1), new(ano, 12, 31), false);
        IEnumerable<Periodo> de2027 = inicioDaCobranca <= new DateOnly(2027, 1, 1)
            ? [Ano(2027)]
            :
            [
                new("2027-01", "jan–fev/2027", new(2027, 1, 1), inicioDaCobranca.AddDays(-1), true),
                new("2027-03", "mar–dez/2027", inicioDaCobranca, new(2027, 12, 31), false),
            ];
        return [Ano(2026) with { EhTeste = true }, .. de2027, .. Enumerable.Range(2028, 6).Select(Ano)];
    }

    public AliquotasDoPeriodo Aliquotas(Periodo periodo, Hipoteses hipoteses)
    {
        // O fim do período decide: com início em janeiro, 2027 inteiro usa a alíquota de março.
        var dia = periodo.Fim;
        var fator = Vigente("fatorIcmsIss", dia);
        if (dia.Year < 2029)
        {
            return new(Vigente("cbs", dia), Vigente("ibsEstado", dia), Vigente("ibsMunicipio", dia), fator);
        }

        var parte = Vigente("parteDoIbs", dia);
        var (cbs, ibs) = Cheias(hipoteses, dia);
        var estado = Vigente("rateioEstado", dia).Valor;
        var total = Vigente("rateioTotal", dia).Valor;
        var cheioDoEstado = decimal.Round(ibs.Valor * estado / total, 2, MidpointRounding.ToEven);
        Parametro<decimal> DoAno(string id, decimal cheio, string dono) => new(
            id,
            decimal.Round(cheio * parte.Valor / 100, 4, MidpointRounding.ToEven),
            ibs.Situacao,
            $"{ibs.Regra}. Parte do {dono}, {parte.Valor:0}% no ano",
            [.. ibs.Fontes, .. parte.Fontes]);
        return new(cbs, DoAno("ibsEstado", cheioDoEstado, "estado"), DoAno("ibsMunicipio", ibs.Valor - cheioDoEstado, "município"), fator);
    }

    public Parametro<decimal> Encargo(string nome, DateOnly dia) => Vigente($"encargos.{nome}", dia);

    public Parametro<decimal> RedutorDoGoverno(Periodo periodo) => Vigente("redutorDoGoverno", periodo.Fim);

    public Classificacao Classificacao(string codigo) =>
        _classificacoes.TryGetValue(codigo, out var c) ? c : throw new ArgumentException($"Classificação desconhecida: {codigo}.", nameof(codigo));

    public IReadOnlyList<Classificacao> ClassificacoesDoProduto(string ncmOuNbs) =>
        [.. Alcances(_alcances, ncmOuNbs).Select(x => _classificacoes[x.Classe.Codigo]).OrderByDescending(c => c.TemConta)];

    /// <summary>As classes que citam o código, cada uma com a linha que fala mais de perto dele.</summary>
    private IEnumerable<(ClassificacaoJson Classe, AlcanceJson Linha)> Alcances(List<ClassificacaoJson> classes, string codigo)
    {
        // NBS tem nove dígitos e começa com 1; NCM tem até oito.
        var servico = codigo.Length > 8 || (!Ncm.ContainsKey(codigo) && Nbs.ContainsKey(codigo));
        return
            from classe in classes
            let linha = (servico ? classe.Nbs : classe.Ncm).Where(a => a.Cobre(codigo)).MaxBy(a => a.Codigo.Length)
            where linha is not null
            select (classe, linha);
    }

    public DuvidaDoProduto? DuvidaDoProduto(string? ncm) => ncm is null ? null : _duvidas.Find(d => d.Alcance.EmDuvida(ncm)).Duvida;

    /// <summary>A lei dá uma resposta só para o NCM: no máximo uma regra, sem parte, opção ou ponto em dúvida.</summary>
    public bool SoUmaRegra(string ncm) => ClassificacoesDoProduto(ncm).Count <= 1 && !SoOpcao(ncm).Any() && DuvidaDoProduto(ncm) is null;

    /// <summary>O código é de uma lista de produtos ou serviços. Os demais dependem da operação.</summary>
    public bool ValeSoParaProdutos(string classificacao) => _alcances.Exists(c => c.Codigo == classificacao && c.Ncm.Count + c.Nbs.Count > 0);

    public ProdutoDoSeletivo? Seletivo(string? ncm, string? categoria, Periodo periodo)
    {
        var produto = categoria is not null
            ? _seletivo.FirstOrDefault(s => s.Id == categoria)
            : SeletivosDoProduto(ncm).Find(s => !s.Especial);
        return produto is null ? null : ParaMotor(produto, periodo.Fim);
    }

    /// <summary>Todos os que a NCM pode ser: o vinho comum e o do Porto têm o mesmo código.</summary>
    public IReadOnlyList<ProdutoDoSeletivo> OpcoesDoSeletivo(string ncm) => [.. SeletivosDoProduto(ncm).Select(s => ParaMotor(s, new(2027, 12, 31)))];

    public RegraDoServico? RegraDoServico(string? nbs) => Servico(nbs).Regra;

    public (decimal Icms, decimal Fcp) IcmsDoServico(string? nbs, string origem, string destino) =>
        (origem == destino ? null : Servico(nbs).Linha?.EntreEstados) switch
        {
            "interestadual" => (IcmsInterestadual(origem, destino, importado: false), 0),
            "aereo" => (Vigente("interestadual.aereo", Fim).Valor, 0),
            "origem" => (IcmsInterno(origem).Valor, Fcp(origem).Valor),
            _ => (IcmsInterno(destino).Valor, Fcp(destino).Valor),
        };

    public Parametro<decimal> IcmsInterno(string uf) => Vigente($"icms.{uf}", Fim);

    public Parametro<decimal> Fcp(string uf) => _series.ContainsKey($"fcp.{uf}")
        ? Vigente($"fcp.{uf}", Fim)
        : new($"fcp.{uf}", 0, Situacao.Informado, "Sem fundo na tabela usada", IcmsInterno(uf).Fontes);

    public decimal IcmsInterestadual(string origem, string destino, bool importado)
    {
        var qual = importado ? "importado"
            : _icms.OrigemCom7.Contains(origem) && !_icms.DestinoSem7.Contains(destino) ? "reduzida"
            : "geral";
        return Vigente($"interestadual.{qual}", Fim).Valor;
    }

    // Vale o código mais longo: 1902.1 (massa comum) vence 19.02.
    public RegraDoPisCofins? RegraDoPisCofins(string? ncm) =>
        ncm is null ? null : _regraDoCodigo.GetOrAdd(ncm, n => _pisCofins.Where(x => x.Alcance.Cobre(n)).OrderByDescending(x => x.Alcance.Codigo.Length).Select(x => x.Regra).FirstOrDefault());

    public RegraDoPisCofins? RegraDoPisCofinsPorId(string id) => _pisCofins.Find(x => x.Regra.Id == id).Regra;

    public (Parametro<decimal> Pis, Parametro<decimal> Cofins) PisCofinsMonofasico(string tipo, bool menor)
    {
        var serie = $"mono.{tipo}{(menor ? "Menor" : "")}";
        return (Vigente($"pis.{serie}", new(2026, 12, 31)), Vigente($"cofins.{serie}", new(2026, 12, 31)));
    }

    public (Parametro<decimal> Pis, Parametro<decimal> Cofins) PisCofinsDaBebidaDoSimples() =>
        (Vigente("pis.creditoBebidaDoSimples", new(2026, 12, 31)), Vigente("cofins.creditoBebidaDoSimples", new(2026, 12, 31)));

    public Parametro<decimal> Pis(RegimeVendedor regime, PisCofinsHoje modo) => Federal("pis", regime, modo);

    public Parametro<decimal> Cofins(RegimeVendedor regime, PisCofinsHoje modo) => Federal("cofins", regime, modo);

    public TabelaDoSimples Simples(AnexoSimples anexo, Periodo periodo)
    {
        var dia = periodo.Fim;
        var p = _simples.Periodos.Single(x => x.De <= dia && dia <= x.Ate);
        var teto = _simples.TetoDoIss.SingleOrDefault(x => x.De <= dia && dia <= x.Ate);
        var acima = anexo switch { AnexoSimples.III => teto?.III, AnexoSimples.IV => teto?.IV, _ => null };
        var mercadoria = anexo is AnexoSimples.I or AnexoSimples.II;
        var parteDoIbs = dia.Year >= 2029 ? Vigente("parteDoIbs", dia).Valor : 0;
        var nome = anexo.ToString();
        var faixas = p.Faixas[nome].Select((f, i) => new FaixaDoSimples(
            Numero(_simples.Limites[i]), Numero(f.Nominal), Numero(f.Deduzir), Repartir(p.Reparticao[nome][i], mercadoria, parteDoIbs)));
        return new([.. faixas], acima is null ? null : Numero(teto!.Teto), acima is null ? null : Repartir(acima, mercadoria, 0), [.. p.Fontes.Select(Norma)]);
    }

    public Fonte Norma(string id) => _normas.TryGetValue(id, out var fonte) ? fonte : throw new KeyNotFoundException($"Norma desconhecida: {id}.");

    internal static decimal Numero(string texto) => decimal.Parse(texto, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

    /// <summary>De "cbs.2027-03" para "cbs".</summary>
    internal static string Serie(string id) => id[..id.LastIndexOf('.')];

    internal IEnumerable<string> PrefixosComRegra(bool servico) => servico
        ? _alcances.SelectMany(c => c.Nbs).Concat(_servicos.SelectMany(s => s.Linha.Nbs)).SelectMany(Codigos)
        : _alcances.SelectMany(c => c.Ncm).SelectMany(Codigos).Concat(_seletivo.SelectMany(s => s.Ncm.Concat(s.Exceto ?? [])));

    /// <summary>O que a lei trata de outro jeito dentro do código: um produto com nome próprio ou o mesmo produto com uma condição.</summary>
    internal IEnumerable<(Classificacao Classificacao, string? Nome, string? Condicao)> Partes(string codigo) =>
        from x in Alcances(_comOpcoes, codigo)
        where x.Linha.EhParte
        select (_classificacoes[x.Classe.Codigo], x.Linha.Nome, x.Linha.Condicao);

    /// <summary>As classes que podem valer para o código, mas não para tudo o que cabe nele.</summary>
    internal IEnumerable<string> SoOpcao(string codigo) => Alcances(_comOpcoes, codigo).Where(x => x.Linha.SoOpcao).Select(x => x.Classe.Codigo);

    private static IEnumerable<string> Codigos(AlcanceJson a) => [a.Codigo, .. a.Exceto ?? []];

    // De 2029 em diante a lei dá ICMS (ou ISS) e IBS somados, e a parte do IBS cresce a cada ano.
    private static Dictionary<Tributo, decimal> Repartir(Dictionary<string, string> texto, bool mercadoria, decimal parteDoIbs)
    {
        var partes = new Dictionary<Tributo, decimal>();
        foreach (var (nome, valor) in texto)
        {
            if (nome != "icmsOuIssComIbs")
            {
                partes[Enum.Parse<Tributo>(nome, ignoreCase: true)] = Numero(valor);
                continue;
            }
            var ibs = Numero(valor) * parteDoIbs / 100;
            if (parteDoIbs < 100)
            {
                partes[mercadoria ? Tributo.Icms : Tributo.Iss] = Numero(valor) - ibs;
            }
            partes[Tributo.IbsDoDas] = ibs;
        }
        return partes;
    }

    private (Parametro<decimal> Cbs, Parametro<decimal> Ibs) Cheias(Hipoteses h, DateOnly dia)
    {
        if (h.Cenario != "personalizado")
        {
            return (Vigente($"cenario.{h.Cenario}.cbs", dia), Vigente($"cenario.{h.Cenario}.ibs", dia));
        }
        Parametro<decimal> Digitado(string id, decimal? valor) => new(id, valor ?? 0, Situacao.Projecao, "Projeção informada por você", [Norma("usuario")]);
        return (Digitado("cbs.personalizada", h.CbsPersonalizada), Digitado("ibs.personalizado", h.IbsPersonalizado));
    }

    private Parametro<decimal> Federal(string tributo, RegimeVendedor regime, PisCofinsHoje modo)
    {
        var nome = regime == RegimeVendedor.LucroReal ? "real" : "presumido";
        var serie = modo switch
        {
            PisCofinsHoje.Zero => "zero",
            PisCofinsHoje.ZeroComCorte => nome + "Corte",
            PisCofinsHoje.Cumulativo => "cumulativo",
            _ => nome,
        };
        return Vigente($"{tributo}.{serie}", new(2026, 12, 31));
    }

    private (ServicoJson? Linha, RegraDoServico? Regra) Servico(string? nbs) =>
        nbs is null ? default : _servicos.FirstOrDefault(s => s.Linha.Nbs.Any(a => a.Cobre(nbs)));

    // Entre as regras comuns vale a de código mais longo. As especiais, como a do vinho do Porto, somam como opção.
    private List<SeletivoJson> SeletivosDoProduto(string? ncm)
    {
        if (ncm is null)
        {
            return [];
        }
        int Alcance(SeletivoJson s) => s.Ncm.Where(n => ncm.StartsWith(n, StringComparison.Ordinal)).Select(n => n.Length).DefaultIfEmpty(0).Max();
        var achados = _seletivo.Where(s => Alcance(s) > 0 && new AlcanceJson("", s.Exceto).Cobre(ncm)).ToList();
        var comum = achados.Where(s => !s.Especial).MaxBy(Alcance);
        return [.. comum is null ? [] : new[] { comum }, .. achados.Where(s => s.Especial)];
    }

    private ProdutoDoSeletivo ParaMotor(SeletivoJson s, DateOnly dia) =>
        new(s.Id, s.Nome, s.MotivoSemConta is null ? Vigente($"seletivo.{s.Id}", dia) : null, s.MotivoSemConta);

    private Parametro<decimal> Vigente(string serie, DateOnly dia)
    {
        if (!_series.TryGetValue(serie, out var valores))
        {
            throw new KeyNotFoundException($"Parâmetro desconhecido: {serie}.");
        }
        foreach (var (de, ate, parametro) in valores)
        {
            if (de <= dia && dia <= ate)
            {
                return parametro;
            }
        }
        throw new KeyNotFoundException($"{serie}: sem valor em {dia:yyyy-MM-dd}.");
    }

    // Só para mostrar: a conta lê o arquivo do Simples direto. Faixa que não muda de um período para o outro entra uma vez.
    private IEnumerable<ParametroListado> FaixasDoSimples()
    {
        static string Reais(decimal valor) => "R$ " + valor.ToString("#,##0.00", Br);
        foreach (var anexo in _simples.Periodos[0].Faixas.Keys)
        {
            for (var i = 0; i < _simples.Limites.Count; i++)
            {
                var ate = Numero(_simples.Limites[i]);
                var receita = i == 0 ? $"até {Reais(ate)}" : $"de {Reais(Numero(_simples.Limites[i - 1]) + 0.01m)} a {Reais(ate)}";
                ParametroListado? faixa = null;
                foreach (var p in _simples.Periodos)
                {
                    var (nominal, deduzir) = (Numero(p.Faixas[anexo][i].Nominal), Numero(p.Faixas[anexo][i].Deduzir));
                    var regra = $"Receita de 12 meses {receita}{(deduzir > 0 ? $". Deduz {Reais(deduzir)}" : "")}";
                    var fontes = p.Fontes.Select(Norma);
                    if (faixa is not null && (faixa.Valor, faixa.Regra) == (nominal, regra))
                    {
                        faixa = faixa with { Ate = p.Ate, Fontes = [.. faixa.Fontes.Union(fontes)] };
                        continue;
                    }
                    if (faixa is not null)
                    {
                        yield return faixa;
                    }
                    faixa = new("Simples Nacional", $"simples.{anexo}.{i + 1}.{p.De.Year}", nominal, Operando.Porcentagem, p.De, p.Ate, Enum.Parse<Situacao>(p.Situacao, ignoreCase: true), regra, [.. fontes]);
                }
                yield return faixa!;
            }
        }
    }

    private void Acrescentar(string assunto, IEnumerable<ParametroJson> parametros)
    {
        foreach (var p in parametros)
        {
            var parametro = new Parametro<decimal>(p.Id, Numero(p.Valor), Enum.Parse<Situacao>(p.Situacao, ignoreCase: true), p.Regra, [.. p.Fontes.Select(Norma)]);
            if (!_series.TryGetValue(Serie(p.Id), out var serie))
            {
                _series[Serie(p.Id)] = serie = [];
            }
            serie.Add((p.De, p.Ate, parametro));
            _todos.Add(new(assunto, p.Id, parametro.Valor, p.Unidade, p.De, p.Ate, parametro.Situacao, p.Regra, parametro.Fontes));
        }
    }
}
