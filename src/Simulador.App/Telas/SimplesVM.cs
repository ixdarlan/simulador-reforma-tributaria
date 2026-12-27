using System.Runtime.CompilerServices;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>Quem está no Simples: vale pagar CBS e IBS fora do DAS?</summary>
public sealed class SimplesVM(SimuladorVM venda, TabelasEmbutidas tabelas) : FerramentaVM(venda, tabelas)
{
    private const decimal MaiorValor = 999_999_999.99m;

    // Na ordem e com o nome que têm na tela.
    private static readonly IReadOnlyDictionary<string, string> Nomes = new Dictionary<string, string>
    {
        [nameof(Receita12Meses)] = "Receita em 12 meses",
        [nameof(ReceitaDoMes)] = "Receita do mês",
        [nameof(Compras)] = "Compras do mês",
        [nameof(Icms)] = "ICMS delas",
        [nameof(ParteParaEmpresas)] = "Vendas para empresas",
    };

    private readonly Dictionary<string, string> _textos = new()
    {
        [nameof(Receita12Meses)] = "600.000,00",
        [nameof(ReceitaDoMes)] = "50.000,00",
        [nameof(Compras)] = "",
        [nameof(Icms)] = "",
        [nameof(ParteParaEmpresas)] = "100",
    };

    private AnexoSimples _anexo;
    private IReadOnlyList<DentroEFora> _contas = [];
    private Dictionary<string, string> _erros = [];
    private decimal _parte = 100, _compras;

    public AnexoSimples Anexo
    {
        get => _anexo;
        set
        {
            if (Mudar(ref _anexo, value))
            {
                Esperar();
            }
        }
    }

    public string Receita12Meses { get => Texto(); set => Gravar(value); }

    public string ReceitaDoMes { get => Texto(); set => Gravar(value); }

    public string Compras { get => Texto(); set => Gravar(value); }

    public string Icms { get => Texto(); set => Gravar(value); }

    /// <summary>Quanto da receita vem de empresa que toma crédito.</summary>
    public string ParteParaEmpresas { get => Texto(); set => Gravar(value); }

    public ErrosDoFormulario Erros => new(_erros);

    public override bool TemHoje => false;

    public override string Limite => "A escolha é feita em março (vale de julho a dezembro) e em setembro (vale de janeiro a junho do ano seguinte). "
        + "Para janeiro a junho de 2027, o prazo foi de 01/09 a 30/10/2026. Quem já escolheu só pede de novo se quiser mudar. "
        + "A conta usa a alíquota cheia, e a lei ainda não escreveu o que sai da base por fora. "
        + "Os reajustes são estimativa: supõem as mesmas quantidades e a mesma faixa do Simples.";

    protected override IReadOnlyList<string> CamposErrados => [.. Nomes.Where(n => _erros.ContainsKey(n.Key)).Select(n => n.Value)];

    protected override IReadOnlyList<string> PeriodosDaConta => [.. _contas.Select(c => c.Periodo)];

    protected override void Partir(Caso venda, Caso? antes)
    {
        if (venda.Operacao.Simples is { } s)
        {
            _anexo = s.Anexo;
            (_textos[nameof(Receita12Meses)], _textos[nameof(ReceitaDoMes)]) = (FormatoBr.Numero(s.Receita12Meses), FormatoBr.Numero(s.ReceitaDoMes));
        }
        if (antes is null)
        {
            _textos[nameof(Icms)] = FormatoBr.Aliquota(Tabelas.IcmsInterno(venda.Operacao.Origem).Valor);
        }
    }

    protected override bool Refazer(Caso venda)
    {
        _erros = [];
        decimal Ler(string campo, decimal maior, string passou)
        {
            var texto = _textos[campo].Trim();
            decimal? valor = texto.Length == 0 ? 0 : FormatoBr.Ler(texto);
            var erro = valor is null ? FormularioVM.NaoEntendi : valor < 0 ? "Use valores positivos." : valor > maior ? passou : null;
            if (erro is not null)
            {
                _erros[campo] = erro;
            }
            return valor ?? 0;
        }
        const string grande = "O programa calcula valores de até R$ 999.999.999,99.";
        var receita = Ler(nameof(Receita12Meses), Validador.LimiteDoSimples, "O Simples vai até R$ 4.800.000,00 em 12 meses.");
        var doMes = Ler(nameof(ReceitaDoMes), MaiorValor, grande);
        var compras = Ler(nameof(Compras), MaiorValor, grande);
        var icms = Ler(nameof(Icms), 40, "Confira a alíquota: passou de 40%.");
        var parte = Ler(nameof(ParteParaEmpresas), 100, "Use de 0% a 100%.");
        if (doMes == 0)
        {
            _erros.TryAdd(nameof(ReceitaDoMes), "Informe um valor maior que zero.");
        }
        Avisar(nameof(Erros));
        if (_erros.Count > 0)
        {
            return false;
        }
        (_parte, _compras) = (parte, compras);
        _contas = SimplesForaDoDas.Calcular(new(Anexo, receita, doMes), [new(compras, icms)], venda.Hipoteses, Tabelas, parte);
        return true;
    }

    protected override IReadOnlyList<LinhaDeMemoria> MemoriaDe(string periodo, string dona) => _contas.First(c => c.Periodo == periodo).Memoria;

    protected override Mostrado Mostrar()
    {
        if (_contas.Count == 0)
        {
            return new("Acima de R$ 3.600.000,00 em 12 meses, esta conta não vale.", "O ICMS e o ISS já saem do DAS nessa faixa, e o programa ainda não calcula os dois juntos.");
        }
        var c = _contas.First(x => x.Periodo == Periodo);
        var quando = Quando(c.Periodo, c.Situacao);
        var premissa = _compras > 0 ? ", se o fornecedor mantiver o preço" : "";
        var resposta = c.Diferenca == 0
            ? $"Fora do DAS você pagaria o mesmo em {quando}{premissa}."
            : $"Fora do DAS você pagaria {FormatoBr.Reais(Math.Abs(c.Diferenca))} {(c.Diferenca > 0 ? "a mais" : "a menos")} por mês em {quando}{premissa}.";
        List<string> apoio = [];
        if (c.CreditoDosClientes > 0)
        {
            apoio.Add($"Seus clientes que são empresa ganhariam até {FormatoBr.Reais(c.CreditoDosClientes)} de crédito por mês.");
        }
        if (c is { ReajusteDeEmpate: { } empata, ReajusteMaximoDoCliente: { } aceitam })
        {
            apoio.Add(empata <= aceitam
                ? $"Estimativa: subir o preço para empresas em {FormatoBr.Porcento(empata)} cobre a diferença, e elas aceitam até {FormatoBr.Porcento(aceitam)} sem perder."
                : $"Estimativa: cobrir a diferença pede {FormatoBr.Porcento(empata)} a mais no preço para empresas, e elas só aceitam até {FormatoBr.Porcento(aceitam)} sem perder.");
        }
        apoio.Add($"{(_compras == 0 ? "Você não informou compras. " : "")}Olhando só as compras, pagar por fora {(c.EmpateNaNota is > 0 and < 100 ? $"compensa se as compras com crédito passarem de {Empate(c)} da receita, pelo valor da nota" : c.EmpateNaNota >= 100 ? "não compensa" : "compensa mesmo sem compras")}.");

        LinhaDoQuadro Linha(string titulo, Func<DentroEFora, string> texto, string id, bool forte = false) => new(titulo, [.. _contas.Select(texto)], Forte: forte) { IdsDaMemoria = [id] };
        List<LinhaDoQuadro> linhas =
        [
            Linha("CBS e IBS no DAS", x => FormatoBr.Numero(x.NoDas), "noDas"),
            Linha("CBS e IBS das vendas", x => FormatoBr.Numero(x.Debito), "debito"),
            Linha("Crédito das compras", x => FormatoBr.Numero(x.Credito), "credito"),
            Linha("A pagar por fora", x => FormatoBr.Numero(x.PorFora), "porFora"),
            Linha("Por fora menos no DAS", x => FormatoBr.ComSinal(x.Diferenca), "diferenca", true),
            Linha("Crédito a mais dos clientes", x => FormatoBr.Numero(x.CreditoDosClientes), "creditoDosClientes"),
            Linha("Compras que empatam", Empate, "empate"),
        ];
        if (_parte > 0)
        {
            linhas.Add(Linha("Reajuste que empata (estimativa)", x => Reajuste(x.ReajusteDeEmpate), "reajusteDeEmpate"));
            linhas.Add(Linha("Reajuste máximo do cliente (estimativa)", x => Reajuste(x.ReajusteMaximoDoCliente), "reajusteMaximo"));
        }
        ValorDoPeriodo[] serie = [.. _contas.Select(x => new ValorDoPeriodo(x.Periodo, x.Diferenca, x.Situacao == Situacao.Projecao))];
        return new(resposta, string.Join(' ', apoio),
            UmQuadro("Por mês", [.. _contas.Select(x => (x.Periodo, x.Situacao))], linhas),
            new(Medida.Impostos, "Por fora menos no DAS", c.Diferenca, c.Diferenca, 0, serie) { Referencia = new("DAS", "igual a ficar no DAS", "que no DAS") },
            "Dentro e fora do DAS, o valor é o mesmo em todos os períodos.");
    }

    private static string Reajuste(decimal? valor) => valor is { } v ? FormatoBr.Porcento(v) : "—";

    private static string Empate(DentroEFora c) => FormatoBr.Porcento(decimal.Round(c.EmpateNaNota, 1));

    private string Texto([CallerMemberName] string campo = "") => _textos[campo];

    private void Gravar(string valor, [CallerMemberName] string campo = "")
    {
        if (_textos[campo] != valor)
        {
            _textos[campo] = valor;
            Avisar(campo);
            Esperar();
        }
    }
}
