using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using Simulador.App.Base;
using Simulador.Empresa;
using Simulador.Empresa.Planilha;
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

    public bool TemSuposto => Grupo.SupostoEmUso is not null;

    /// <summary>O que o programa supôs nas notas e ainda vale.</summary>
    public string Suposto => Grupo.SupostoEmUso is { } x
        ? "Suposto nas notas, sem você dizer: " + string.Join(", ", new[]
        {
            x.Regime is null ? null : "o regime do fornecedor",
            x.Anexo is null ? null : "o anexo do fornecedor",
            x.Receita is null ? null : "a receita do fornecedor em 12 meses",
        }.OfType<string>()) + ". Confira."
        : "";

    /// <summary>É o que o leitor de tela diz da linha.</summary>
    public string Leitura => $"{Nome}, {Valor} por mês{(TemSuposto ? ", com valor suposto nas notas" : "")}";

    public override string ToString() => Leitura;
}

/// <summary>O que a compra dá de crédito hoje, quando a regra geral não serve.</summary>
public enum CreditoDoGrupo { PelaRegra, SemIcms, Nenhum, DoArquivo }

/// <summary>O que o contrato diz do imposto.</summary>
public enum PrecoDoContrato { Travado, MaisImpostos }

/// <summary>O que a empresa vende, compra, tem de máquina ou combinou por contrato: a lista, e o formulário do escolhido.</summary>
public sealed class GruposVM : Observavel
{
    /// <summary>Acima disto, o Windows demora a desenhar e ninguém confere linha por linha.</summary>
    public const int Maximo = 5000;

    private static readonly CreditosDaCompra SemIcms = new(false, null, null), Nenhum = new(false, false, false);

    private readonly EmpresaVM _empresa;
    private readonly TabelasEmbutidas _tabelas;
    private readonly Area _area;
    private readonly Dictionary<string, string> _datas = [];
    private GrupoVM? _escolhido;
    private bool _mexeu, _carregando;

    /// <param name="area">A do grupo novo. As outras que a lista aceita são as de <see cref="Tipos"/>.</param>
    internal GruposVM(EmpresaVM empresa, TabelasEmbutidas tabelas, Area area)
    {
        (_empresa, _tabelas, _area) = (empresa, tabelas, area);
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

    private static readonly Opcao<Area>[] TiposDeCompra =
        [new(Area.Compras, "Mercadoria ou insumo", "Vai revender ou usar na produção"), new(Area.Despesas, "Despesa", "Energia, serviços, aluguel")];

    private static readonly Opcao<Area>[] TiposDeContrato =
        [new(Area.ContratosDeVenda, "Venda", "A empresa entrega e recebe"), new(Area.ContratosDeCompra, "Compra", "A empresa recebe e paga")];

    /// <summary>Outro item da lista está no formulário.</summary>
    internal event Action? Escolheu;

    public static IReadOnlyList<Opcao<PrecoDoContrato>> Precos { get; } =
        [new(PrecoDoContrato.Travado, "Travado", "Preço cheio, ou o contrato não fala de imposto"), new(PrecoDoContrato.MaisImpostos, "Mais impostos", "O contrato manda somar os impostos")];

    private static readonly Opcao<CreditoDoGrupo>[] CreditosDaTela =
    [
        new(CreditoDoGrupo.PelaRegra, "Pela regra geral"), new(CreditoDoGrupo.SemIcms, "Sem ICMS", "Como a energia de uma loja"), new(CreditoDoGrupo.Nenhum, "Nenhum crédito", "Nem hoje, nem na reforma"),
    ];

    public ObservableCollection<GrupoVM> Itens { get; } = [];

    public FormularioVM Formulario { get; }

    /// <summary>Só na lista de contratos, que sai em PDF.</summary>
    public IdentificacaoVM? Relatorio { get; set; }

    public bool PedeIdentificacao => Relatorio is not null;

    public IReadOnlyList<Opcao<Area>> Tipos => SaoContratos ? TiposDeContrato : TiposDeCompra;

    /// <summary>As áreas dos grupos desta lista.</summary>
    internal Area[] Areas => SaoContratos || SaoCompras ? [.. Tipos.Select(t => t.Valor)] : [_area];

    public bool SaoCompras => _area == Area.Compras;

    public bool SaoContratos => _area == Area.ContratosDeVenda;

    public bool SaoBens => _area == Area.Bens;

    public bool TemTipo => SaoCompras || SaoContratos;

    public bool TemCredito => SaoCompras || SaoBens;

    public string Titulo => _area switch
    {
        Area.Vendas => "O que a empresa vende em um mês",
        Area.Bens => "Máquinas e outros bens",
        Area.ContratosDeVenda => "Contratos com preço combinado",
        _ => "O que a empresa compra em um mês",
    };

    public string NomeDaLista => _area switch { Area.Vendas => "Produtos e serviços vendidos", Area.Bens => "Máquinas e bens", Area.ContratosDeVenda => "Contratos", _ => "Compras e despesas" };

    public string NomeDoTipo => SaoContratos ? "Venda ou compra" : "Mercadoria ou despesa";

    public string DicaDoNome => SaoContratos || SaoBens ? "" : "Com o mesmo nome em Vendas e em Compras, o programa mostra o preço que deixa sobrar o mesmo";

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
                Escolheu?.Invoke();
            }
        }
    }

    public string Nome
    {
        get => Escolhido?.Grupo.Nome ?? "";
        set => Trocar(g => g with { Nome = value }, "Nome");
    }

    public Area Tipo
    {
        get => Escolhido?.Grupo.Area ?? _area;
        set
        {
            if (SaoContratos && value != Tipo)
            {
                // O que já foi digitado vale para os dois lados.
                _empresa.EmDia();
            }
            Trocar(g => g with { Area = value });
            if (SaoContratos)
            {
                Recarregar();
            }
        }
    }

    /// <summary>Mês e ano, como "03/2027".</summary>
    public string Inicio { get => _datas.GetValueOrDefault(nameof(Inicio), ""); set => MudarData(value); }

    public string Fim { get => _datas.GetValueOrDefault(nameof(Fim), ""); set => MudarData(value); }

    public string ErroDasDatas { get; private set; } = "";

    public PrecoDoContrato Preco
    {
        get => Escolhido?.Grupo.Vigencia is { PrecoTravado: false } ? PrecoDoContrato.MaisImpostos : PrecoDoContrato.Travado;
        set => Trocar(g => g.Vigencia is { } v ? g with { Vigencia = v with { PrecoTravado = value == PrecoDoContrato.Travado } } : g);
    }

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

    internal IEnumerable<string> CamposErrados => _mexeu && Escolhido is { } g
        ? Formulario.Erros.Campos.Concat(ErroDasDatas.Length > 0 ? ["Datas"] : Array.Empty<string>()).Select(c => $"{c} de {g.Nome}") : [];

    /// <summary>Um grupo novo, já escolhido, para a pessoa preencher.</summary>
    public void Adicionar()
    {
        if (Itens.Count < Maximo)
        {
            Por([Novo(NovoId(), "", Modelo())]);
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
        var (linhas, avisos) = Colagem.Ler(texto, Onde);
        return linhas.Count > 0 ? Colagem.Juntar(Trazer(linhas, trocar: false, out var problemas), [.. problemas, .. avisos])
            : avisos.Count > 0 ? avisos[0] : "Copie as linhas no Excel antes: nome, código, valor e alíquota, em qualquer ordem.";
    }

    /// <summary>O que a janela da planilha precisa saber desta lista.</summary>
    public ListaDaPlanilha DaPlanilha()
    {
        var (titulo, um, varios) = _area switch
        {
            Area.Vendas => ("Vendas da planilha", "produto", "produtos"),
            Area.Bens => ("Máquinas da planilha", "máquina", "máquinas"),
            Area.ContratosDeVenda => ("Contratos da planilha", "contrato", "contratos"),
            _ => ("Compras e despesas da planilha", "item", "itens"),
        };
        return new(Onde, titulo, um, varios, Itens.Count, (linhas, trocar) =>
        {
            // O que estava pela metade vira uma mudança à parte: Desfazer tira só o que veio da planilha.
            _empresa.EmDia();
            var recado = Trazer(linhas, trocar, out var problemas);
            _empresa.EmDia();
            return Colagem.Juntar(recado, problemas);
        }, codigo => _tabelas.Busca.PorCodigo(codigo, null) is not null)
        {
            Colar = Colar,
        };
    }

    private string Trazer(IReadOnlyList<LinhaColada> linhas, bool trocar, out IReadOnlyList<string> oQueHouve)
    {
        var cabem = linhas.Take(Maximo - (trocar ? 0 : Itens.Count)).ToList();
        var formulario = Novo();
        var ids = NovosIds();
        List<Grupo> novos = [];
        List<string> semCodigo = [], semAliquota = [], variasRegras = [], problemas = [];
        var semPrazo = 0;
        foreach (var l in cabem)
        {
            formulario.Carregar(Modelo());
            if (l.Codigo is { } codigo)
            {
                if (_tabelas.Busca.PorCodigo(codigo, null) is { } produto)
                {
                    formulario.Produto = produto;
                    if (_tabelas.Busca.Opcoes(codigo).Count > 1)
                    {
                        variasRegras.Add($"{produto.CodigoFormatado} como {produto.Nome}");
                    }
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
            var nome = l.Nome.Length > 0 ? l.Nome : formulario.Produto?.Nome ?? "";
            var montada = formulario.Montar(_empresa.Hipoteses.Atual);
            if (montada is null && antes is not null)
            {
                // Não derruba a linha: fica a alíquota que o formulário já tinha.
                semAliquota.Add($"{FormatoBr.Aliquota(l.Aliquota ?? 0)}% de {(nome.Length > 0 ? nome : "uma linha sem nome")}");
            }
            if ((montada ?? antes) is { } op)
            {
                var grupo = Novo(ids(), nome, op);
                semPrazo += SaoContratos && l.Vigencia is null ? 1 : 0;
                novos.Add(grupo with { Area = l.Despesa ? Area.Despesas : grupo.Area, Vigencia = l.Vigencia ?? grupo.Vigencia });
            }
        }
        if (trocar && novos.Count > 0)
        {
            _mexeu = false;
            Itens.Clear();
        }
        Por(novos);
        var recado = Colagem.Recado(novos.Count, novos.Sum(g => g.Operacao.ValorDaOperacao));
        if (cabem.Count < linhas.Count)
        {
            recado += $" As outras {linhas.Count - cabem.Count} não couberam: o limite é {Maximo}.";
        }
        if (semCodigo.Count > 0)
        {
            problemas.Add(semCodigo.Count == 1 ? $"Não achei o código {semCodigo[0]}: ficou com a tributação integral." : $"Não achei {semCodigo.Count} códigos: ficaram com a tributação integral.");
        }
        if (variasRegras.Distinct().ToList() is { Count: > 0 } repetidas)
        {
            problemas.Add($"Há código com mais de uma regra, e usei a primeira ({string.Join("; ", repetidas.Take(3))}{(repetidas.Count > 3 ? "; e outros" : "")}). Confira o produto.");
        }
        if (semAliquota.Count > 0)
        {
            var (uma, varias) = SaoContratos ? ("a padrão", "as padrão") : ("a do estado", "as do estado");
            problemas.Add(semAliquota.Count == 1 ? $"Não usei a alíquota de {semAliquota[0]}: ficou {uma}." : $"Não usei {semAliquota.Count} alíquotas, como {semAliquota[0]}: ficaram {varias}.");
        }
        if (semPrazo > 0)
        {
            problemas.Add(semPrazo == 1 ? "Um contrato veio sem datas: ficou de 01/2027 a 12/2033." : $"{semPrazo} contratos vieram sem datas: ficaram de 01/2027 a 12/2033.");
        }
        oQueHouve = problemas;
        return recado;
    }

    private OndeColar Onde => _area switch { Area.Vendas => OndeColar.Vendas, Area.Bens => OndeColar.Bens, Area.ContratosDeVenda => OndeColar.Contratos, _ => OndeColar.Compras };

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
        var vigencia = g.Grupo.Vigencia is null ? null : LerDatas(g.Grupo.Vigencia);
        if (Formulario.Montar(h) is not { } op || (vigencia is null) != (g.Grupo.Vigencia is null))
        {
            return false;
        }
        _mexeu = false;
        // Os créditos não estão no formulário da venda.
        g.Grupo = Informado(g.Grupo, g.Grupo with { Operacao = op with { Creditos = g.Grupo.Operacao.Creditos }, Vigencia = vigencia });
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

    private FormularioVM Novo() => _area switch
    {
        Area.Vendas => new(_tabelas, "Venda do mês", pede: Lados.QuemCompra),
        Area.Bens => new(_tabelas, "Preço da máquina", "O que a empresa compra", Lados.QuemVende),
        Area.ContratosDeVenda => new(_tabelas, "Valor do mês", "O que é o contrato", Lados.QuemCompra),
        _ => new(_tabelas, "Compra do mês", "O que a empresa compra", Lados.QuemVende),
    };

    private Grupo Novo(string id, string nome, Operacao op) =>
        new(id, nome, _area, op) { Vigencia = SaoContratos ? new(new(2027, 1, 1), new(2033, 12, 31)) : null };

    private Operacao Modelo()
    {
        var e = _empresa.Dados!;
        var icms = _tabelas.IcmsInterno(e.Uf).Valor;
        var op = new Operacao
        {
            Tipo = TipoOperacao.Mercadoria,
            Valor = 1000,
            Vendedor = _area is Area.Vendas or Area.ContratosDeVenda ? e.Regime : RegimeVendedor.LucroReal,
            Comprador = SaoContratos ? TipoComprador.LucroReal : TipoComprador.ConsumidorFinal,
            CompradorRevende = SaoCompras,
            Origem = e.Uf,
            Destino = e.Uf,
            Hoje = new() { Icms = icms, Fcp = _tabelas.Fcp(e.Uf).Valor },
        };
        if (SaoContratos)
        {
            // Contrato de anos é, quase sempre, de serviço.
            op = op with { Tipo = TipoOperacao.Servico, Hoje = new() { Iss = 5 } };
        }
        return CalculoDaEmpresa.DaEmpresa(new("", "", _area, op), e).Operacao;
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
            if (SaoContratos)
            {
                // Na venda, a empresa é quem vende, e se pergunta do cliente. Na compra, do fornecedor.
                Formulario.Pede = g.Grupo.Area == Area.ContratosDeVenda ? Lados.QuemCompra : Lados.QuemVende;
            }
            if (g.Grupo.Vigencia is { } v)
            {
                (_datas[nameof(Inicio)], _datas[nameof(Fim)], ErroDasDatas) = (MesEAno(v.Inicio), MesEAno(v.Fim), "");
            }
            Formulario.Carregar(CalculoDaEmpresa.DaEmpresa(g.Grupo, e).Operacao);
            // Os erros do que estava antes não são deste.
            Formulario.Montar(_empresa.Hipoteses.Atual);
            _carregando = false;
        }
    }

    private void MudarData(string valor, [CallerMemberName] string campo = "")
    {
        if (valor != _datas.GetValueOrDefault(campo, "") && Escolhido is { } g)
        {
            _datas[campo] = valor;
            _mexeu = true;
            LerDatas(g.Grupo.Vigencia!);
            Avisar(campo);
            _empresa.Mexer($"{g.Grupo.Id}/{campo}");
        }
    }

    /// <summary>Nulo com data que não dá para entender, ou com o fim antes do começo.</summary>
    private Vigencia? LerDatas(Vigencia antes)
    {
        var (de, ate) = (Datas.LerMes(Inicio), Datas.LerMes(Fim));
        ErroDasDatas = Datas.AnoForaDoLimite(Inicio) || Datas.AnoForaDoLimite(Fim) ? $"Use um ano de {Datas.PrimeiroAno} a {Datas.UltimoAno}."
            : de is null || ate is null ? "Escreva o mês e o ano, como 03/2027." : ate < de ? "O fim precisa ser igual ou posterior ao começo. Corrija o mês final." : "";
        Avisar(nameof(ErroDasDatas));
        return ErroDasDatas.Length > 0 ? null : antes with { Inicio = de!.Value, Fim = ate!.Value.AddMonths(1).AddDays(-1) };
    }

    private static string MesEAno(DateOnly dia) => $"{dia.Month:00}/{dia.Year}";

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
