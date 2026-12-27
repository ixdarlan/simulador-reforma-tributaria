using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>Por quanto vender para sobrar o que a pessoa quer.</summary>
public sealed class PrecoParaSobrarVM : FerramentaVM
{
    private readonly FormularioVM _formulario;
    private IReadOnlyList<PrecoDoPeriodo> _precos = [];
    private Operacao _pedido = null!;

    public PrecoParaSobrarVM(SimuladorVM venda, TabelasEmbutidas tabelas)
        : base(venda, tabelas)
    {
        _formulario = new(tabelas, "Quero que sobrem");
        _formulario.Mudou += _ => Esperar();
    }

    public override FormularioVM Formulario => _formulario;

    public override string Limite => "É o que sobra depois dos impostos da venda, e não o lucro: o custo do produto e as despesas ainda saem daqui.";

    public override string Acao => _precos.Count > 0 && !Desatualizado ? "Abrir como venda" : "";

    public override string DicaDaAcao => "Leva o preço de hoje para Uma venda, repassando a diferença de imposto";

    protected override IReadOnlyList<string> CamposErrados => _formulario.CamposErrados;

    protected override IReadOnlyList<string> PeriodosDaConta => [.. _precos.Skip(1).Select(p => p.Periodo)];

    /// <summary>Com campo errado, não leva nada: o preço na tela não é o do que está digitado.</summary>
    public override void Agir()
    {
        EmDia();
        if (_precos.Count > 0 && !Desatualizado)
        {
            Venda.Carregar(new(_pedido with { Valor = _precos[0].Valor }, Venda.Caso.Hipoteses with { Preco = HipoteseDePreco.RepassarTudo }));
            JaPartiuDe(Venda.Caso);
        }
    }

    protected override void Partir(Caso venda, Caso? antes) =>
        _formulario.Carregar(venda.Operacao with { Valor = CalculoHoje.Calcular(venda.Operacao, venda.Hipoteses, Tabelas).PrecoLiquido });

    protected override bool Refazer(Caso venda)
    {
        if (_formulario.Montar(venda.Hipoteses) is not { } op)
        {
            return false;
        }
        (_pedido, _precos) = (op, PrecoParaSobrar.Calcular(op.Valor, op, venda.Hipoteses, Tabelas));
        return true;
    }

    protected override IReadOnlyList<LinhaDeMemoria> MemoriaDe(string periodo, string dona) => _precos.First(p => p.Periodo == periodo).Conta.Memoria;

    protected override Mostrado Mostrar()
    {
        var sobra = FormatoBr.Reais(_pedido.Valor);
        if (_precos.Count == 0 && Comparador.FaltaDoPisCofins(_pedido, Venda.Caso.Hipoteses, Tabelas) is { } falta)
        {
            return new("Falta uma resposta sobre esta venda para calcular o preço.", falta);
        }
        if (_precos.Count == 0)
        {
            return new($"Nenhum preço faz sobrarem {sobra}.", "Com estas alíquotas, o imposto leva a venda inteira.");
        }
        var hoje = _precos[0];
        var agora = Periodos.Count == 0 ? hoje : _precos.First(p => p.Periodo == Periodo);
        var fim = _precos[^1];
        List<string> apoio = [];
        if (agora == hoje)
        {
            apoio.Add("A reforma ainda não tem conta para esta venda.");
        }
        else
        {
            var comAParte = hoje.PrecoFinal == hoje.Valor || agora.PrecoFinal != agora.Valor ? "" : $", e o comprador paga {FormatoBr.Reais(hoje.PrecoFinal)} com o que a nota cobra à parte";
            apoio.Add($"Hoje, {FormatoBr.Reais(hoje.Valor)}{comAParte}.");
            if (agora != fim)
            {
                apoio.Add($"Em {Quando(fim.Periodo, Situacao.Oficial)}, {FormatoBr.Reais(fim.Valor)}{(fim.Situacao == Situacao.Projecao ? " (projeção)" : "")}.");
            }
        }
        if (agora.PrecoFinal != agora.Valor)
        {
            apoio.Add($"O comprador paga {FormatoBr.Reais(agora.PrecoFinal)}, com o que a nota cobra à parte.");
        }

        string[] Celulas(Func<PrecoDoPeriodo, decimal> valor) => [.. _precos.Select(p => FormatoBr.Numero(valor(p)))];
        var aParte = _precos.Any(p => p.PrecoFinal != p.Valor);
        List<LinhaDoQuadro> linhas = [new("Preço de venda", Celulas(p => p.Valor), Forte: true) { IdsDaMemoria = ["precoFinal"] }];
        if (aParte)
        {
            linhas.Add(new("O comprador paga", Celulas(p => p.PrecoFinal)) { IdsDaMemoria = ["precoFinal"] });
        }
        linhas.Add(new("Impostos", Celulas(p => p.Conta.TotalTributos)) { IdsDaMemoria = ["total"] });
        linhas.Add(new("Sobra para você", Celulas(p => p.Sobra)) { IdsDaMemoria = ["precoLiquido"] });

        ValorDoPeriodo[] serie = [.. _precos.Skip(1).Select(p => new ValorDoPeriodo(p.Periodo, p.Valor, p.Situacao == Situacao.Projecao))];
        return new(
            $"Para sobrarem {sobra}, venda por {FormatoBr.Reais(agora.Valor)} {(agora == hoje ? "hoje" : "em " + Quando(agora.Periodo, agora.Situacao))}.",
            string.Join(' ', apoio),
            UmQuadro("Para sobrar", [.. _precos.Select(p => (p.Periodo, p.Situacao))], linhas),
            serie.Length == 0 ? null : new(Medida.PrecoFinal, "Preço de venda", agora.Valor, agora.Valor - hoje.Valor, hoje.Valor, serie),
            $"O preço fica em {FormatoBr.Reais(hoje.Valor)} em todos os períodos.");
    }
}
