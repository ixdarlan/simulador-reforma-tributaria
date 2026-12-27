using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>E se fosse diferente? A é a venda aberta, e B começa igual a ela.</summary>
public sealed class CompararVM : FerramentaVM
{
    private readonly FormularioVM _formulario;
    private readonly ComprasDaComparacaoVM _compras = new();
    private ComprasDaVenda _comprado = new(0, 0);
    private IReadOnlyList<DiferencaDoPeriodo> _linhas = [];
    private IReadOnlyList<Mudanca> _mudancas = [];
    private Caso _a = null!, _b = null!;
    private (Caso A, Caso B)? _salvo;

    public CompararVM(SimuladorVM venda, TabelasEmbutidas tabelas)
        : base(venda, tabelas, new HipotesesVM { EscolheOInicio = false })
    {
        _formulario = new(tabelas, titulo: "O que você vende em B") { Compras = _compras };
        _formulario.Mudou += _ => Esperar();
        _compras.Mudou += Esperar;
        Hipoteses.Mudou += _ => Esperar();
    }

    public override FormularioVM Formulario => _formulario;

    public override IReadOnlyList<Mudanca> Mudancas => _mudancas;

    public override string Limite => ComCompras
        ? "O programa não recomenda um regime: isso depende da folha e do lucro, que ele não vê. Não entram nesta conta: o crédito de compra de quem está no Simples, o de bebidas no atacado (pelo valor da nota), o de energia, aluguel e máquinas, e a anulação em venda isenta ou imune. "
            + "A compra entra como se pagasse CBS e IBS cheios: deixe fora a que tem alíquota zero na reforma." + SemCreditoDoProduto
        : OutroRegime
            ? "O programa não recomenda um regime: isso depende da folha, do lucro e dos créditos das compras, que esta conta só vê se você informar as compras."
            : "O programa não recomenda um regime: isso depende da folha e do lucro, que ele não vê.";

    /// <summary>Com regimes diferentes, o crédito das compras muda de um para o outro, e esta conta só vê a venda.</summary>
    private bool OutroRegime => _b is not null && _a.Operacao.Vendedor != _b.Operacao.Vendedor;

    private bool ComCompras => _comprado.ValorNasNotas > 0;

    /// <summary>A pessoa não marcou "Sem PIS e Cofins", e o produto já responde.</summary>
    private string SemCreditoDoProduto
    {
        get
        {
            if (!ComCompras || _comprado.SemPisCofins || _b is null)
            {
                return "";
            }
            var deA = CreditoDeEntrada.ProdutoSemCreditoDePisCofins(_a.Operacao, _a.Hipoteses, Tabelas);
            var deB = CreditoDeEntrada.ProdutoSemCreditoDePisCofins(_b.Operacao, _b.Hipoteses, Tabelas);
            var onde = deA && deB ? "" : deA ? " Em A." : " Em B.";
            return deA || deB
                ? " O produto é monofásico ou tem alíquota zero: a compra para revender não dá crédito de PIS e Cofins, mesmo sem marcar \"Sem PIS e Cofins\"." + onde
                : "";
        }
    }

    protected override string Ressalva => ComCompras ? "Crédito só das compras informadas, com o preço do fornecedor mantido. Fornecedor do Simples, bebidas no atacado, energia, aluguel e máquinas não entram." + SemCreditoDoProduto
        : OutroRegime ? "A diferença é só sobre a venda, antes dos créditos das compras." : "";

    public override string Acao => TemMudancas ? "Igualar a A" : "";

    public override string DicaDaAcao => "Desfaz as mudanças de B";

    /// <summary>O arquivo da comparação. Nulo enquanto ela não foi salva.</summary>
    public string? Caminho { get; private set; }

    /// <summary>B tem mudança que não está em arquivo nenhum.</summary>
    public bool FaltaSalvar => TemMudancas && _salvo != (_a, _b);

    protected override IReadOnlyList<string> CamposErrados => [.. _formulario.CamposErrados, .. _compras.CamposErrados];

    protected override IReadOnlyList<string> PeriodosDaConta => [.. _linhas.Skip(1).Select(l => l.Periodo)];

    protected override IReadOnlyList<(string Id, string Nome)> DonasDaConta => [("A", "Venda A"), ("B", "Venda B")];

    public override void Agir()
    {
        Venda.EmDia();
        Carregar(Venda.Caso);
        Calcular();
    }

    /// <summary>As duas vendas, para salvar.</summary>
    public string ParaSalvar() => ArquivoDeCaso.EscreverComparacao(_a, _b);

    public void Salvou(string caminho)
    {
        (_salvo, Caminho) = ((_a, _b), caminho);
        Avisar(nameof(FaltaSalvar));
    }

    /// <summary>Uma comparação guardada. A venda aberta já é a A dela.</summary>
    public void Abrir(Caso b, string caminho)
    {
        JaPartiuDe(Venda.Caso);
        Carregar(b);
        Calcular();
        Salvou(caminho);
    }

    protected override void Partir(Caso venda, Caso? antes)
    {
        if (antes is null)
        {
            _compras.Icms = FormatoBr.Aliquota(Tabelas.IcmsInterno(venda.Operacao.Origem).Valor);
        }
        // Quem já mexeu em B não perde o que fez porque A mudou.
        if (antes is null || (!TemMudancas && !Desatualizado))
        {
            Carregar(venda);
        }
    }

    protected override bool Refazer(Caso venda)
    {
        // Os períodos precisam casar. E a comparação é de imposto, não de quem fica com a diferença.
        var hipoteses = Hipoteses.Atual with { InicioDaCobranca = venda.Hipoteses.InicioDaCobranca, Preco = venda.Hipoteses.Preco };
        var comprado = _compras.Montar();
        if (_formulario.Montar(hipoteses) is not { } op || comprado is null || Hipoteses.Erro.Length > 0)
        {
            return false;
        }
        _comprado = comprado;
        (_a, _b) = (venda, new(op, hipoteses));
        Hipoteses.RevendeMonofasicos = Comparador.AvisosDaEmpresa(op, hipoteses, Tabelas).Any(a => a.Codigo == "monofasico-revenda");
        _linhas = CompararVendas.Calcular(_a.Operacao, _b.Operacao, _a.Hipoteses, _b.Hipoteses, Tabelas, _comprado);
        _mudancas = OQueMuda.Entre(_a, _b, Produto);
        return true;
    }

    protected override IReadOnlyList<LinhaDeMemoria> MemoriaDe(string periodo, string dona)
    {
        var linha = _linhas.First(l => l.Periodo == periodo);
        return (dona == "B" ? linha.B : linha.A).Memoria;
    }

    protected override Mostrado Mostrar()
    {
        if (_linhas.Count == 0)
        {
            var (lado, motivo) = Comparador.FaltaDoPisCofins(_a.Operacao, _a.Hipoteses, Tabelas) is { } deA
                ? ("A", deA)
                : ("B", Comparador.FaltaDoPisCofins(_b.Operacao, _b.Hipoteses, Tabelas)!);
            return new($"Falta uma resposta sobre a venda {lado} para comparar.", motivo);
        }
        static Situacao DasDuas(DiferencaDoPeriodo l) => l.A.Situacao > l.B.Situacao ? l.A.Situacao : l.B.Situacao;
        var hoje = _linhas[0];
        var agora = Periodos.Count == 0 ? hoje : _linhas.First(l => l.Periodo == Periodo);
        var (resposta, complemento) = ("B ainda é igual a A.", "A é a venda aberta. Mude em B o regime, o produto, o estado, o preço ou uma hipótese.");
        if (TemMudancas)
        {
            var oQue = ComCompras ? "de tributos a pagar" : "de tributos";
            resposta = OutroRegime || ComCompras
                ? $"Sobre esta venda, {(ComCompras ? $"com {FormatoBr.Reais(_comprado.ValorNasNotas)} em compras e o preço do fornecedor mantido, " : "")}hoje B tem {(hoje.Impostos == 0 ? "os mesmos tributos" + (ComCompras ? " a pagar" : "") : $"{FormatoBr.Reais(Math.Abs(hoje.Impostos))} {(hoje.Impostos > 0 ? "a mais" : "a menos")} {oQue}")} que A{(ComCompras ? "" : ", antes dos créditos das compras")}."
                : $"Hoje B paga {Contra(hoje.Impostos)} que A.";
            if (agora != hoje)
            {
                var (um, outro) = OutroRegime || ComCompras ? ("tem", "passa a ter") : ("paga", "passa a pagar");
                var verbo = Math.Sign(agora.Impostos) == Math.Sign(hoje.Impostos) ? um : outro;
                resposta += $" Em {Quando(agora.Periodo, DasDuas(agora))} {(agora.Impostos == hoje.Impostos ? "continua assim" : $"{verbo} {Contra(agora.Impostos)}")}.";
            }
            complemento = agora.Preco == 0 ? "O preço final é o mesmo nas duas." : $"O preço final de B fica {FormatoBr.Reais(Math.Abs(agora.Preco))} {(agora.Preco > 0 ? "maior" : "menor")}.";
            if (agora.SoDeUmLado.Count > 0)
            {
                complemento += $" Fica fora da diferença o que só um lado calcula: {Nomes(agora.SoDeUmLado)}. No outro, depende do lucro e da folha.";
            }
            if (AcimaDoSublimite(_a.Operacao) != AcimaDoSublimite(_b.Operacao))
            {
                complemento += $" Acima de R$ 3.600.000,00 em 12 meses, o ICMS e o ISS saem do DAS e não estão na conta de {(AcimaDoSublimite(_a.Operacao) ? "A" : "B")}.";
            }
        }
        complemento += SaldoCredor(agora);
        if (Periodos.Count == 0)
        {
            complemento += " A reforma ainda não tem conta para uma das duas.";
        }

        LinhaDoQuadro Linha(string titulo, Func<DiferencaDoPeriodo, string> texto, string dona, string id, bool forte = false) =>
            new(titulo, [.. _linhas.Select(texto)], Forte: forte) { IdsDaMemoria = [id], Dona = dona };
        var fora = _linhas[0].SoDeUmLado;
        var (total, liquido) = fora.Count == 0 ? ("total", "precoLiquido") : ("sobreAVenda", "sobraComparavel");
        var (impostos, sobra) = fora.Count == 0 ? ("Impostos", "") : ("Impostos sobre a venda", $", antes de {Nomes(fora)}");
        // As linhas de sempre, sem as compras: é o que a planilha já levava, com o mesmo nome e o mesmo número.
        List<LinhaDoQuadro> linhas =
        [
            Linha($"{impostos} em A", l => FormatoBr.Numero(l.ImpostosDeA), "A", total),
            Linha($"{impostos} em B", l => FormatoBr.Numero(l.ImpostosDeB), "B", total),
            Linha("B menos A", l => FormatoBr.ComSinal(l.ImpostosDeB - l.ImpostosDeA), "B", total, true),
            Linha("Preço final em A", l => FormatoBr.Numero(l.A.PrecoFinal), "A", "precoFinal"),
            Linha("Preço final em B", l => FormatoBr.Numero(l.B.PrecoFinal), "B", "precoFinal"),
            Linha("Preço, B menos A", l => FormatoBr.ComSinal(l.Preco), "B", "precoFinal", true),
            Linha($"Sobra em A{sobra}", l => FormatoBr.Numero(l.SobraDeA - (l.CreditoDeA?.Usado ?? 0)), "A", liquido),
            Linha($"Sobra em B{sobra}", l => FormatoBr.Numero(l.SobraDeB - (l.CreditoDeB?.Usado ?? 0)), "B", liquido),
        ];

        IEnumerable<LinhaDoQuadro> SaldoEm(string dona, Func<DiferencaDoPeriodo, CreditoDeEntrada> lado) =>
            _linhas.All(l => lado(l).Saldo.Count == 0) ? []
                : [new LinhaDoQuadro($"Saldo credor em {dona}", [.. _linhas.Select(l => FormatoBr.Numero(lado(l).Saldo.Values.Sum()))]) { IdsDaMemoria = [.. _linhas.SelectMany(l => lado(l).Saldo.Keys).Distinct().Select(n => $"saldo.{n}"), "creditoDasCompras"], Dona = dona }];
        if (fora.Count > 0)
        {
            // Logo abaixo dos impostos: o que ficou de fora, lado a lado.
            linhas.InsertRange(3, [SoDeUmLado("A", l => l.A), SoDeUmLado("B", l => l.B)]);
        }
        List<LinhaDoQuadro> naTela = [.. linhas], dasCompras = [];
        if (ComCompras)
        {
            var aPagar = Linha("B menos A", l => FormatoBr.ComSinal(l.Impostos), "B", "aPagar", true);
            LinhaDoQuadro[] credito =
            [
                Linha("Crédito das compras em A", l => FormatoBr.Numero(l.CreditoDeA!.Usado), "A", "creditoDasCompras"),
                Linha("Crédito das compras em B", l => FormatoBr.Numero(l.CreditoDeB!.Usado), "B", "creditoDasCompras"),
                Linha("A pagar em A", l => FormatoBr.Numero(l.APagarDeA), "A", "aPagar"),
                Linha("A pagar em B", l => FormatoBr.Numero(l.APagarDeB), "B", "aPagar"),
                .. SaldoEm("A", l => l.CreditoDeA!), .. SaldoEm("B", l => l.CreditoDeB!),
            ];
            LinhaDoQuadro[] sobras =
            [
                Linha($"Sobra em A{sobra}, sem descontar as compras", l => FormatoBr.Numero(l.SobraDeA), "A", "sobraDepoisDoCredito"),
                Linha($"Sobra em B{sobra}, sem descontar as compras", l => FormatoBr.Numero(l.SobraDeB), "B", "sobraDepoisDoCredito"),
            ];
            // Na tela, as compras entram entre os impostos e a diferença, que passa a ser do que se paga.
            naTela = [.. linhas.SkipLast(2), .. sobras];
            naTela.RemoveAt(2);
            naTela.InsertRange(fora.Count > 0 ? 4 : 2, [.. credito, aPagar]);
            // Na planilha, vai tudo para o fim, e o que muda de sentido ganha outro nome.
            dasCompras = [.. credito, aPagar with { Titulo = "B menos A, a pagar" }, .. sobras];
        }

        // Só quando quem compra, de um lado ou do outro, toma crédito: sem isso o custo dele é o preço, que já está acima.
        List<LinhaDoQuadro> doComprador = [];
        if (TomaCredito(_a.Operacao) || TomaCredito(_b.Operacao))
        {
            LinhaDoQuadro DoComprador(string titulo, string dona, Func<DiferencaDoPeriodo, decimal> valor, string id, Operacao op) =>
                new(titulo, [.. _linhas.Select(l => FormatoBr.Numero(valor(l)))]) { IdsDaMemoria = TomaCredito(op) ? [id] : [], Dona = dona };
            doComprador =
            [
                DoComprador("Crédito de quem compra em A", "A", l => l.CompradorDeA.Creditos, "creditos", _a.Operacao),
                DoComprador("Crédito de quem compra em B", "B", l => l.CompradorDeB.Creditos, "creditos", _b.Operacao),
                DoComprador("Custo de quem compra em A", "A", l => l.CompradorDeA.Custo, "custo", _a.Operacao),
                DoComprador("Custo de quem compra em B", "B", l => l.CompradorDeB.Custo, "custo", _b.Operacao),
                new("Custo de quem compra, B menos A", [.. _linhas.Select(l => FormatoBr.ComSinal(l.CompradorDeB.Custo - l.CompradorDeA.Custo))], Forte: true),
            ];
            naTela.AddRange(doComprador);
        }
        // Na planilha, o que veio depois vai sempre para o fim, e o que já saía fica onde estava.
        IReadOnlyList<IReadOnlyList<LinhaDoQuadro>> blocos = dasCompras.Count == 0 && doComprador.Count == 0
            ? []
            : [.. new[] { linhas, dasCompras, doComprador }.Where(x => x.Count > 0)];

        LinhaDoQuadro SoDeUmLado(string dona, Func<DiferencaDoPeriodo, Apuracao> lado)
        {
            var titulo = $"Só no DAS: {Nomes(fora)} em {dona}";
            return fora.Any(lado(_linhas[0]).Tributos.ContainsKey)
                ? Linha(titulo, l => FormatoBr.Numero(l.ForaDaDiferenca(lado(l))), dona, "soDeUmLado")
                : new(titulo, [.. _linhas.Select(_ => NaoCalculado)], Apoio: true);
        }
        ValorDoPeriodo[] serie = [.. _linhas.Skip(1).Select(l => new ValorDoPeriodo(l.Periodo, l.Impostos, DasDuas(l) == Situacao.Projecao))];
        return new(resposta, complemento + BebidaNoSimples() + CreditoEmDuvida() + MonofasicoSemConta(),
            UmQuadro("Duas vendas", [.. _linhas.Select(l => (l.Periodo, DasDuas(l)))], naTela) with { BlocosDaPlanilha = blocos },
            serie.Length == 0 ? null : new(Medida.Impostos, ComCompras ? "A pagar em B menos em A" : "Impostos de B menos os de A", agora.Impostos, agora.Impostos, 0, serie) { Referencia = new("A", "igual a A", "que A") },
            TemMudancas ? "As duas pagam o mesmo imposto em todos os períodos." : "A diferença aparece aqui quando B mudar.");
    }

    /// <summary>O que passou do débito, para a tela não o dar como dinheiro.</summary>
    private static string SaldoCredor(DiferencaDoPeriodo l)
    {
        var frases = new[] { ("A", l.CreditoDeA), ("B", l.CreditoDeB) }
            .Where(x => x.Item2 is { Saldo.Count: > 0 })
            .Select(x => $"{string.Join(" e ", x.Item2!.Saldo.Select(s => $"{FormatoBr.Reais(s.Value)} de {s.Key}"))} em {x.Item1}").ToList();
        return frases.Count == 0 ? "" : $" Sobra saldo credor de {string.Join("; ", frases)}, que não abate outro tributo.";
    }

    private static bool TomaCredito(Operacao op) => op.Comprador is TipoComprador.LucroReal or TipoComprador.LucroPresumido;

    private static bool AcimaDoSublimite(Operacao op) =>
        op.Vendedor == RegimeVendedor.SimplesNacional && op.Simples!.Receita12Meses > SimplesNacional.Sublimite;

    /// <summary>"IRPJ, CSLL e CPP".</summary>
    private static string Nomes(IReadOnlyList<Tributo> tributos)
    {
        string[] nomes = [.. tributos.Select(t => t.ToString().ToUpperInvariant())];
        return nomes.Length == 1 ? nomes[0] : $"{string.Join(", ", nomes[..^1])} e {nomes[^1]}";
    }

    /// <summary>"R$ 45,92 a menos", ou "o mesmo".</summary>
    private static string Contra(decimal diferenca) => diferenca == 0 ? "o mesmo" : $"{FormatoBr.Reais(Math.Abs(diferenca))} {(diferenca > 0 ? "a mais" : "a menos")}";

    /// <summary>Em bebidas no Simples, sem saber se é varejo, o DAS de hoje pode estar a mais.</summary>
    private string BebidaNoSimples()
    {
        var quais = string.Join(" e de ", new[] { ("A", _a), ("B", _b) }
            .Where(x => Comparador.AvisosDaEmpresa(x.Item2.Operacao, x.Item2.Hipoteses, Tabelas).Any(a => a.Codigo == "simples-monofasico-bebidas"))
            .Select(x => x.Item1));
        return quais.Length == 0 ? "" : $" Se a venda de bebidas de {quais} é no varejo, o DAS de hoje é menor que o mostrado: responda atacado ou varejo em Revenda.";
    }

    /// <summary>Na compra de quem é do Simples, o que o crédito mostrado a quem compra deixa em dúvida.</summary>
    private string CreditoEmDuvida() => string.Concat(new[] { _a, _b }
        .SelectMany(x => Comparador.AvisosDoCredito(x.Operacao, x.Hipoteses, Tabelas))
        .Select(a => a.Texto).Distinct().Select(texto => $" {texto}"));

    /// <summary>Monofásico que ficou fora da conta no Simples: a bebida de quem fabrica ou importa e o que falta responder.</summary>
    private string MonofasicoSemConta()
    {
        var quais = string.Join(" e de ", new[] { ("A", _a), ("B", _b) }
            .Where(x => Comparador.AvisosDaEmpresa(x.Item2.Operacao, x.Item2.Hipoteses, Tabelas).Any(a => a.Codigo is "simples-monofasico-fabrica" or "simples-monofasico-confirmar"))
            .Select(x => x.Item1));
        return quais.Length == 0 ? "" : $" O DAS de {quais} pode estar errado: há PIS e Cofins de monofásico que ficaram fora da conta.";
    }

    private void Carregar(Caso caso)
    {
        Hipoteses.Atual = caso.Hipoteses;
        _formulario.Carregar(caso.Operacao);
    }

    private string Produto(Operacao op)
    {
        var nome = op.Produto is { } codigo ? Tabelas.Busca.PorCodigo(codigo, op.CategoriaDoSeletivo, op.Classificacao)?.Nome : null;
        var regra = FormularioVM.Resumir(Tabelas.Classificacao(op.Classificacao), null);
        return nome is null ? regra : $"{nome}, {regra}";
    }
}
