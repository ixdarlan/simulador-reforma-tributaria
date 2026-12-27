using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>E se fosse diferente? A é a venda aberta, e B começa igual a ela.</summary>
public sealed class CompararVM : FerramentaVM
{
    private readonly FormularioVM _formulario;
    private IReadOnlyList<DiferencaDoPeriodo> _linhas = [];
    private IReadOnlyList<Mudanca> _mudancas = [];
    private Caso _a = null!, _b = null!;
    private (Caso A, Caso B)? _salvo;

    public CompararVM(SimuladorVM venda, TabelasEmbutidas tabelas)
        : base(venda, tabelas, new HipotesesVM { EscolheOInicio = false })
    {
        _formulario = new(tabelas, titulo: "O que você vende em B");
        _formulario.Mudou += _ => Esperar();
        Hipoteses.Mudou += _ => Esperar();
    }

    public override FormularioVM Formulario => _formulario;

    public override IReadOnlyList<Mudanca> Mudancas => _mudancas;

    public override string Limite => "O programa não recomenda um regime: isso depende da folha e do lucro, que ele não vê.";

    public override string Acao => TemMudancas ? "Igualar a A" : "";

    public override string DicaDaAcao => "Desfaz as mudanças de B";

    /// <summary>O arquivo da comparação. Nulo enquanto ela não foi salva.</summary>
    public string? Caminho { get; private set; }

    /// <summary>B tem mudança que não está em arquivo nenhum.</summary>
    public bool FaltaSalvar => TemMudancas && _salvo != (_a, _b);

    protected override IReadOnlyList<string> CamposErrados => _formulario.CamposErrados;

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
        if (_formulario.Montar(hipoteses) is not { } op || Hipoteses.Erro.Length > 0)
        {
            return false;
        }
        (_a, _b) = (venda, new(op, hipoteses));
        Hipoteses.RevendeMonofasicos = Comparador.AvisosDaEmpresa(op, hipoteses, Tabelas).Any(a => a.Codigo == "monofasico-revenda");
        _linhas = CompararVendas.Calcular(_a.Operacao, _b.Operacao, _a.Hipoteses, _b.Hipoteses, Tabelas);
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
            resposta = $"Hoje B paga {Contra(hoje.Impostos)} que A.";
            if (agora != hoje)
            {
                var verbo = Math.Sign(agora.Impostos) == Math.Sign(hoje.Impostos) ? "paga" : "passa a pagar";
                resposta += $" Em {Quando(agora.Periodo, DasDuas(agora))} {(agora.Impostos == hoje.Impostos ? "continua assim" : $"{verbo} {Contra(agora.Impostos)}")}.";
            }
            complemento = agora.Preco == 0 ? "O preço final é o mesmo nas duas." : $"O preço final de B fica {FormatoBr.Reais(Math.Abs(agora.Preco))} {(agora.Preco > 0 ? "maior" : "menor")}.";
        }
        if (Periodos.Count == 0)
        {
            complemento += " A reforma ainda não tem conta para uma das duas.";
        }

        LinhaDoQuadro Linha(string titulo, Func<DiferencaDoPeriodo, string> texto, string dona, string id, bool forte = false) =>
            new(titulo, [.. _linhas.Select(texto)], Forte: forte) { IdsDaMemoria = [id], Dona = dona };
        LinhaDoQuadro[] linhas =
        [
            Linha("Impostos em A", l => FormatoBr.Numero(l.A.TotalTributos), "A", "total"),
            Linha("Impostos em B", l => FormatoBr.Numero(l.B.TotalTributos), "B", "total"),
            Linha("B menos A", l => FormatoBr.ComSinal(l.Impostos), "B", "total", true),
            Linha("Preço final em A", l => FormatoBr.Numero(l.A.PrecoFinal), "A", "precoFinal"),
            Linha("Preço final em B", l => FormatoBr.Numero(l.B.PrecoFinal), "B", "precoFinal"),
            Linha("Preço, B menos A", l => FormatoBr.ComSinal(l.Preco), "B", "precoFinal", true),
            Linha("Sobra em A", l => FormatoBr.Numero(l.A.PrecoLiquido), "A", "precoLiquido"),
            Linha("Sobra em B", l => FormatoBr.Numero(l.B.PrecoLiquido), "B", "precoLiquido"),
        ];
        ValorDoPeriodo[] serie = [.. _linhas.Skip(1).Select(l => new ValorDoPeriodo(l.Periodo, l.Impostos, DasDuas(l) == Situacao.Projecao))];
        return new(resposta, complemento + DasAMais(),
            UmQuadro("Duas vendas", [.. _linhas.Select(l => (l.Periodo, DasDuas(l)))], linhas),
            serie.Length == 0 ? null : new(Medida.Impostos, "Impostos de B menos os de A", agora.Impostos, agora.Impostos, 0, serie) { Referencia = new("A", "igual a A", "que A") },
            TemMudancas ? "As duas pagam o mesmo imposto em todos os períodos." : "A diferença aparece aqui quando B mudar.");
    }

    /// <summary>"R$ 45,92 a menos", ou "o mesmo".</summary>
    private static string Contra(decimal diferenca) => diferenca == 0 ? "o mesmo" : $"{FormatoBr.Reais(Math.Abs(diferenca))} {(diferenca > 0 ? "a mais" : "a menos")}";

    private string DasAMais()
    {
        string[] lados = [.. new[] { ("A", _a), ("B", _b) }
            .Where(x => Comparador.AvisosDaEmpresa(x.Item2.Operacao, x.Item2.Hipoteses, Tabelas).Any(a => a.Codigo == "simples-monofasico"))
            .Select(x => x.Item1)];
        return lados.Length == 0 ? "" : $" {Comparador.AteQuandoValeOMonofasico(_a.Hipoteses)}, o DAS de {string.Join(" e de ", lados)} está a mais: o PIS e a Cofins do monofásico saem dele, e o programa ainda não separa.";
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
