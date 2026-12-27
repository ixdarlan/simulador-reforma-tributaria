using Simulador.Motor;

namespace Simulador.Empresa;

/// <summary>Tudo o que as páginas perguntam de uma empresa, feito uma vez só e apenas quando alguém pergunta.</summary>
public sealed class ContasDaEmpresa
{
    private readonly Lazy<ResultadoDaEmpresa> _resultado, _outro;
    private readonly Lazy<IReadOnlyList<ReajusteDeEmpate>> _empate;
    private readonly Lazy<Dictionary<(string Periodo, string Grupo), GrupoNoPeriodo>> _grupos, _repassados;
    private readonly Dictionary<string, IReadOnlyDictionary<string, decimal>> _precos = [];
    private readonly Dictionary<string, IReadOnlyList<BemNoPeriodo>?> _bens = [];
    private readonly Dictionary<string, ContaDoContrato?> _contratos = [];

    public ContasDaEmpresa(DadosDaEmpresa empresa, Hipoteses hipoteses, ITabelas tabelas)
    {
        (Empresa, Hipoteses, Tabelas) = (empresa, hipoteses, tabelas);
        var oOutro = hipoteses with { Preco = Segura ? HipoteseDePreco.RepassarTudo : HipoteseDePreco.SegurarPreco };
        _resultado = new(() => CalculoDaEmpresa.Calcular(empresa, hipoteses, tabelas));
        _outro = new(() => CalculoDaEmpresa.Calcular(empresa, oOutro, tabelas));
        _empate = new(() => Reajuste.Empate(empresa, Repassando, hipoteses));
        _grupos = new(() => Resultado.Grupos.ToDictionary(g => (g.Periodo, g.Grupo)));
        _repassados = new(() => Repassando.Grupos.ToDictionary(g => (g.Periodo, g.Grupo)));
    }

    /// <summary>Faz já a conta que toda página pede. Pode ser chamada fora da linha da janela: a empresa não muda depois de criada.</summary>
    public void Adiantar()
    {
        _ = _resultado.Value;
        _ = _outro.Value;
    }

    public DadosDaEmpresa Empresa { get; }

    public Hipoteses Hipoteses { get; }

    public ITabelas Tabelas { get; }

    public bool Segura => Hipoteses.Preco == HipoteseDePreco.SegurarPreco;

    public ResultadoDaEmpresa Resultado => _resultado.Value;

    /// <summary>A mesma empresa com o preço subindo ou descendo com o imposto.</summary>
    public ResultadoDaEmpresa Repassando => Segura ? _outro.Value : Resultado;

    /// <summary>A mesma empresa com o preço de hoje.</summary>
    public ResultadoDaEmpresa Segurando => Segura ? Resultado : _outro.Value;

    public IReadOnlyList<ReajusteDeEmpate> Empate => _empate.Value;

    public MesDaEmpresa Hoje => Resultado.Hoje;

    public MesDaEmpresa Mes(string periodo) => periodo == CalculoHoje.Id ? Hoje : Resultado.Periodos.First(m => m.Periodo == periodo);

    public Periodo? Periodo(string id) => Tabelas.Periodos(Hipoteses.InicioDaCobranca).FirstOrDefault(p => p.Id == id);

    /// <summary>Os que entraram na conta.</summary>
    public IEnumerable<Grupo> Grupos(params Area[] areas) => Empresa.Grupos.Where(g => areas.Contains(g.Area) && _grupos.Value.ContainsKey((CalculoHoje.Id, g.Id)));

    public GrupoNoPeriodo Grupo(string id, string periodo) => _grupos.Value[(periodo, id)];

    public GrupoNoPeriodo GrupoRepassando(string id, string periodo) => _repassados.Value[(periodo, id)];

    /// <summary>O preço de cada produto que deixa sobrar dele o mesmo que hoje.</summary>
    public IReadOnlyDictionary<string, decimal> PrecosQueMantemASobra(string periodo)
    {
        if (!_precos.TryGetValue(periodo, out var precos))
        {
            _precos[periodo] = precos = Reajuste.PrecosQueMantemASobra(Empresa, Repassando, periodo, Hipoteses, Tabelas);
        }
        return precos;
    }

    /// <summary>Os bens com valor, na ordem em que estão na empresa.</summary>
    public IEnumerable<Grupo> Bens => Empresa.Grupos.Where(g => g.Area == Area.Bens && g.Operacao.ValorDaOperacao != 0);

    /// <summary>Hoje e cada período. Nulo quando o programa não calcula este bem.</summary>
    public IReadOnlyList<BemNoPeriodo>? Bem(string id) => Uma(_bens, id, g => BensDoAtivo.Calcular(g, Empresa, Hipoteses, Tabelas));

    /// <summary>Nulo quando o programa não calcula este contrato.</summary>
    public ContaDoContrato? Contrato(string id) => Uma(_contratos, id, g => ContaDoContrato.Calcular(g, Empresa, Hipoteses, Tabelas));

    /// <param name="dona">O id do contrato, com o sufixo de <see cref="PaginasDaEmpresa.Repassando"/> ou <see cref="PaginasDaEmpresa.Travado"/>, ou só ele.</param>
    public IReadOnlyList<LinhaDeMemoria> MemoriaDoContrato(string periodo, string dona)
    {
        var partes = dona.Split('#');
        var k = Contrato(partes[0])!;
        return partes.Length == 1 ? k.MemoriaDoTotal() : k.MemoriaDoMes(periodo, PaginasDaEmpresa.Travado(partes[0]) == dona);
    }

    public string? MotivoSemConta(Grupo g) => Comparador.MotivoSemConta(CalculoDaEmpresa.ParaAConta(g, Empresa, Tabelas).Operacao, Hipoteses, Tabelas);

    /// <summary>A conta do mês ou, com o grupo, só a dele.</summary>
    public IReadOnlyList<LinhaDeMemoria> Memoria(string periodo, string grupo = "")
    {
        if (grupo.Length == 0)
        {
            return Mes(periodo).Memoria;
        }
        var g = Empresa.Grupos.First(x => x.Id == grupo);
        return g.Area == Area.Bens ? Bem(grupo)!.First(b => b.Periodo == periodo).Memoria : CalculoDaEmpresa.ContaDoGrupo(g, periodo, Empresa, Hipoteses, Tabelas);
    }

    private T? Uma<T>(Dictionary<string, T?> feitas, string id, Func<Grupo, T> como)
        where T : class
    {
        if (!feitas.TryGetValue(id, out var conta))
        {
            var g = Empresa.Grupos.First(x => x.Id == id);
            feitas[id] = conta = MotivoSemConta(g) is null ? como(g) : null;
        }
        return conta;
    }
}
