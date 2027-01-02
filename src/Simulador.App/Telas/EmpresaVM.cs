using System.IO;
using System.Runtime.CompilerServices;
using Simulador.App.Base;
using Simulador.Empresa;
using Simulador.Empresa.Planilha;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>O arquivo da empresa aberta e como ela estava quando foi gravada.</summary>
public sealed class DocumentoDaEmpresa(string? caminho = null)
{
    public string? Caminho { get; set; } = caminho;

    public EmpresaSalva? Salvo { get; set; }

    /// <summary>Quantas linhas da importação ficaram sem resposta. Não vai para o arquivo.</summary>
    public int Faltam { get; init; }
}

/// <summary>O que o Desfazer guarda. Sem empresa aberta, a parte dela é nula.</summary>
public sealed record EstadoDaEmpresa(EmpresaSalva? Empresa, DocumentoDaEmpresa Documento);

/// <summary>Um item do estoque, com a marca de quem não dá crédito.</summary>
/// <param name="semEscolha">O NCM já o deixa fora das 12 parcelas, e não há como incluir.</param>
public sealed class ItemDoEstoqueVM(ItemDoInventario item, bool semEscolha, Action mudou) : Observavel
{
    public ItemDoInventario Item { get; private set; } = item;

    public bool PodeMarcar => !semEscolha;

    public bool Fora
    {
        get => semEscolha || Item.ForaDoCredito;
        set
        {
            if (value != Fora)
            {
                Item = Item with { ForaDoCredito = value };
                Avisar();
                mudou();
            }
        }
    }

    public bool Dentro { get => !Fora; set => Fora = !value; }

    public string Valor => FormatoBr.Numero(Item.Valor);

    public string Leitura => $"{Item.Nome}, {Valor}, dá crédito";

    public override string ToString() => Leitura;
}

/// <summary>A empresa aberta: os dados dela, as hipóteses, o arquivo e o desfazer. As páginas das áreas mostram a mesma.</summary>
public sealed class EmpresaVM : Observavel
{
    private const decimal MaiorValor = 999_999_999_999m;
    private readonly TabelasEmbutidas _tabelas;
    private readonly Func<DateTimeOffset> _relogio;
    private readonly Historico<EstadoDaEmpresa> _historico = new();
    private readonly Dictionary<string, string> _textos = [];
    private Dictionary<string, string> _erros = [];
    private DocumentoDaEmpresa _documento = new();
    private ContasDaEmpresa? _adiantadas;
    private RegimeVendedor _regime;
    private DateOnly? _apropriacao;
    private AnexoSimples _anexo;
    // Zero é sem resposta; os outros, o Anexo mais um.
    private int _anexoParaComparar;
    private bool _desonerada;
    private string _uf = "SP", _campo = "";
    private bool _porFora, _mexeu, _certa = true, _usando;
    private IReadOnlyList<PapelNoMonofasico>? _papeis, _fornecedores;

    public EmpresaVM(TabelasEmbutidas tabelas, Func<DateTimeOffset> relogio)
    {
        (_tabelas, _relogio) = (tabelas, relogio);
        Vendas = new(this, tabelas, Area.Vendas);
        Compras = new(this, tabelas, Area.Compras);
        Bens = new(this, tabelas, Area.Bens);
        Contratos = new(this, tabelas, Area.ContratosDeVenda);
        Hipoteses.Mudou += campo =>
        {
            if (!_usando)
            {
                _campo = campo;
                Mudou?.Invoke();
            }
        };
        _historico.Guardar(new(null, _documento), "", relogio());
    }

    /// <summary>Alguma coisa mudou: hora de refazer a conta.</summary>
    public event Action? Mudou;

    /// <summary>A conta foi refeita, ou a empresa é outra.</summary>
    public event Action? Calculou;

    /// <summary>Uma empresa não segue as hipóteses da venda avulsa: cada arquivo guarda as suas.</summary>
    public HipotesesVM Hipoteses { get; } = new();

    public GruposVM Vendas { get; }

    public GruposVM Compras { get; }

    public GruposVM Bens { get; }

    public GruposVM Contratos { get; }

    private GruposVM[] Listas => [Vendas, Compras, Bens, Contratos];

    /// <summary>O estoque item por item. Vazio enquanto só há o total.</summary>
    public IReadOnlyList<ItemDoEstoqueVM> Inventario { get; private set; } = [];

    public bool TemInventario => Inventario.Count > 0;

    public bool SemInventario => !TemInventario;

    public string ResumoDoInventario
    {
        get
        {
            var fora = Inventario.Count(i => i.Fora);
            var itens = Inventario.Count == 1 ? "1 item" : $"{Inventario.Count} itens";
            var comDireito = EstoqueDeAbertura.ComDireito([.. Inventario.Select(i => i.Item)], Regime, _tabelas, Dados?.PapeisNosMonofasicos);
            return $"{itens}, {FormatoBr.Reais(comDireito)} com direito ao crédito." + (fora == 0 ? "" : fora == 1 ? " 1 fora." : $" {fora} fora.")
                + (Regime == RegimeVendedor.LucroReal ? " No Lucro Real, só o monofásico conta." : "");
        }
    }

    /// <summary>A última que deu certo. Nula quando não há empresa aberta.</summary>
    public DadosDaEmpresa? Dados { get; private set; }

    public ContasDaEmpresa? Contas { get; private set; }

    public bool Aberta => Dados is not null;

    public string? Caminho => _documento.Caminho;

    /// <summary>O que veio de arquivo e ainda espera a pessoa.</summary>
    public string Pendencia => _documento.Faltam switch { 0 => "", 1 => "1 item da importação espera você.", var n => $"{n} itens da importação esperam você." };

    public bool TemPendencia => _documento.Faltam > 0;

    public string NomeDoArquivo => Path.GetFileName(Caminho) ?? "";

    public bool TemMudancas => Dados is not null && ParaGuardar() != _documento.Salvo;

    /// <summary>Com um campo errado, desfazer volta à última conta certa. Não faz a conta: a janela pergunta a cada tecla.</summary>
    public bool PodeDesfazer => (Dados is not null && (_mexeu || !_certa || !Feita)) || _historico.PodeDesfazer;

    public bool PodeRefazer => _historico.PodeRefazer;

    public IReadOnlyList<string> Estados => _tabelas.Estados;

    public string Nome { get => Texto(); set => Digitar(value); }

    public string Receita12Meses { get => Texto(); set => Digitar(value); }

    /// <summary>A receita ainda é a que o programa fez das notas.</summary>
    public bool ReceitaSuposta => NoSimples && Dados?.ReceitaAindaSuposta == true;

    public string Repasse { get => Texto(); set => Digitar(value); }

    /// <summary>No Simples a conta mantém o preço de compra, e o campo fica desativado com o valor guardado.</summary>
    public bool PodeMudarORepasse => !NoSimples;

    public string NotaDoRepasse => NoSimples
        ? "No Simples, a conta mantém o preço de compra de hoje. O valor fica guardado."
        : "Do que muda no imposto deles, quanto chega ao preço de compra";

    /// <summary>Com a lista, é o total dela, e só se muda por ela.</summary>
    public string Estoque
    {
        get => TemInventario ? FormatoBr.Numero(EstoqueComCredito) : Texto();
        set
        {
            if (!TemInventario)
            {
                Digitar(value);
            }
        }
    }

    private decimal EstoqueComCredito => Inventario.Where(i => !i.Fora).Sum(i => i.Item.Valor);

    public string NotaDoEstoque => TemInventario ? "É a soma da lista em Estoque e máquinas" : "";

    private static readonly string[] MesesDoPrazo = ["janeiro", "fevereiro", "março", "abril", "maio", "junho", "julho", "agosto"];

    /// <summary>A lista é sempre a mesma: trocá-la junto com a hipótese podia deixar o campo em branco. O mês suposto fica na nota.</summary>
    public IReadOnlyList<Opcao<int>> MesesDoPedido { get; } =
        [new(0, "Primeiro mês de cobrança"), .. MesesDoPrazo.Select((nome, i) => new Opcao<int>(i + 1, $"{nome} de 2027"))];

    /// <summary>No Simples não há este crédito. No Lucro Real, só o dos monofásicos.</summary>
    public bool PedeCreditoDoEstoque => Regime is RegimeVendedor.LucroPresumido or RegimeVendedor.LucroReal;

    /// <summary>O mês do pedido em 2027. Zero é o automático: acompanha o início da cobrança, e nada vai ao arquivo.</summary>
    public int? MesDoPedido
    {
        get => _apropriacao?.Month ?? 0;
        set
        {
            // A lista, ao sair da tela, devolve nulo.
            if (value is { } mes)
            {
                Escolher(ref _apropriacao, mes == 0 ? null : new DateOnly(2027, mes, 1));
            }
        }
    }

    public string NotaDoPedido => (_apropriacao is null ? $"Mês suposto: {MesesDoPrazo[EstoqueDeAbertura.PedidoPadrao(Hipoteses.Atual).Month - 1]} de 2027. Você pode trocar. " : "")
        + $"A primeira parcela vem no mês seguinte ao do pedido, que pode ser feito {EstoqueDeAbertura.Prazo(Hipoteses.Atual)}.";

    public string RotuloDoEstoque => $"O estoque em {EstoqueDeAbertura.DataDoEstoque(Hipoteses.Atual)}";

    public string DiasParaReceber { get => Texto(); set => Digitar(value); }

    public string OutrasDespesas { get => Texto(); set => Digitar(value); }

    public RegimeVendedor Regime
    {
        get => _regime;
        set
        {
            // O lucro vale só no regime em que foi respondido: em outro, o campo pede de novo.
            if (value != _regime)
            {
                _textos[nameof(LucroAnual)] = Dados?.Encargos is { LucroAnual: { } lucro } g && g.RegimeDoLucro == value ? FormatoBr.Numero(lucro) : "";
            }
            Escolher(ref _regime, value);
        }
    }

    public AnexoSimples Anexo { get => _anexo; set => Escolher(ref _anexo, value); }

    public string Uf
    {
        get => _uf;
        set
        {
            // A lista de estados, ao sair da tela, devolve nulo.
            if (value is not null)
            {
                Escolher(ref _uf, value);
            }
        }
    }

    /// <summary>De quem não está no Simples, só para a página dos regimes. Zero é sem resposta.</summary>
    public int? AnexoParaComparar
    {
        get => _anexoParaComparar;
        set
        {
            // A lista, ao sair da tela, devolve nulo.
            if (value is { } anexo)
            {
                Escolher(ref _anexoParaComparar, anexo);
            }
        }
    }

    public static IReadOnlyList<Opcao<int>> AnexosParaComparar { get; } =
        [new(0, "Falta responder"), .. Enum.GetValues<AnexoSimples>().Select(a => new Opcao<int>((int)a + 1, $"Anexo {a}"))];

    public string ReceitaParaComparar { get => Texto(); set => Digitar(value); }

    // Só a página dos regimes usa o que vem abaixo. Vazio é sem resposta, e zero é resposta.
    public string LucroAnual { get => Texto(); set => Digitar(value); }

    public string FolhaAnual { get => Texto(); set => Digitar(value); }

    public string ProLaboreAnual { get => Texto(); set => Digitar(value); }

    public string RatFap { get => Texto(); set => Digitar(value); }

    public string Terceiros { get => Texto(); set => Digitar(value); }

    public bool Desonerada { get => _desonerada; set => Escolher(ref _desonerada, value); }

    private int _profissao;

    public static IReadOnlyList<Opcao<int>> Profissoes { get; } = [new(0, "Sem resposta"), new(1, "Sim"), new(2, "Não")];

    /// <summary>A profissão é regulamentada? Zero é sem resposta, 1 é sim e 2 é não.</summary>
    public int Profissao { get => _profissao; set => Escolher(ref _profissao, value); }

    /// <summary>A resposta só muda a conta do serviço pequeno.</summary>
    public bool PedeProfissao => Dados is not null && EncargosDoRegime.PodeSerServicoPequeno(Dados);

    public bool PorForaDoDas { get => _porFora; set => Escolher(ref _porFora, value); }

    public bool NoSimples => Regime == RegimeVendedor.SimplesNacional;

    public static IReadOnlyList<Opcao<RespostaDoPapel>> Respostas { get; } =
    [
        new(RespostaDoPapel.NaoSei, "Não sei"), new(RespostaDoPapel.Fabrico, "Fabrico"), new(RespostaDoPapel.Importo, "Importo"),
        new(RespostaDoPapel.VendoNoAtacado, "Atacado"), new(RespostaDoPapel.VendoNoVarejo, "Varejo"),
    ];

    /// <summary>O que a empresa é em cada tipo de monofásico que ela vende ou compra.</summary>
    public IReadOnlyList<PapelNoMonofasicoVM> Monofasicos { get; private set; } = [];

    public bool TemMonofasicos => Monofasicos.Count > 0;

    /// <summary>O que o fornecedor é em cada tipo de monofásico que a empresa compra.</summary>
    public IReadOnlyList<FornecedorNoMonofasicoVM> FornecedoresMonofasicos { get; private set; } = [];

    public bool TemFornecedoresMonofasicos => FornecedoresMonofasicos.Count > 0;

    /// <summary>As vendas em que a presunção do Lucro Presumido depende de uma resposta.</summary>
    public IReadOnlyList<PresuncaoDaVendaVM> Presuncoes { get; private set; } = [];

    public ErrosDoFormulario Erros => new(_erros);

    /// <summary>Os nomes que estão na tela.</summary>
    internal IReadOnlyList<string> CamposErrados => [.. _erros.Keys.Select(c => NomesDosCampos[c]), .. Listas.SelectMany(l => l.CamposErrados)];

    private static readonly IReadOnlyDictionary<string, string> NomesDosCampos = new Dictionary<string, string>
    {
        [nameof(Nome)] = "Nome",
        [nameof(Receita12Meses)] = "Receita em 12 meses",
        [nameof(ReceitaParaComparar)] = "Receita em 12 meses",
        [nameof(LucroAnual)] = "Lucro no ano",
        [nameof(FolhaAnual)] = "Folha no ano",
        [nameof(ProLaboreAnual)] = "Pró-labore no ano",
        [nameof(RatFap)] = "RAT com FAP",
        [nameof(Terceiros)] = "Terceiros",
        [nameof(Repasse)] = "Fornecedores repassam",
        [nameof(Estoque)] = "Estoque",
        [nameof(MesDoPedido)] = "Mês do pedido",
        [nameof(DiasParaReceber)] = "Clientes pagam em",
        [nameof(OutrasDespesas)] = "Outras despesas",
    };

    /// <summary>Uma empresa vazia, para preencher.</summary>
    public void Nova()
    {
        EmDia();
        Usar(new(new() { Nome = "Minha empresa", Regime = RegimeVendedor.LucroPresumido, Uf = "SP" }, new()), new());
        _documento.Salvo = ParaGuardar();
        Terminou("");
    }

    /// <param name="contas">As que já foram feitas desta mesma empresa, ao ler o arquivo.</param>
    public void Abrir(EmpresaSalva empresa, string? caminho, ContasDaEmpresa? contas = null)
    {
        EmDia();
        _adiantadas = contas;
        Usar(empresa, new(caminho));
        _documento.Salvo = ParaGuardar();
        Terminou("");
    }

    /// <summary>A que outra janela não chegou a salvar. Continua por salvar.</summary>
    public void Recuperar(EmpresaSalva empresa, string? caminho)
    {
        EmDia();
        Usar(empresa, new(caminho));
        Terminou("");
    }

    /// <summary>Abre a empresa que veio do SPED. Atualizar troca só o que é de arquivo: o que a pessoa digitou fica, e o que o arquivo não traz também.</summary>
    /// <returns>O que ficou por não vir no arquivo: "vendas e estoque".</returns>
    internal string Importar(DadosDaEmpresa nova, bool atualizar, int faltam)
    {
        EmDia();
        List<string> naoVieram = [];
        var salvo = _documento.Salvo;
        if (atualizar && Dados is { } antes)
        {
            var ficam = antes.Grupos.Where(g => g.Origem == OrigemDoDado.Informado).ToList();
            // Um arquivo sem movimento não apaga o que outro trouxe.
            void SeNaoVeio(string nome, bool veio, bool havia, Action ficar)
            {
                if (!veio && havia)
                {
                    naoVieram.Add(nome);
                    ficar();
                }
            }
            foreach (var (nome, area) in new[] { ("vendas", Area.Vendas), ("compras", Area.Compras), ("despesas", Area.Despesas) })
            {
                var dela = antes.Grupos.Where(g => g.Area == area && g.Origem != OrigemDoDado.Informado).ToList();
                // Uma EFD só com vendas com ICMS-ST não gera grupo, e mesmo assim trouxe as vendas.
                var comSt = area == Area.Vendas ? nova.VendasComStFora : area == Area.Compras ? nova.ComprasComStFora : null;
                var veio = nova.Grupos.Any(g => g.Area == area) || comSt > 0;
                var havia = dela.Count > 0 || (area == Area.Vendas ? antes.VendasComStFora : area == Area.Compras ? antes.ComprasComStFora : null) > 0;
                SeNaoVeio(nome, veio, havia, () => ficam.AddRange(dela));
                // O valor fora da conta fica com os números da área dele: os de antes, ou os do arquivo novo.
                if (!veio && area == Area.Vendas)
                {
                    nova = nova with { VendasComStFora = antes.VendasComStFora };
                }
                else if (!veio && area == Area.Compras)
                {
                    nova = nova with { ComprasComStFora = antes.ComprasComStFora };
                }
            }
            SeNaoVeio("estoque", nova.Estoque != 0 || nova.Inventario.Count > 0, antes.Estoque != 0, () => nova = nova with { Estoque = antes.Estoque });
            SeNaoVeio("outras despesas", nova.OutrasDespesas != 0, antes.OutrasDespesas != 0, () => nova = nova with { OutrasDespesas = antes.OutrasDespesas });
            nova = nova with
            {
                DiasParaReceber = nova.DiasParaReceber == 0 ? antes.DiasParaReceber : nova.DiasParaReceber,
                DiasParaPagar = nova.DiasParaPagar == 0 ? antes.DiasParaPagar : nova.DiasParaPagar,
                Nome = antes.Nome,
                PorForaDoDas = antes.PorForaDoDas,
                SimplesParaComparar = antes.SimplesParaComparar,
                Encargos = antes.Encargos,
                RepasseDosFornecedores = antes.RepasseDosFornecedores,
                PapeisNosMonofasicos = antes.PapeisNosMonofasicos,
                PapeisDosFornecedores = antes.PapeisDosFornecedores,
                ApropriacaoDoEstoque = antes.ApropriacaoDoEstoque,
                Inventario = nova.Inventario.Count > 0 ? nova.Inventario : antes.Inventario,
                // A atividade que a pessoa respondeu não vem no arquivo.
                Grupos = [.. EncargosDoRegime.ManterRespostas(antes.Grupos, nova.Grupos).Where(g => !ficam.Exists(f => EhOMesmoDado(f, g))), .. ficam],
            };
            Usar(new(nova, Hipoteses.Atual), new(Caminho) { Salvo = salvo, Faltam = faltam });
        }
        else
        {
            Usar(new(nova, new()), new() { Faltam = faltam });
        }
        Terminou("");
        return naoVieram.Count > 1 ? $"{string.Join(", ", naoVieram[..^1])} e {naoVieram[^1]}" : naoVieram.FirstOrDefault() ?? "";
    }

    // A importação divide um mesmo dado em partes: "ecd:d:3.3.03" e "ecd:d:3.3.03:pf". Quem mexeu em uma fica com o dado inteiro.
    private static string Familia(string id) => !EhDeArquivo(id) ? id
        : id.StartsWith("ecd:c:", StringComparison.Ordinal) ? "ecd:c"
        : id.EndsWith(":pf", StringComparison.Ordinal) ? id[..^3] : id.EndsWith(":e", StringComparison.Ordinal) || id.EndsWith(":s", StringComparison.Ordinal) ? id[..^2] : id;

    private static bool EhDeArquivo(string id) =>
        id.StartsWith("ecd:", StringComparison.Ordinal) || id.StartsWith("efd:", StringComparison.Ordinal) || id.StartsWith("nfe:", StringComparison.Ordinal);

    // Na ECD é um total, e na EFD, o mesmo valor por produto. Quem corrigiu um deles não recebe o outro por cima, ou contaria duas vezes.
    private static bool EhOMesmoDado(Grupo dela, Grupo novo)
    {
        if (Familia(dela.Id) == Familia(novo.Id))
        {
            return true;
        }
        if (!EhDeArquivo(dela.Id) || !EhDeArquivo(novo.Id) || dela.Area != novo.Area || dela.Id[..3] == novo.Id[..3])
        {
            return false;
        }
        return dela.Area == Area.Compras || (dela.Operacao.Tipo == novo.Operacao.Tipo && (dela.Area == Area.Vendas || dela.Operacao.Produto == novo.Operacao.Produto));
    }

    /// <summary>O estoque que veio da planilha toma o lugar do que havia. Devolve o que dizer à pessoa.</summary>
    public string ColarEstoque(string texto)
    {
        var (linhas, avisos) = Colagem.Ler(texto, OndeColar.Estoque);
        return linhas.Count > 0 ? Colagem.Juntar(TrazerEstoque(linhas, trocar: true), avisos)
            : avisos.Count > 0 ? avisos[0] : "Copie as linhas no Excel antes: nome, código e custo de cada item.";
    }

    /// <summary>O que a janela da planilha precisa saber do estoque. O NCM diz o que dá crédito.</summary>
    public ListaDaPlanilha EstoqueDaPlanilha() => new(OndeColar.Estoque, "Estoque da planilha", "item", "itens", Inventario.Count, (linhas, trocar) =>
    {
        EmDia();
        var recado = TrazerEstoque(linhas, trocar);
        EmDia();
        return recado;
    })
    {
        Colar = ColarEstoque,
    };

    private string TrazerEstoque(IReadOnlyList<LinhaColada> linhas, bool trocar)
    {
        var ficam = trocar ? [] : Inventario.Select(i => i.Item).ToList();
        var cabem = linhas.Take(GruposVM.Maximo - ficam.Count).ToList();
        // Na planilha do estoque, a alíquota é a de PIS e Cofins: zero quer dizer que não há o que devolver.
        // Com o NCM, a lei decide: o monofásico entra mesmo com zero, que é a alíquota da revenda.
        bool Fora(LinhaColada l) => EstoqueDeAbertura.Compra(l.Codigo, _tabelas) switch
        {
            CompraDoItem.SemImposto or CompraDoItem.BebidaFria or CompraDoItem.TalvezBebidaFria => true,
            CompraDoItem.Monofasica => false,
            _ => l.Aliquota == 0,
        };
        TrocarInventario([.. ficam, .. cabem.Select(l => new ItemDoInventario(l.Nome.Length > 0 ? l.Nome : l.Codigo ?? "Sem nome", l.Codigo, l.Valor, Fora(l)))]);
        var recado = Colagem.Recado(cabem.Count, cabem.Sum(l => l.Valor));
        return linhas.Count > cabem.Count ? $"{recado} As outras {linhas.Count - cabem.Count} não couberam: o limite é {GruposVM.Maximo}." : recado;
    }

    /// <summary>Volta a valer o total, que passa a ser o da lista.</summary>
    public void ApagarInventario()
    {
        var total = Inventario.Where(i => !i.Fora).Sum(i => i.Item.Valor);
        TrocarInventario([]);
        Estoque = FormatoBr.Numero(total);
    }

    private ItemDoEstoqueVM ItemNaTela(ItemDoInventario item) =>
        new(item, EstoqueDeAbertura.NuncaEntra(EstoqueDeAbertura.Compra(item.Codigo, _tabelas)), () => Mexer(""));

    private void TrocarInventario(IReadOnlyList<ItemDoInventario> itens)
    {
        Inventario = [.. itens.Select(ItemNaTela)];
        Mexer("");
        Avisar();
    }

    public string ParaSalvar()
    {
        EmDia();
        return ArquivoDaEmpresa.Escrever(ParaGuardar()!);
    }

    public void Salvou(string caminho)
    {
        (_documento.Caminho, _documento.Salvo) = (caminho, ParaGuardar());
        Avisar();
    }

    public void Desfazer()
    {
        EmDia();
        Restaurar(_certa ? _historico.Desfazer() : _historico.Atual);
    }

    public void Refazer()
    {
        EmDia();
        Restaurar(_historico.Refazer());
    }

    /// <summary>Refaz a conta se alguma coisa mudou. Falso com campo errado: a anterior continua.</summary>
    public bool EmDia()
    {
        if (Dados is null)
        {
            return true;
        }
        if (!LerDigitado())
        {
            return false;
        }
        if (!Feita)
        {
            Terminou(_campo);
        }
        return true;
    }

    /// <summary>
    /// Faz fora da linha da janela a conta que o próximo <see cref="EmDia"/> vai pedir: com lista grande, é o que demora.
    /// Quem mexer enquanto isso fica com a conta da pausa seguinte.
    /// </summary>
    public async Task Adiantar()
    {
        if (Dados is null || !LerDigitado() || Feita)
        {
            return;
        }
        var contas = new ContasDaEmpresa(Dados, Hipoteses.Atual, _tabelas);
        await Task.Run(contas.Adiantar);
        _adiantadas = contas;
    }

    private bool Feita => Contas is { } c && ReferenceEquals(c.Empresa, Dados) && c.Hipoteses == Hipoteses.Atual;

    private bool LerDigitado()
    {
        if (_mexeu)
        {
            _mexeu = false;
            var nova = Montar();
            _certa = nova is not null;
            if (nova is not null)
            {
                Dados = nova;
            }
            Avisar(nameof(Erros));
            Avisar(nameof(ReceitaSuposta));
        }
        return _certa && Hipoteses.Erro.Length == 0;
    }

    internal void Mexer(string campo)
    {
        if (!_usando)
        {
            (_mexeu, _campo) = (true, campo);
            Mudou?.Invoke();
        }
    }

    internal HashSet<string> TodosOsIds() => [.. (Dados?.Grupos ?? []).Concat(Listas.SelectMany(l => l.Itens).Select(i => i.Grupo)).Select(g => g.Id)];

    private EmpresaSalva? ParaGuardar() => Dados is null ? null : new(Dados, Hipoteses.Atual);

    private DadosDaEmpresa? Montar()
    {
        _erros = [];
        decimal Ler(string campo, decimal maximo, string passou)
        {
            var texto = _textos[campo].Trim();
            var valor = texto.Length == 0 ? 0 : FormatoBr.Ler(texto);
            if (valor is null)
            {
                _erros[campo] = FormularioVM.NaoEntendi;
            }
            else if (valor is < 0 || valor > maximo)
            {
                _erros[campo] = valor < 0 ? "Use valores positivos." : passou;
            }
            return valor ?? 0;
        }
        const string grande = "Esse valor é grande demais.";
        decimal? Opcional(string campo, decimal minimo, decimal maximo, string passou)
        {
            var texto = _textos.GetValueOrDefault(campo, "").Trim();
            if (texto.Length == 0)
            {
                return null;
            }
            var valor = FormatoBr.Ler(texto);
            if (valor is null)
            {
                _erros[campo] = FormularioVM.NaoEntendi;
            }
            else if (valor < minimo || valor > maximo)
            {
                _erros[campo] = valor < 0 ? "Use valores positivos." : passou;
            }
            return valor;
        }
        var nome = Nome.Trim();
        if (nome.Length == 0)
        {
            _erros[nameof(Nome)] = "Dê um nome à empresa.";
        }
        var receita = NoSimples ? Ler(nameof(Receita12Meses), Validador.LimiteDoSimples, "O Simples vai até R$ 4.800.000,00 em 12 meses.") : 0;
        var paraComparar = NoSimples ? 0 : Ler(nameof(ReceitaParaComparar), MaiorValor, grande);
        // Desativado, o campo não trava a conta: vale o que já estava guardado.
        var repasse = NoSimples ? Dados!.RepasseDosFornecedores : Ler(nameof(Repasse), 100, "Vai de 0% a 100%.");
        var estoque = Ler(nameof(Estoque), MaiorValor, grande);
        var dias = Ler(nameof(DiasParaReceber), 3650, "O prazo vai até 3.650 dias.");
        if (dias != decimal.Truncate(dias))
        {
            _erros[nameof(DiasParaReceber)] = "Use dias inteiros.";
        }
        var outras = Ler(nameof(OutrasDespesas), MaiorValor, grande);
        var lucro = Opcional(nameof(LucroAnual), -MaiorValor, MaiorValor, grande);
        var folha = Opcional(nameof(FolhaAnual), 0, MaiorValor, grande);
        var proLabore = Opcional(nameof(ProLaboreAnual), 0, MaiorValor, grande);
        var rat = Opcional(nameof(RatFap), 0, 100, "Vai de 0% a 100%.");
        var terceiros = Opcional(nameof(Terceiros), 0, 100, "Vai de 0% a 100%.");
        if (_apropriacao is { } pedido && !EstoqueDeAbertura.NoPrazo(pedido))
        {
            _erros[nameof(MesDoPedido)] = EstoqueDeAbertura.ForaDoPrazo;
        }
        // Todas guardam o que está certo, mesmo que uma delas tenha erro.
        var guardou = Listas.Select(l => l.Guardar(Hipoteses.Atual)).ToList();
        if (_erros.Count > 0 || guardou.Contains(false))
        {
            return null;
        }

        var antes = Dados!;
        var nova = (antes with
        {
            Nome = nome,
            Regime = Regime,
            Simples = NoSimples ? new(Anexo, receita, antes.Simples?.ReceitaDoMes ?? 0) : null,
            PorForaDoDas = NoSimples && PorForaDoDas,
            // Sem as duas respostas, nada vai ao arquivo. Quem passa para o Simples guarda o que já respondeu.
            SimplesParaComparar = NoSimples ? antes.SimplesParaComparar
                : _anexoParaComparar > 0 && paraComparar > 0 ? new((AnexoSimples)(_anexoParaComparar - 1), paraComparar, 0) : null,
            RepasseDosFornecedores = repasse,
            Encargos = Respostas(antes.Encargos),
            Estoque = TemInventario ? EstoqueComCredito : estoque,
            ApropriacaoDoEstoque = _apropriacao,
            DiasParaReceber = (int)dias,
            OutrasDespesas = outras,
            Inventario = [.. Inventario.Select(i => i.Item)],
            PapeisNosMonofasicos = _papeis,
            PapeisDosFornecedores = _fornecedores,
            Grupos = [.. Listas.SelectMany(l => l.Itens).Select(i => i.Grupo)],
        }).ComEstado(Uf, _tabelas);
        if ((nova.Uf, nova.Regime, nova.Simples, nova.PorForaDoDas) != (antes.Uf, antes.Regime, antes.Simples, antes.PorForaDoDas)
            || !ReferenceEquals(nova.PapeisNosMonofasicos, antes.PapeisNosMonofasicos)
            || !ReferenceEquals(nova.PapeisDosFornecedores, antes.PapeisDosFornecedores))
        {
            Dados = nova;
            var daEmpresa = nova.Grupos.ToDictionary(g => g.Id);
            foreach (var item in Listas.SelectMany(l => l.Itens))
            {
                item.Grupo = daEmpresa[item.Grupo.Id];
            }
            foreach (var lista in Listas)
            {
                lista.Recarregar();
            }
        }
        return nova;

        // Sem nenhuma resposta, nada vai ao arquivo. O lucro de outro regime fica guardado até alguém digitar o novo.
        EncargosParaComparar? Respostas(EncargosParaComparar? guardadas)
        {
            var (doLucro, regimeDoLucro) = lucro is { } l ? (lucro, (RegimeVendedor?)Regime)
                : guardadas?.RegimeDoLucro is { } g && g != Regime ? (guardadas.LucroAnual, g) : (null, null);
            var respostas = new EncargosParaComparar
            {
                LucroAnual = doLucro,
                RegimeDoLucro = regimeDoLucro,
                FolhaAnual = folha,
                ProLaboreAnual = proLabore,
                RatFap = rat,
                Terceiros = terceiros,
                Desonerada = _desonerada ? true : null,
                ProfissaoRegulamentada = _profissao == 0 ? null : _profissao == 1,
                // A resposta única da 2.11.0 não tem mais caixa: fica como estava, e vale para o serviço sem resposta própria.
                AtividadeDoServico = guardadas?.AtividadeDoServico,
            };
            return respostas == new EncargosParaComparar() ? null : respostas;
        }
    }

    private void Usar(EmpresaSalva? salva, DocumentoDaEmpresa documento)
    {
        _usando = true;
        (_documento, _mexeu, _certa, _erros, Dados, Contas) = (documento, false, true, [], salva?.Empresa, null);
        (_papeis, _fornecedores) = (salva?.Empresa.PapeisNosMonofasicos, salva?.Empresa.PapeisDosFornecedores);
        if (salva is not null)
        {
            var e = salva.Empresa;
            Hipoteses.Atual = salva.Hipoteses;
            (_regime, _uf, _porFora, _anexo) = (e.Regime, e.Uf, e.PorForaDoDas, e.Simples?.Anexo ?? AnexoSimples.I);
            _apropriacao = e.ApropriacaoDoEstoque;
            _textos[nameof(Nome)] = e.Nome;
            _textos[nameof(Receita12Meses)] = FormatoBr.Numero(e.Simples?.Receita12Meses ?? 600_000);
            _anexoParaComparar = e.SimplesParaComparar is { } s ? (int)s.Anexo + 1 : 0;
            var g = e.Encargos;
            static string Escrito(decimal? valor, Func<decimal, string> formato) => valor is { } v ? formato(v) : "";
            _textos[nameof(LucroAnual)] = g?.RegimeDoLucro == e.Regime ? Escrito(g.LucroAnual, FormatoBr.Numero) : "";
            _textos[nameof(FolhaAnual)] = Escrito(g?.FolhaAnual, FormatoBr.Numero);
            _textos[nameof(ProLaboreAnual)] = Escrito(g?.ProLaboreAnual, FormatoBr.Numero);
            _textos[nameof(RatFap)] = Escrito(g?.RatFap, FormatoBr.Aliquota);
            _textos[nameof(Terceiros)] = Escrito(g?.Terceiros, FormatoBr.Aliquota);
            _desonerada = g?.Desonerada == true;
            _profissao = g?.ProfissaoRegulamentada switch { true => 1, false => 2, null => 0 };
            _textos[nameof(ReceitaParaComparar)] = e.SimplesParaComparar is { } r ? FormatoBr.Numero(r.Receita12Meses) : "";
            _textos[nameof(Repasse)] = FormatoBr.Aliquota(e.RepasseDosFornecedores);
            _textos[nameof(Estoque)] = e.Estoque == 0 ? "" : FormatoBr.Numero(e.Estoque);
            _textos[nameof(DiasParaReceber)] = e.DiasParaReceber == 0 ? "" : $"{e.DiasParaReceber}";
            _textos[nameof(OutrasDespesas)] = e.OutrasDespesas == 0 ? "" : FormatoBr.Numero(e.OutrasDespesas);
        }
        Inventario = [.. (salva?.Empresa.Inventario ?? []).Select(ItemNaTela)];
        foreach (var lista in Listas)
        {
            lista.Usar(salva?.Empresa.Grupos.Where(g => lista.Areas.Contains(g.Area)) ?? []);
        }
        _usando = false;
    }

    private void Restaurar(EstadoDaEmpresa? estado)
    {
        if (estado is not null)
        {
            Usar(estado.Empresa, estado.Documento);
            Terminou("");
        }
    }

    private void Terminou(string campo)
    {
        Contas = Dados is null ? null
            : _adiantadas is { } a && ReferenceEquals(a.Empresa, Dados) && a.Hipoteses == Hipoteses.Atual ? a
            : new(Dados, Hipoteses.Atual, _tabelas);
        _adiantadas = null;
        Hipoteses.RevendeMonofasicos = Contas?.Resultado.Avisos.Any(a => a.Codigo == "monofasico-revenda") == true;
        PerguntarOsPapeis();
        PerguntarOsFornecedores();
        PerguntarAsPresuncoes();
        _historico.Guardar(new(ParaGuardar(), _documento), campo, _relogio());
        Avisar();
        Calculou?.Invoke();
    }

    // Com os mesmos tipos, as caixas continuam as mesmas: trocá-las no meio da escolha tiraria o foco.
    private void PerguntarOsPapeis()
    {
        var perguntas = Dados is null ? [] : PapeisDaEmpresa.Perguntas(Dados, _tabelas);
        if (!perguntas.Select(p => p.Tipo).SequenceEqual(Monofasicos.Select(m => m.Tipo)))
        {
            Monofasicos = [.. perguntas.Select(p => new PapelNoMonofasicoVM(p, ResponderPapel))];
            return;
        }
        foreach (var (caixa, pergunta) in Monofasicos.Zip(perguntas))
        {
            caixa.Mostrar(pergunta.Resposta);
        }
    }

    private void PerguntarOsFornecedores()
    {
        var perguntas = Dados is null ? [] : PapeisDaEmpresa.PerguntasDosFornecedores(Dados, _tabelas);
        if (!perguntas.Select(p => p.Tipo).SequenceEqual(FornecedoresMonofasicos.Select(m => m.Tipo)))
        {
            FornecedoresMonofasicos = [.. perguntas.Select(p => new FornecedorNoMonofasicoVM(p, ResponderFornecedor))];
            return;
        }
        foreach (var (caixa, pergunta) in FornecedoresMonofasicos.Zip(perguntas))
        {
            caixa.Mostrar(pergunta.Resposta);
        }
    }

    private void PerguntarAsPresuncoes()
    {
        List<Grupo> vendas = [.. (Dados?.Grupos ?? []).Where(g => g.Area == Area.Vendas && (g.Operacao.Tipo == TipoOperacao.Servico || EncargosDoRegime.PodeSerCombustivel(g)))];
        var antiga = Dados?.Encargos?.AtividadeDoServico;
        var iguais = vendas.Select(g => (g.Id, g.Nome, g.Operacao.Tipo, antiga)).SequenceEqual(Presuncoes.Select(p => (p.Id, p.Nome, p.Tipo, p.RespostaAntiga)));
        if (!iguais)
        {
            Presuncoes = [.. vendas.Select(g => new PresuncaoDaVendaVM(g, antiga, ResponderPresuncao))];
            return;
        }
        foreach (var (caixa, venda) in Presuncoes.Zip(vendas))
        {
            caixa.Mostrar(venda);
        }
    }

    private void ResponderPresuncao(string grupo, Presuncao? resposta)
    {
        var item = Vendas.Itens.First(i => i.Grupo.Id == grupo);
        item.Grupo = item.Grupo with { Presuncao = resposta };
        Mexer("");
    }

    private void ResponderFornecedor(string tipo, RespostaDoFornecedor resposta)
    {
        _fornecedores = PapeisDaEmpresa.ResponderFornecedor(_fornecedores, tipo, resposta);
        Mexer("");
    }

    private void ResponderPapel(string tipo, RespostaDoPapel resposta)
    {
        _papeis = PapeisDaEmpresa.Responder(_papeis, tipo, resposta);
        Mexer("");
    }

    private string Texto([CallerMemberName] string campo = "") => _textos.GetValueOrDefault(campo, "");

    private void Digitar(string valor, [CallerMemberName] string campo = "")
    {
        if (valor != Texto(campo))
        {
            _textos[campo] = valor;
            Avisar(campo);
            Mexer(campo);
        }
    }

    private void Escolher<T>(ref T campo, T valor)
    {
        if (!EqualityComparer<T>.Default.Equals(campo, valor))
        {
            campo = valor;
            Mexer("");
            Avisar();
        }
    }
}

/// <summary>Uma caixa da página dos regimes: a atividade de uma venda, para a presunção do Lucro Presumido.</summary>
/// <param name="respostaAntiga">A resposta única da 2.11.0, que vale para o serviço sem resposta própria.</param>
public sealed class PresuncaoDaVendaVM(Grupo grupo, AtividadeDoServico? respostaAntiga, Action<string, Presuncao?> responder) : Observavel
{
    private int _resposta = Valor(grupo);

    public string Id { get; } = grupo.Id;

    public string Nome { get; } = grupo.Nome;

    public TipoOperacao Tipo { get; } = grupo.Operacao.Tipo;

    public AtividadeDoServico? RespostaAntiga { get; } = respostaAntiga;

    public string NomeNoLeitor => Tipo == TipoOperacao.Servico ? $"Atividade do serviço {Nome}" : $"{Nome} é combustível para consumo?";

    public IReadOnlyList<Opcao<int>> Opcoes { get; } = grupo.Operacao.Tipo == TipoOperacao.Servico
        ? [new(0, SemRespostaPropria(respostaAntiga)), Opcao(Presuncao.Servico, "Serviço em geral"), Opcao(Presuncao.Carga, "Transporte de carga"),
            Opcao(Presuncao.Passageiros, "Transporte de passageiros"), Opcao(Presuncao.Hospitalar, "Hospitalar e diagnóstico"),
            Opcao(Presuncao.Construcao, "Construção com todo o material")]
        : [new(0, "Sem resposta"), Opcao(Presuncao.Combustivel, "Combustível para consumo"), Opcao(Presuncao.Mercadoria, "Não é combustível")];

    /// <summary>Zero é sem resposta.</summary>
    public int? Resposta
    {
        get => _resposta;
        set
        {
            // A lista, ao sair da tela, devolve nulo.
            if (value is { } nova && Mudar(ref _resposta, nova))
            {
                responder(Id, nova == 0 ? null : (Presuncao)(nova - 1));
            }
        }
    }

    internal void Mostrar(Grupo venda) => Mudar(ref _resposta, Valor(venda), nameof(Resposta));

    private static int Valor(Grupo g) => g.Presuncao is { } p && EncargosDoRegime.Cabe(p, g) ? (int)p + 1 : 0;

    private static Opcao<int> Opcao(Presuncao p, string nome) => new((int)p + 1, nome);

    // Sem resposta própria a conta usa a antiga, e a caixa diz qual é.
    private static string SemRespostaPropria(AtividadeDoServico? antiga) => antiga switch
    {
        AtividadeDoServico.Geral => "Como antes: serviço em geral",
        AtividadeDoServico.Carga => "Como antes: transporte de carga",
        AtividadeDoServico.Passageiros => "Como antes: passageiros",
        AtividadeDoServico.Hospitalar => "Como antes: hospitalar",
        _ => "Sem resposta",
    };
}

/// <summary>Uma caixa da empresa: o que ela é num tipo de monofásico.</summary>
public sealed class PapelNoMonofasicoVM(PerguntaDoPapel pergunta, Action<string, RespostaDoPapel> responder) : Observavel
{
    private RespostaDoPapel _resposta = pergunta.Resposta;

    public string Tipo => pergunta.Tipo;

    public string Nome => pergunta.Nome;

    public string NomeNoLeitor => $"O que a empresa é em {pergunta.Nome}";

    public RespostaDoPapel Resposta
    {
        get => _resposta;
        set
        {
            if (Mudar(ref _resposta, value))
            {
                responder(Tipo, value);
            }
        }
    }

    internal void Mostrar(RespostaDoPapel resposta) => Mudar(ref _resposta, resposta, nameof(Resposta));
}

/// <summary>Uma caixa da empresa: o que o fornecedor é num tipo de monofásico.</summary>
public sealed class FornecedorNoMonofasicoVM(PerguntaDoFornecedor pergunta, Action<string, RespostaDoFornecedor> responder) : Observavel
{
    private RespostaDoFornecedor _resposta = pergunta.Resposta;

    public string Tipo => pergunta.Tipo;

    public string Nome => pergunta.Nome;

    public string NomeNoLeitor => $"O que o fornecedor é em {pergunta.Nome}";

    public IReadOnlyList<Opcao<RespostaDoFornecedor>> Opcoes { get; } = [.. pergunta.Opcoes.Select(o => new Opcao<RespostaDoFornecedor>(o, o switch
    {
        RespostaDoFornecedor.Revende => "Revende",
        RespostaDoFornecedor.FabricaOuImporta => "Fabrica ou importa",
        RespostaDoFornecedor.Fabrica => "Fabrica",
        RespostaDoFornecedor.Importa => "Importa",
        RespostaDoFornecedor.Atacado => "Atacado",
        RespostaDoFornecedor.Varejo => "Varejo",
        _ => "Não sei",
    }))];

    public RespostaDoFornecedor Resposta
    {
        get => _resposta;
        set
        {
            if (Mudar(ref _resposta, value))
            {
                responder(Tipo, value);
            }
        }
    }

    internal void Mostrar(RespostaDoFornecedor resposta) => Mudar(ref _resposta, resposta, nameof(Resposta));
}
