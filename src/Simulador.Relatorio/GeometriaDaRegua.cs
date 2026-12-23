using Simulador.Motor;

namespace Simulador.Relatorio;

/// <summary>De baixo para cima na barra.</summary>
public enum Camada { PrecoLiquido, ImpostosDeHoje, Cbs, Ibs, Seletivo }

public readonly record struct Retangulo(double X, double Y, double Largura, double Altura)
{
    public double Base => Y + Altura;
}

public sealed record Pedaco(Camada Camada, Retangulo Area, bool Hachurado, decimal Valor);

/// <summary>O alcance é a coluna inteira, para o clique e o foco.</summary>
public sealed record Barra(string Periodo, IReadOnlyList<Pedaco> Pedacos, decimal PrecoFinal, bool Projecao, Retangulo Alcance);

/// <summary>Onde fica cada barra da régua da transição. Só conta, sem desenho: a tela, o PDF e o SVG usam a mesma.</summary>
public sealed record GeometriaDaRegua(IReadOnlyList<Barra> Barras, double AlturaDeHoje)
{
    public const double Vao = 2;
    private const double LarguraMaxima = 56;

    private static readonly (Camada Camada, Tributo[] Tributos)[] Camadas =
    [
        (Camada.ImpostosDeHoje, [Tributo.Ipi, Tributo.Icms, Tributo.Difal, Tributo.Fcp, Tributo.Iss, Tributo.Pis, Tributo.Cofins, Tributo.Irpj, Tributo.Csll, Tributo.Cpp]),
        (Camada.Cbs, [Tributo.Cbs]),
        (Camada.Ibs, [Tributo.IbsEstado, Tributo.IbsMunicipio, Tributo.IbsDoDas]),
        (Camada.Seletivo, [Tributo.Seletivo]),
    ];

    /// <summary>A escala começa no zero e vai até o maior preço. A área já desconta os rótulos.</summary>
    public static GeometriaDaRegua Montar(Resultado r, Retangulo area)
    {
        var maior = Math.Max(r.Hoje.PrecoFinal, r.Periodos.Max(p => p.PrecoFinal));
        double Altura(decimal valor) => (double)(valor / maior) * area.Altura;

        var coluna = area.Largura / r.Periodos.Count;
        var largura = Math.Min(LarguraMaxima, coluna * 0.62);
        var barras = new List<Barra>();
        foreach (var a in r.Periodos)
        {
            var esquerda = area.X + coluna * barras.Count;
            var pedacos = new List<Pedaco>();
            var acumulado = 0m;
            void Empilhar(Camada camada, decimal valor, bool hachurado)
            {
                if (valor <= 0)
                {
                    return;
                }
                var baixo = area.Base - Altura(acumulado) - (acumulado > 0 ? Vao : 0);
                acumulado += valor;
                var topo = area.Base - Altura(acumulado);
                // Um tributo de centavos ainda aparece como um fio.
                pedacos.Add(new(camada, new(esquerda + (coluna - largura) / 2, topo, largura, Math.Max(1, baixo - topo)), hachurado, valor));
            }
            Empilhar(Camada.PrecoLiquido, a.PrecoLiquido, false);
            foreach (var (camada, tributos) in Camadas)
            {
                // A hachura segue a alíquota: a do ICMS está na lei até 2032, a do IBS de 2029 não.
                Empilhar(camada, tributos.Sum(a.Valor), tributos.Any(t => a.Situacoes.GetValueOrDefault(t) == Situacao.Projecao));
            }
            barras.Add(new(a.Periodo, pedacos, a.PrecoFinal, a.Situacao == Situacao.Projecao, new(esquerda, area.Y, coluna, area.Altura)));
        }
        return new(barras, area.Base - Altura(r.Hoje.PrecoFinal));
    }

    /// <summary>A base do rótulo de uma barra. Se ele fosse cair em cima da linha do preço de hoje, sobe para acima dela.</summary>
    public double BaseDoRotulo(Barra barra, double corpo, double folga)
    {
        var topo = barra.Pedacos[^1].Area.Y;
        return topo - folga - corpo < AlturaDeHoje && AlturaDeHoje < topo ? AlturaDeHoje - folga : topo - folga;
    }

    public static string Nome(Camada camada) => camada switch
    {
        Camada.PrecoLiquido => "Preço líquido",
        Camada.ImpostosDeHoje => "Impostos de hoje",
        Camada.Cbs => "CBS",
        Camada.Ibs => "IBS",
        _ => "Seletivo",
    };

    /// <summary>As cores do tema claro, usadas também no papel.</summary>
    public static string Cor(Camada camada) => camada switch
    {
        Camada.PrecoLiquido => "#C3C9D1",
        Camada.ImpostosDeHoje => "#C8501A",
        Camada.Cbs => "#1F6FD0",
        Camada.Ibs => "#008F74",
        _ => "#6A4CE2",
    };
}
