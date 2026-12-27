using System.Collections.ObjectModel;
using Simulador.App.Base;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>Uma proposta, como a pessoa a digita.</summary>
public sealed class PropostaVM(Action mudou) : Observavel
{
    private string _letra = "", _nome = "", _preco = "", _icms = "", _receita = "600.000,00";
    private RegimeVendedor _regime;
    private AnexoSimples _anexo;
    private bool _porFora, _podeTirar;

    /// <summary>É o que o leitor de tela diz da linha da lista.</summary>
    public override string ToString() => Titulo;

    public static IReadOnlyList<Opcao<AnexoSimples>> Anexos { get; } =
    [
        new(AnexoSimples.I, "I, comércio"), new(AnexoSimples.II, "II, indústria"), new(AnexoSimples.III, "III, serviços"),
        new(AnexoSimples.IV, "IV, sem a CPP"), new(AnexoSimples.V, "V, serviços técnicos"),
    ];

    public string Letra
    {
        get => _letra;
        set
        {
            if (_letra != value)
            {
                _letra = value;
                Avisar();
            }
        }
    }

    public string Titulo => $"Proposta {Letra}";

    /// <summary>O nome que a pessoa deu ou, sem ele, a letra.</summary>
    public string Rotulo => Nome.Trim() is { Length: > 0 } nome ? nome : Letra;

    public string Nome { get => _nome; set => Trocar(ref _nome, value); }

    public string Preco { get => _preco; set => Trocar(ref _preco, value); }

    public string Icms { get => _icms; set => Trocar(ref _icms, value); }

    public string Receita12Meses { get => _receita; set => Trocar(ref _receita, value); }

    public RegimeVendedor Regime { get => _regime; set => Trocar(ref _regime, value); }

    public AnexoSimples Anexo { get => _anexo; set => Trocar(ref _anexo, value); }

    public bool PorFora { get => _porFora; set => Trocar(ref _porFora, value); }

    public bool NoSimples => Regime == RegimeVendedor.SimplesNacional;

    /// <summary>Falso no serviço que paga ISS.</summary>
    public bool ComIcms { get; init; } = true;

    /// <summary>Quem está no Simples paga o ICMS pelo DAS.</summary>
    public bool VerIcms => ComIcms && !NoSimples;

    public bool PodeTirar { get => _podeTirar; set => Mudar(ref _podeTirar, value); }

    public ErrosDoFormulario Erros { get; private set; } = new([]);

    /// <summary>"Preço na nota da B".</summary>
    internal IEnumerable<string> CamposErrados => Erros.Campos.Select(c => $"{(c == FormularioVM.NomesDosCampos["Valor"] ? "Preço na nota" : c)} da {Letra}");

    /// <summary>A proposta pronta para o motor, ou nulo quando algum campo está errado.</summary>
    internal Proposta? Montar(Operacao modelo, Hipoteses h)
    {
        var erros = new Dictionary<string, string>();
        decimal Ler(string campo, string texto)
        {
            if (texto.Trim().Length == 0)
            {
                return 0;
            }
            if (FormatoBr.Ler(texto) is { } numero)
            {
                return numero;
            }
            erros[campo] = FormularioVM.NaoEntendi;
            return 0;
        }
        // A receita do mês não muda o preço. Está aqui só porque o validador a pede.
        var simples = NoSimples ? new DadosDoSimples(Anexo, Ler("Receita12Meses", Receita12Meses), 0) : null;
        var proposta = new Proposta(Letra, Regime, Ler("Valor", Preco), VerIcms ? Ler("Icms", Icms) : 0, simples, NoSimples && PorFora);
        var venda = modelo with { Valor = proposta.PrecoNaNota, Vendedor = Regime, Hoje = modelo.Hoje with { Icms = proposta.Icms }, Simples = simples };
        foreach (var erro in Validador.Validar(venda, h).Where(e => e.Campo != "Cenario"))
        {
            erros.TryAdd(erro.Campo, erro.Texto);
        }
        if (simples?.Receita12Meses > SimplesNacional.Sublimite)
        {
            erros.TryAdd("Receita12Meses", "Acima de R$ 3.600.000,00, o ICMS sai do DAS, e esta conta não cobre.");
        }
        Erros = new(erros);
        Avisar(nameof(Erros));
        return erros.Count > 0 ? null : proposta;
    }

    private void Trocar<T>(ref T campo, T valor)
    {
        if (!EqualityComparer<T>.Default.Equals(campo, valor))
        {
            campo = valor;
            Avisar();
            mudou();
        }
    }
}

/// <summary>De quem sai mais barato comprar, depois do crédito.</summary>
public sealed class FornecedoresVM(SimuladorVM venda, TabelasEmbutidas tabelas) : FerramentaVM(venda, tabelas)
{
    private Operacao _modelo = null!;
    private Dictionary<string, string> _rotulos = [];
    private IReadOnlyList<CustoDaProposta> _custos = [];
    private string? _falta;
    private DateOnly _inicio;
    private TipoComprador _comprador = TipoComprador.LucroReal;
    private bool _revende = true;

    /// <summary>Os regimes de quem compra. O consumidor e o governo não comparam crédito.</summary>
    public static IReadOnlyList<Opcao<TipoComprador>> Compradores { get; } =
        [.. FormularioVM.Compradores.Where(c => c.Valor is TipoComprador.LucroReal or TipoComprador.LucroPresumido or TipoComprador.SimplesNacional)];

    public ObservableCollection<PropostaVM> Propostas { get; } = [];

    public TipoComprador Comprador { get => _comprador; set => Escolher(ref _comprador, value); }

    public bool Revende { get => _revende; set => Escolher(ref _revende, value); }

    public bool PodeAdicionar => Propostas.Count < CompararFornecedores.Maximo;

    public bool PodeTirar => Propostas.Count > CompararFornecedores.Minimo;

    /// <summary>O que se compra é o que está na venda aberta.</summary>
    public string OQueSeCompra { get; private set; } = "";

    private const string Premissa = "A conta mantém o preço na nota de cada proposta em todos os períodos.";

    private const string Exclusoes = "Não entram IPI, redução de base do ICMS, FCP nem a alíquota de produto importado.";

    protected override string Ressalva => $"{Premissa} {Exclusoes}";

    private string _creditoQueFalta = "";

    public override string Limite => $"{Premissa} Não olha prazo, qualidade nem frete cobrado à parte. {Exclusoes}"
        + (_creditoQueFalta.Length > 0 ? $" {_creditoQueFalta}" : "")
        + (Comprador == TipoComprador.SimplesNacional ? " Quem está no Simples não toma crédito: o custo é o preço." : Revende ? "" : " Compra para uso próprio não dá crédito de ICMS.");

    protected override IReadOnlyList<string> CamposErrados => [.. Propostas.SelectMany(p => p.CamposErrados)];

    protected override IReadOnlyList<string> PeriodosDaConta => [.. _custos.Select(c => c.Periodo).Distinct().Skip(1)];

    protected override IReadOnlyList<(string Id, string Nome)> DonasDaConta => [.. _rotulos.Select(r => (r.Key, r.Value))];

    public void Adicionar()
    {
        if (PodeAdicionar)
        {
            Propostas.Add(Nova(RegimeVendedor.LucroPresumido, Propostas[0].Preco, Propostas[0].Icms));
            Contar();
        }
    }

    public void Tirar(PropostaVM proposta)
    {
        if (PodeTirar && Propostas.Remove(proposta))
        {
            Contar();
        }
    }

    protected override void Partir(Caso venda, Caso? antes)
    {
        var op = venda.Operacao;
        var servico = op.Tipo == TipoOperacao.Servico;
        var pagaIss = servico && op.SemIss is null;
        // Quem compra é quem vende na venda aberta, no estado dele, e o produto é o mesmo.
        _modelo = op with
        {
            Frete = 0,
            Seguro = 0,
            Outras = 0,
            Desconto = 0,
            Destino = op.Origem,
            Papel = PapelDoVendedor.Revende,
            ProdutoImportado = false,
            Hoje = op.Hoje with { IcmsInterestadual = null, Fcp = 0, Ipi = 0, ReducaoDaBase = 0, Iss = pagaIss && op.Hoje.Iss == 0 ? 5 : op.Hoje.Iss },
        };
        var nome = op.Produto is { } codigo ? Tabelas.Busca.PorCodigo(codigo, op.CategoriaDoSeletivo, op.Classificacao)?.Nome : null;
        OQueSeCompra = $"{nome ?? (servico ? "Serviço" : "Mercadoria")}, com {FormularioVM.Resumir(Tabelas.Classificacao(op.Classificacao), null)}{(pagaIss ? $" e ISS de {FormatoBr.Porcento(_modelo.Hoje.Iss)}" : "")}";
        _comprador = op.Vendedor switch
        {
            RegimeVendedor.LucroReal => TipoComprador.LucroReal,
            RegimeVendedor.LucroPresumido => TipoComprador.LucroPresumido,
            _ => TipoComprador.SimplesNacional,
        };
        var icms = FormatoBr.Aliquota(servico ? Tabelas.IcmsDoServico(op.Produto, op.Origem, op.Origem).Icms : Tabelas.IcmsInterno(op.Origem).Valor);
        var preco = FormatoBr.Numero(op.ValorDaOperacao);
        Propostas.Clear();
        Propostas.Add(Nova(RegimeVendedor.LucroReal, preco, icms));
        Propostas.Add(Nova(RegimeVendedor.SimplesNacional, preco, icms));
        Contar();
    }

    protected override bool Refazer(Caso venda)
    {
        var modelo = _modelo with { Comprador = Comprador, CompradorRevende = Revende };
        // Sem parar na primeira: cada campo errado mostra o seu erro.
        Proposta?[] propostas = [.. Propostas.Select(p => p.Montar(modelo, venda.Hipoteses))];
        if (propostas.Contains(null))
        {
            return false;
        }
        _rotulos = Propostas.ToDictionary(p => p.Letra, p => p.Rotulo);
        _custos = CompararFornecedores.Calcular(modelo, propostas!, venda.Hipoteses, Tabelas);
        _creditoQueFalta = CompararFornecedores.CreditoQueFalta(modelo, propostas!, venda.Hipoteses, Tabelas);
        _inicio = venda.Hipoteses.InicioDaCobranca;
        _falta = CompararFornecedores.Falta(modelo, propostas!, venda.Hipoteses, Tabelas);
        return true;
    }

    protected override IReadOnlyList<LinhaDeMemoria> MemoriaDe(string periodo, string dona) => _custos.First(c => c.Periodo == periodo && c.Proposta.Nome == dona).Memoria;

    protected override Mostrado Mostrar()
    {
        if (_falta is not null)
        {
            return new("Falta uma resposta sobre este produto para comparar.", $"{_falta} A resposta é a da venda aberta, e dá também para escolher a alíquota lá, em PIS e Cofins.");
        }
        var porPeriodo = _custos.GroupBy(c => c.Periodo).ToDictionary(g => g.Key, g => g.ToList());
        var agora = porPeriodo[Periodos.Count == 0 ? CalculoHoje.Id : Periodo].OrderBy(c => c.Custo).ToList();
        var menor = agora[0];
        var quando = Periodos.Count == 0 ? "Hoje" : "Em " + Quando(menor.Periodo, menor.Situacao);
        var iguais = agora.Where(c => c.Custo == menor.Custo).ToList();
        var resposta = iguais.Count > 1
            ? $"{quando}, as propostas {Textos.Lista([.. iguais.Select(Nome)])} custam o mesmo: {FormatoBr.Reais(menor.Custo)} depois do crédito."
            : $"{quando}, a proposta {Nome(menor)} sai mais barata: {FormatoBr.Reais(menor.Custo)} depois do crédito, contra {FormatoBr.Reais(agora[1].Custo)}{(agora.Count > 2 ? $" da {Nome(agora[1])}" : "")}.";
        List<string> apoio = [];
        if (agora.Count > iguais.Count)
        {
            apoio.Add($"Para empatar, {Textos.Lista([.. agora.Skip(iguais.Count).Select(p => $"a {Nome(p)} teria de vender por {FormatoBr.Reais(p.PrecoQueEmpata)}")])}.");
        }
        if (Periodos.Count == 0)
        {
            apoio.Add("A reforma ainda não tem conta para este produto.");
        }
        else if (PorQueOCreditoEMenor(agora) is { } motivo)
        {
            apoio.Add(motivo);
        }

        if (Periodos.Count > 0)
        {
            apoio.Add(AoLongoDosPeriodos());
        }

        LinhaDoQuadro Linha(string titulo, string letra, Func<CustoDaProposta, decimal> valor, string id, bool forte = false) =>
            new(titulo, [.. _custos.Where(c => c.Proposta.Nome == letra).Select(c => FormatoBr.Numero(valor(c)))], Forte: forte) { IdsDaMemoria = [id], Dona = letra };
        LinhaDoQuadro[] linhas =
        [
            .. _rotulos.Select(r => Linha($"Custo da {r.Value}", r.Key, c => c.Custo, "custo", true)),
            .. _rotulos.Select(r => Linha($"Crédito da {r.Value}", r.Key, c => c.Credito, "creditos")),
            .. _rotulos.Select(r => Linha($"{r.Value} empata por", r.Key, c => c.PrecoQueEmpata, "empate")),
        ];

        // O gráfico é de duas: a marcada contra a A. Com a A marcada, a B contra ela.
        const string a = "A";
        var outra = Dona is "" or a ? "B" : Dona;
        decimal Custo(string periodo, string letra) => porPeriodo[periodo].First(c => c.Proposta.Nome == letra).Custo;
        ValorDoPeriodo[] serie = [.. Periodos.Select(p => new ValorDoPeriodo(p, Custo(p, outra) - Custo(p, a), porPeriodo[p][0].Situacao == Situacao.Projecao))];
        var diferenca = serie.FirstOrDefault(v => v.Periodo == Periodo)?.Valor ?? 0;
        return new(resposta, string.Join(' ', apoio),
            UmQuadro("Proposta", [.. _custos.Where(c => c.Proposta.Nome == a).Select(c => (c.Periodo, c.Situacao))], linhas),
            serie.Length == 0 ? null : new(Medida.CustoDoComprador, $"Custo da {_rotulos[outra]} menos o da {_rotulos[a]}", diferenca, diferenca, 0, serie)
            {
                // Ao lado da linha só cabe a letra.
                Referencia = new(a, $"igual à {_rotulos[a]}", $"que a {_rotulos[a]}"),
            },
            $"A {_rotulos[a]} e a {_rotulos[outra]} custam o mesmo em todos os períodos.");
    }

    /// <summary>Quem vence em cada trecho: onde o nome muda é a virada.</summary>
    private string AoLongoDosPeriodos()
    {
        var trechos = CompararFornecedores.MaisBaratas(_custos);
        string Quem(TrechoDoMaisBarato x) => x.Propostas.Count == 1 ? $"a {_rotulos[x.Propostas[0]]}" : $"{Textos.Lista([.. x.Propostas.Select(l => _rotulos[l])])}, empatadas,";
        static string QuandoVence(TrechoDoMaisBarato x) => x.De == x.Ate
            ? (x.De == CalculoHoje.Id ? "hoje" : $"em {Textos.NaFrase(x.De)}")
            : $"de {Textos.NaFrase(x.De)} a {Textos.NaFrase(x.Ate)}";
        if (trechos is [var unico])
        {
            return unico.Propostas.Count == 1
                ? $"Em todos os períodos, a proposta {_rotulos[unico.Propostas[0]]} tem o menor custo."
                : $"Em todos os períodos, {Textos.Lista([.. unico.Propostas.Select(l => _rotulos[l])])} empatam no menor custo.";
        }
        return $"O menor custo muda ao longo dos períodos: {string.Join("; ", trechos.Select(x => $"{Quem(x)} {QuandoVence(x)}"))}.";
    }

    // Só na reforma: hoje o PIS e a Cofins de fornecedor do Simples seguem outra regra (LC 214, art. 47, § 9º, II).
    private string? PorQueOCreditoEMenor(IReadOnlyList<CustoDaProposta> agora)
    {
        if (Comprador is not (TipoComprador.LucroReal or TipoComprador.LucroPresumido)
            || Tabelas.Periodos(_inicio).First(p => p.Id == Periodo).EhTeste)
        {
            return null;
        }
        var noSimples = agora.Where(c => c.Proposta is { Regime: RegimeVendedor.SimplesNacional, PorForaDoDas: false }).Select(Nome).Order(StringComparer.Ordinal).ToList();
        return noSimples.Count switch
        {
            0 => null,
            1 => $"A {noSimples[0]} está no Simples: o crédito de CBS e IBS dela é só o que ela pagou dentro do DAS, bem menos que a alíquota cheia.",
            _ => $"{Textos.Lista(noSimples)} estão no Simples: o crédito de CBS e IBS delas é só o que pagaram dentro do DAS, bem menos que a alíquota cheia.",
        };
    }

    private string Nome(CustoDaProposta c) => _rotulos[c.Proposta.Nome];

    private PropostaVM Nova(RegimeVendedor regime, string preco, string icms) => new(Esperar)
    {
        ComIcms = _modelo.Tipo == TipoOperacao.Mercadoria || _modelo.SemIss == ServicoSemIss.Icms,
        Regime = regime,
        Preco = preco,
        Icms = icms,
        Anexo = _modelo.Tipo == TipoOperacao.Servico ? AnexoSimples.III : AnexoSimples.I,
    };

    private void Contar()
    {
        for (var i = 0; i < Propostas.Count; i++)
        {
            (Propostas[i].Letra, Propostas[i].PodeTirar) = ($"{(char)('A' + i)}", PodeTirar);
        }
        Avisar(nameof(PodeAdicionar));
        Avisar(nameof(PodeTirar));
        Esperar();
    }

    private void Escolher<T>(ref T campo, T valor)
    {
        if (!EqualityComparer<T>.Default.Equals(campo, valor))
        {
            campo = valor;
            Avisar();
            Esperar();
        }
    }
}
