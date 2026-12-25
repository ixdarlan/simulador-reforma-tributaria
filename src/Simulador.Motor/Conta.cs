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
    public decimal Cobrar(Tributo tributo, string titulo, string formula, decimal @base, decimal aliquota,
        Situacao situacao, IReadOnlyList<Fonte> fontes, params Operando[] extras)
    {
        var valor = Dinheiro(@base * Arredondamento.Fracao(aliquota));
        Memoria.Registrar(Memoria.IdDe(tributo), titulo, formula, [Reais("base", @base), Porcento("alíquota", aliquota), .. extras], valor, situacao, fontes);
        _valores[tributo] = valor;
        _situacoes[tributo] = situacao;
        return valor;
    }

    public Apuracao Fechar(string periodo, decimal liquido, decimal final, Fonte metodo, decimal sobra = 0)
    {
        var total = Memoria.Somar("total", "Total de impostos", _valores.Select(v => Reais(v.Key.ToString(), v.Value)), "nenhum imposto", Memoria.Situacao, [metodo]);
        if (liquido != 0)
        {
            Memoria.Registrar("percentual", "Imposto sobre o preço líquido", "{0} ÷ {1}", [Reais("total de impostos", total), Reais("preço líquido", liquido)],
                decimal.Round(total / liquido * 100, 2), Memoria.Situacao, [metodo], Porcentagem);
        }
        return new()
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
}
