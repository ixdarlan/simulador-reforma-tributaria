using Simulador.Motor;

namespace Simulador.Relatorio;

/// <summary>O que o gráfico pode mostrar.</summary>
public enum Medida
{
    Impostos, PrecoFinal, Sobra, CustoDoComprador,
    ARecolher, SobraDoMes, Creditos, VendasQueEmpatam, Vendas, CreditoDosClientes, NaNota, CustoDepoisDoCredito, SemCredito, Debitos, SaldoCredor,
    Fica, SplitNoMaximo, VendaSemImpostos, AntesDoIrpj, CreditoDoEstoque, CbsARecolher, CreditoDosBens, CustoDosBens, PrecoDoContrato, SobraDoContrato,
}

/// <summary>Com o que os números do gráfico se comparam, em cada lugar em que isso é dito.</summary>
/// <param name="NaLinha">Curto, ao lado da linha tracejada: "hoje".</param>
/// <param name="Igual">"igual a hoje".</param>
/// <param name="QueEla">O fim de "2,78 a mais que hoje".</param>
public sealed record Referencia(string NaLinha, string Igual, string QueEla)
{
    public static readonly Referencia DeHoje = new("hoje", "igual a hoje", "que hoje");
}

/// <summary>Um número do alto da tela, com a história dele em todos os períodos. Escolher o número escolhe o gráfico.</summary>
public sealed record Indicador(Medida Medida, string Titulo, decimal Valor, decimal? Diferenca, decimal Hoje, IReadOnlyList<ValorDoPeriodo> Serie)
{
    /// <summary>Até dois centavos é arredondamento, não mudança.</summary>
    public const decimal Tolerancia = 0.02m;

    /// <summary>No Simples, os arredondamentos dos produtos se somam: abaixo disto a diferença ainda é arredondamento. Zero nos outros.</summary>
    public decimal Arredondamento { get; init; }

    public bool EhArredondamento(decimal diferenca) => Math.Abs(diferenca) <= Tolerancia || Math.Abs(diferenca) < Arredondamento;

    /// <summary>Muda só nos centavos do Simples: não se diz "a mais" nem "a menos".</summary>
    public bool QuaseIgual => Valor != Hoje && Math.Abs(Valor - Hoje) < Arredondamento;

    public Referencia Referencia { get; init; } = Referencia.DeHoje;

    /// <summary>De que o valor é feito, quando ele se divide em camadas. Sem partes, o gráfico mostra a diferença contra hoje.</summary>
    public IReadOnlyList<SerieDoPeriodo>? Partes { get; init; }

    /// <summary>
    /// Sem camadas, os pontos são só o que passa de hoje ou falta para chegar nele, e o título precisa dizer.
    /// Contra outra coisa, o número já é uma diferença e o nome dele já diz.
    /// </summary>
    public string TituloDoGrafico => Partes is null && Referencia == Referencia.DeHoje ? $"{Titulo}: diferença contra hoje" : $"{Titulo} em cada período";

    /// <summary>Nulo quando não há o que mostrar: sem imposto nenhum, ou igual a hoje em todos os períodos.</summary>
    public GeometriaDePontos? Geometria(int linhas) => Partes is null
        ? Serie.All(v => EhArredondamento(v.Valor - Hoje)) ? null : GeometriaDePontos.Diferencas(Serie, Hoje, linhas)
        : Hoje == 0 && Serie.All(v => v.Valor == 0) ? null : GeometriaDePontos.Empilhar(Partes, Hoje, linhas);
}

public static class Indicadores
{
    /// <summary>Vazio quando a venda não é calculada.</summary>
    public static IReadOnlyList<Indicador> DaVenda(Resultado r, Operacao op, string periodo)
    {
        if (r.Periodos.Count == 0)
        {
            return [];
        }
        Indicador Um(Medida medida, string titulo, decimal hoje, Func<Apuracao, decimal> valor)
        {
            ValorDoPeriodo[] serie = [.. r.Periodos.Select(a => new ValorDoPeriodo(a.Periodo, valor(a), a.Situacao == Situacao.Projecao))];
            var agora = serie.First(v => v.Periodo == periodo).Valor;
            return new(medida, titulo, agora, agora - hoje, hoje, serie);
        }
        var lista = new List<Indicador>
        {
            Um(Medida.Impostos, "Impostos", r.Hoje.TotalTributos, a => a.TotalTributos) with { Partes = Camadas.DosImpostos(r) },
            Um(Medida.PrecoFinal, "Preço final", r.Hoje.PrecoFinal, a => a.PrecoFinal),
            Um(Medida.Sobra, "Sobra para você", r.Hoje.PrecoLiquido, a => a.PrecoLiquido),
        };
        if (op.Comprador is TipoComprador.LucroReal or TipoComprador.LucroPresumido)
        {
            lista.Add(Um(Medida.CustoDoComprador, "Custo de quem compra", r.Custos[0].Custo, a => r.Custos.First(c => c.Periodo == a.Periodo).Custo));
        }
        return lista;
    }
}
