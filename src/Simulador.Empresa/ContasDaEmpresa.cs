using Simulador.Motor;

namespace Simulador.Empresa;

/// <summary>Tudo o que as páginas perguntam de uma empresa, feito uma vez só e apenas quando alguém pergunta.</summary>
public sealed class ContasDaEmpresa
{
    private readonly Lazy<ResultadoDaEmpresa> _resultado, _outro;
    private readonly Lazy<IReadOnlyList<ReajusteDeEmpate>> _empate;
    private readonly Lazy<Dictionary<(string Periodo, string Grupo), GrupoNoPeriodo>> _grupos, _repassados;
    private readonly Dictionary<string, IReadOnlyDictionary<string, decimal>> _precos = [];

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

    /// <summary>A conta do mês ou, com o grupo, só a dele.</summary>
    public IReadOnlyList<LinhaDeMemoria> Memoria(string periodo, string grupo = "") => grupo.Length == 0
        ? Mes(periodo).Memoria
        : CalculoDaEmpresa.ContaDoGrupo(Empresa.Grupos.First(g => g.Id == grupo), periodo, Empresa, Hipoteses, Tabelas);
}
