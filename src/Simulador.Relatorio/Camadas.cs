using Simulador.Motor;

namespace Simulador.Relatorio;

/// <summary>De baixo para cima na barra.</summary>
public enum Camada { ImpostosDeHoje, Cbs, Ibs, Seletivo }

/// <summary>Um pedaço de coluna. Projeção é desenhada vazada.</summary>
public sealed record ParteDaBarra(Camada Camada, decimal Valor, bool Projecao);

/// <summary>Os pedaços de um período, de baixo para cima.</summary>
public sealed record SerieDoPeriodo(string Periodo, IReadOnlyList<ParteDaBarra> Partes);

/// <summary>Como os tributos se juntam no gráfico. A tela, o PDF e o SVG usam os mesmos nomes e cores.</summary>
public static class Camadas
{
    public static IReadOnlyList<(Camada Camada, Tributo[] Tributos)> DeImposto { get; } =
    [
        (Camada.ImpostosDeHoje, [Tributo.Ipi, Tributo.Icms, Tributo.Difal, Tributo.Fcp, Tributo.Iss, Tributo.Pis, Tributo.Cofins, Tributo.Irpj, Tributo.Csll, Tributo.Cpp]),
        (Camada.Cbs, [Tributo.Cbs]),
        (Camada.Ibs, [Tributo.IbsEstado, Tributo.IbsMunicipio, Tributo.IbsDoDas]),
        (Camada.Seletivo, [Tributo.Seletivo]),
    ];

    /// <summary>Os impostos de cada período. O vazado segue a alíquota: a do ICMS está na lei até 2032, a do IBS de 2029 não.</summary>
    public static IReadOnlyList<SerieDoPeriodo> DosImpostos(Resultado r) =>
        [.. r.Periodos.Select(a => new SerieDoPeriodo(a.Periodo, [.. DeImposto.Select(c => new ParteDaBarra(c.Camada, c.Tributos.Sum(a.Valor), EhProjecao(a, c.Tributos)))]))];

    internal static bool EhProjecao(Apuracao a, Tributo[] tributos) => tributos.Any(t => a.Situacoes.GetValueOrDefault(t) == Situacao.Projecao);

    public static string Nome(this Camada camada) => camada switch
    {
        Camada.ImpostosDeHoje => "Impostos de hoje",
        Camada.Cbs => "CBS",
        Camada.Ibs => "IBS",
        _ => "Seletivo",
    };

    /// <summary>As cores do papel, iguais às do tema claro.</summary>
    public static string Cor(this Camada camada) => camada switch
    {
        Camada.ImpostosDeHoje => "#6F6E77",
        Camada.Cbs => "#5B35C6",
        Camada.Ibs => "#897AE1",
        _ => "#B3316D",
    };
}
