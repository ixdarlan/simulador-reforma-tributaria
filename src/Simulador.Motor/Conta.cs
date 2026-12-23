using static Simulador.Motor.Operando;

namespace Simulador.Motor;

/// <summary>Os tributos de uma venda, cada um com a sua linha de memória.</summary>
internal sealed class Conta(MidpointRounding modo)
{
    private readonly Dictionary<Tributo, decimal> _valores = [];
    private readonly Dictionary<Tributo, Situacao> _situacoes = [];

    public Memoria Memoria { get; } = new();

    public decimal this[Tributo tributo] => _valores.GetValueOrDefault(tributo);

    public decimal Dinheiro(decimal valor) => Arredondamento.Dinheiro(valor, modo);

    /// <summary>Base × alíquota, arredondado. O operando {0} é a base; o {1}, a alíquota; os extras vêm depois.</summary>
    public decimal Cobrar(Tributo tributo, string id, string titulo, string formula, decimal @base, decimal aliquota,
        Situacao situacao, IReadOnlyList<Fonte> fontes, params Operando[] extras)
    {
        var valor = Dinheiro(@base * Arredondamento.Fracao(aliquota));
        Memoria.Registrar(id, titulo, formula, [Reais("base", @base), Porcento("alíquota", aliquota), .. extras], valor, situacao, fontes);
        _valores[tributo] = valor;
        _situacoes[tributo] = situacao;
        return valor;
    }

    public Apuracao Fechar(string periodo, decimal liquido, decimal final, decimal sobra = 0) => new()
    {
        Periodo = periodo,
        PrecoLiquido = liquido,
        PrecoFinal = final,
        Tributos = _valores,
        Situacoes = _situacoes,
        Memoria = Memoria.Linhas,
        Situacao = Memoria.Situacao,
        SobraDeArredondamento = sobra,
    };
}
