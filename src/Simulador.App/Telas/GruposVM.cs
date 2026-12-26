using System.Collections.ObjectModel;
using Simulador.App.Base;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>Uma linha da lista de produtos ou de compras. O objeto continua o mesmo quando o grupo muda, e a escolha não se perde.</summary>
public sealed class GrupoVM(Grupo grupo) : Observavel
{
    private Grupo _grupo = grupo;

    public Grupo Grupo
    {
        get => _grupo;
        internal set
        {
            if (!ReferenceEquals(value, _grupo))
            {
                _grupo = value;
                Avisar();
            }
        }
    }

    public string Nome => Grupo.Nome.Trim() is { Length: > 0 } nome ? nome : "Sem nome";

    public string Valor => FormatoBr.Numero(Grupo.Operacao.ValorDaOperacao);

    /// <summary>É o que o leitor de tela diz da linha.</summary>
    public string Leitura => $"{Nome}, {Valor} por mês";

    public override string ToString() => Leitura;
}

/// <summary>O que a compra dá de crédito hoje, quando a regra geral não serve.</summary>
public enum CreditoDoGrupo { PelaRegra, SemIcms, Nenhum, DoArquivo }

/// <summary>O que a empresa vende, ou o que ela compra: a lista, e o formulário do escolhido.</summary>
public sealed class GruposVM : Observavel
{
    /// <summary>Acima disto, o Windows demora a desenhar e ninguém confere linha por linha.</summary>
    public const int Maximo = 5000;

    private static readonly CreditosDaCompra SemIcms = new(false, null, null), Nenhum = new(false, false, false);

    private readonly EmpresaVM _empresa;
    private readonly TabelasEmbutidas _tabelas;
    private readonly bool _vendas;
    private GrupoVM? _escolhido;
    private bool _mexeu, _carregando;

    internal GruposVM(EmpresaVM empresa, TabelasEmbutidas tabelas, bool vendas)
    {
        (_empresa, _tabelas, _vendas) = (empresa, tabelas, vendas);
        Formulario = Novo();
        Formulario.Mudou += campo =>
        {
            if (!_carregando)
            {
                _mexeu = true;
                _empresa.Mexer(campo.Length > 0 ? $"{Escolhido?.Grupo.Id}/{campo}" : "");
            }
        };
    }

    public static IReadOnlyList<Opcao<Area>> Tipos { get; } =
        [new(Area.Compras, "Mercadoria ou insumo", "Vai revender ou usar na produção"), new(Area.Despesas, "Despesa", "Energia, serviços, aluguel")];

    private static readonly Opcao<CreditoDoGrupo>[] CreditosDaTela =
    [
        new(CreditoDoGrupo.PelaRegra, "Pela regra geral"), new(CreditoDoGrupo.SemIcms, "Sem ICMS", "Como a energia de uma loja"), new(CreditoDoGrupo.Nenhum, "Nenhum crédito", "Nem hoje, nem na reforma"),
    ];

    public ObservableCollection<GrupoVM> Itens { get; } = [];

    public FormularioVM Formulario { get; }

    public bool SaoCompras => !_vendas;

    public string Titulo => _vendas ? "O que a empresa vende em um mês" : "O que a empresa compra em um mês";

    public string NomeDaLista => _vendas ? "Produtos e serviços vendidos" : "Compras e despesas";

    public bool Vazia => Itens.Count == 0;

    public bool TemEscolhido => Escolhido is not null;

    public GrupoVM? Escolhido
    {
        get => _escolhido;
        set
        {
            if (value != _escolhido)
            {
                if (_mexeu)
                {
                    // O que a pessoa acabou de digitar é do que ela está deixando.
                    _empresa.EmDia();
                }
                _escolhido = value;
                Carregar();
                if (_mexeu)
                {
                    // O número que não deu para entender ficou para trás: vale o último certo.
                    _mexeu = false;
                    _empresa.Mexer("");
                }
                Avisar();
            }
        }
    }

    public string Nome
    {
        get => Escolhido?.Grupo.Nome ?? "";
        set => Trocar(g => g with { Nome = value }, "Nome");
    }

    public Area Tipo { get => Escolhido?.Grupo.Area ?? Area.Compras; set => Trocar(g => g with { Area = value }); }

    public CreditoDoGrupo Credito
    {
        get => Escolhido?.Grupo.Operacao.Creditos is not { } c || c == new CreditosDaCompra(null, null, null) ? CreditoDoGrupo.PelaRegra
            : c == SemIcms ? CreditoDoGrupo.SemIcms : c == Nenhum ? CreditoDoGrupo.Nenhum : CreditoDoGrupo.DoArquivo;
        set
        {
            if (value != CreditoDoGrupo.DoArquivo && value != Credito)
            {
                var creditos = value switch { CreditoDoGrupo.SemIcms => SemIcms, CreditoDoGrupo.Nenhum => Nenhum, _ => null };
                Trocar(g => g with { FaltaResponder = false, Operacao = g.Operacao with { Creditos = creditos } });
            }
        }
    }

    public IReadOnlyList<Opcao<CreditoDoGrupo>> Creditos =>
        Credito == CreditoDoGrupo.DoArquivo ? [.. CreditosDaTela, new(CreditoDoGrupo.DoArquivo, "Como no arquivo")] : CreditosDaTela;

    internal IEnumerable<string> CamposErrados => _mexeu && Escolhido is { } g ? Formulario.Erros.Campos.Select(c => $"{c} de {g.Nome}") : [];

    private Area AreaNova => _vendas ? Area.Vendas : Area.Compras;

    /// <summary>Um grupo novo, já escolhido, para a pessoa preencher.</summary>
    public void Adicionar()
    {
        if (Itens.Count < Maximo)
        {
            Por([new(NovoId(), "", AreaNova, Modelo())]);
        }
    }

    /// <summary>Tira o escolhido. O vizinho toma o lugar dele.</summary>
    public void Tirar()
    {
        if (Escolhido is { } g)
        {
            var lugar = Itens.IndexOf(g);
            _mexeu = false;
            Itens.Remove(g);
            Escolhido = Itens.Count == 0 ? null : Itens[Math.Min(lugar, Itens.Count - 1)];
            _empresa.Mexer("");
            Avisar();
        }
    }

    /// <summary>O que veio da planilha entra no fim da lista. Devolve o que dizer à pessoa.</summary>
    public string Colar(string texto)
    {
        var (linhas, problemas) = Colagem.Ler(texto);
        if (linhas.Count == 0)
        {
            return problemas.Count > 0 ? problemas[0] : "Copie as linhas no Excel antes: nome, código, valor e alíquota, em qualquer ordem.";
        }
        var cabem = linhas.Take(Maximo - Itens.Count).ToList();
        var formulario = Novo();
        var ids = NovosIds();
        List<Grupo> novos = [];
        List<string> semCodigo = [];
        foreach (var l in cabem)
        {
            formulario.Carregar(Modelo());
            if (l.Codigo is { } codigo)
            {
                if (_tabelas.Busca.PorCodigo(codigo, null) is { } produto)
                {
                    formulario.Produto = produto;
                }
                else
                {
                    semCodigo.Add(codigo);
                }
            }
            formulario.Valor = FormatoBr.Numero(l.Valor);
            var antes = formulario.Montar(_empresa.Hipoteses.Atual);
            if (l.Aliquota is { } aliquota)
            {
                (formulario.Icms, formulario.Iss) = formulario.VerIss ? (formulario.Icms, FormatoBr.Aliquota(aliquota)) : (FormatoBr.Aliquota(aliquota), formulario.Iss);
            }
            // Alíquota que o programa não aceita não derruba a linha: fica a do estado.
            if ((formulario.Montar(_empresa.Hipoteses.Atual) ?? antes) is { } op)
            {
                novos.Add(new(ids(), l.Nome.Length > 0 ? l.Nome : formulario.Produto?.Nome ?? "", AreaNova, op));
            }
        }
        Por(novos);
        var recado = novos.Count == 1 ? "1 linha colada." : $"{novos.Count} linhas coladas.";
        if (cabem.Count < linhas.Count)
        {
            recado += $" As outras {linhas.Count - cabem.Count} não couberam: o limite é {Maximo}.";
        }
        if (semCodigo.Count > 0)
        {
            recado += semCodigo.Count == 1 ? $" Não achei o código {semCodigo[0]}: ficou com a tributação integral." : $" Não achei {semCodigo.Count} códigos: ficaram com a tributação integral.";
        }
        return problemas.Count switch { 0 => recado, 1 => $"{recado} {problemas[0]}", _ => $"{recado} {problemas[0]} E mais {problemas.Count - 1} avisos." };
    }

    /// <summary>Põe na lista os grupos da empresa aberta. O escolhido continua, se ainda existir.</summary>
    internal void Usar(IEnumerable<Grupo> grupos)
    {
        var (antes, lugar) = (Escolhido?.Grupo.Id, Escolhido is { } g ? Itens.IndexOf(g) : 0);
        _mexeu = false;
        Itens.Clear();
        foreach (var grupo in grupos)
        {
            Itens.Add(new(grupo));
        }
        _escolhido = Itens.FirstOrDefault(i => i.Grupo.Id == antes) ?? (Itens.Count == 0 ? null : Itens[Math.Clamp(lugar, 0, Itens.Count - 1)]);
        Carregar();
        Avisar();
    }

    /// <summary>Falso com algum campo errado: o grupo continua com o último valor certo.</summary>
    internal bool Guardar(Hipoteses h)
    {
        if (!_mexeu || Escolhido is not { } g)
        {
            return true;
        }
        if (Formulario.Montar(h) is not { } op)
        {
            return false;
        }
        _mexeu = false;
        // Os créditos não estão no formulário da venda.
        g.Grupo = Informado(g.Grupo, g.Grupo with { Operacao = op with { Creditos = g.Grupo.Operacao.Creditos } });
        return true;
    }

    /// <summary>O regime ou o estado da empresa mudou: o formulário mostra os impostos de agora.</summary>
    internal void Recarregar()
    {
        if (!_mexeu)
        {
            Carregar();
        }
    }

    private FormularioVM Novo() => _vendas
        ? new(_tabelas, "Venda do mês", pede: Lados.QuemCompra)
        : new(_tabelas, "Compra do mês", "O que a empresa compra", Lados.QuemVende);

    private Operacao Modelo()
    {
        var e = _empresa.Dados!;
        var icms = _tabelas.IcmsInterno(e.Uf).Valor;
        var op = new Operacao
        {
            Tipo = TipoOperacao.Mercadoria,
            Valor = 1000,
            Vendedor = _vendas ? e.Regime : RegimeVendedor.LucroReal,
            Comprador = TipoComprador.ConsumidorFinal,
            CompradorRevende = !_vendas,
            Origem = e.Uf,
            Destino = e.Uf,
            Hoje = new() { Icms = icms, Fcp = _tabelas.Fcp(e.Uf).Valor },
        };
        return CalculoDaEmpresa.DaEmpresa(new("", "", AreaNova, op), e).Operacao;
    }

    private void Por(IReadOnlyList<Grupo> novos)
    {
        if (novos.Count == 0)
        {
            return;
        }
        foreach (var g in novos)
        {
            Itens.Add(new(g));
        }
        Escolhido = Itens[^novos.Count];
        _empresa.Mexer("");
        Avisar();
    }

    private void Trocar(Func<Grupo, Grupo> como, string campo = "")
    {
        if (Escolhido is { } g && como(g.Grupo) is var novo && novo != g.Grupo)
        {
            g.Grupo = Informado(g.Grupo, novo);
            _empresa.Mexer(campo.Length > 0 ? $"{novo.Id}/{campo}" : "");
            Avisar();
        }
    }

    // O que a pessoa corrigiu passa a ser dela: importar de novo não troca.
    private static Grupo Informado(Grupo antes, Grupo novo) => novo == antes ? antes : novo with { Origem = OrigemDoDado.Informado, DeOnde = null };

    private void Carregar()
    {
        if (Escolhido is { } g && _empresa.Dados is { } e)
        {
            _carregando = true;
            Formulario.Carregar(CalculoDaEmpresa.DaEmpresa(g.Grupo, e).Operacao);
            // Os erros do que estava antes não são deste.
            Formulario.Montar(_empresa.Hipoteses.Atual);
            _carregando = false;
        }
    }

    private string NovoId() => NovosIds()();

    private Func<string> NovosIds()
    {
        var usados = _empresa.TodosOsIds();
        var n = usados.Count;
        return () =>
        {
            string id;
            do
            {
                id = $"g{++n}";
            }
            while (!usados.Add(id));
            return id;
        };
    }
}
