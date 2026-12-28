using Simulador.Motor;

namespace Simulador.Empresa;

/// <summary>Os encargos sobre a folha de um mês. Nulo: não calculado.</summary>
public sealed record EncargosDaFolha(decimal? Patronal, decimal? Rat, decimal? Terceiros);

/// <summary>
/// IRPJ, CSLL e contribuição sobre a folha de um mês típico, só para comparar os regimes. O período legal é o trimestre ou o
/// ano, e a lei fala em proporção por período: aqui é estimativa.
/// </summary>
public static class EncargosDoRegime
{
    /// <summary>A receita anual até a qual o serviço em geral pode usar 16% no IRPJ (Lei 9.250, art. 40).</summary>
    public const decimal LimiteDoServicoPequeno = 120_000m;

    /// <param name="receita">A receita bruta do mês, sem IPI, CBS e IBS.</param>
    /// <param name="partes">Quanto da receita é de cada atividade, de 0 a 1.</param>
    /// <param name="dia">O último dia do período: decide o acréscimo da presunção.</param>
    /// <param name="servicoPequeno">O serviço em geral usa 16% no IRPJ. A CSLL não muda.</param>
    public static (decimal Irpj, decimal Csll) Presumido(decimal receita, IReadOnlyDictionary<Presuncao, decimal> partes, DateOnly dia, ITabelas t, bool servicoPequeno = false)
    {
        decimal V(string nome) => t.Encargo(nome, dia).Valor;
        var acima = receita > 0 ? Math.Max(0, receita - V("limiteDoAcrescimo") / 12) / receita : 0;
        decimal Base(string tributo)
        {
            var presuncao = partes.Sum(x => V($"presumido{tributo}{x.Key}{(servicoPequeno && tributo == "Irpj" && x.Key == Presuncao.Servico ? "Pequeno" : "")}") * x.Value);
            return receita * presuncao / 100 * (1 + acima * V($"acrescimo{tributo}") / 100);
        }
        return (Irpj(Base("Irpj"), dia, t), Centavos(Base("Csll") * V("csll") / 100));
    }

    /// <summary>Venda em que o percentual pode ser o do combustível, pelo NCM: derivado de petróleo, gás e álcool carburante.</summary>
    public static bool PodeSerCombustivel(Grupo g) =>
        g.Area == Area.Vendas && g.Operacao is { Tipo: TipoOperacao.Mercadoria, Papel: PapelDoVendedor.Revende, CompradorRevende: false, Produto: { } ncm }
        && (ncm.StartsWith("2710", StringComparison.Ordinal) || ncm.StartsWith("2711", StringComparison.Ordinal) || ncm.StartsWith("2207", StringComparison.Ordinal));

    /// <summary>A atividade desta venda: a resposta do grupo, se couber no que ele vende, ou o padrão.</summary>
    /// <param name="doServico">A resposta única para os serviços, dos arquivos da 2.11.0.</param>
    public static Presuncao De(Grupo g, AtividadeDoServico? doServico)
    {
        if (g.Presuncao is { } resposta && Cabe(resposta, g))
        {
            return resposta;
        }
        if (g.Operacao.Tipo != TipoOperacao.Servico)
        {
            return Presuncao.Mercadoria;
        }
        return doServico switch
        {
            AtividadeDoServico.Carga => Presuncao.Carga,
            AtividadeDoServico.Passageiros => Presuncao.Passageiros,
            AtividadeDoServico.Hospitalar => Presuncao.Hospitalar,
            _ => Presuncao.Servico,
        };
    }

    /// <summary>
    /// Os grupos lidos de novo, com a atividade já respondida. Só o mesmo grupo, e só se a resposta ainda couber no que ele
    /// vende: levada a outro produto, ela mudaria a presunção e soltaria a trava do combustível.
    /// </summary>
    public static IReadOnlyList<Grupo> ManterRespostas(IEnumerable<Grupo> antes, IEnumerable<Grupo> novos)
    {
        var respostas = antes.Where(g => g.Presuncao is not null).ToDictionary(g => g.Id, g => g.Presuncao!.Value, StringComparer.Ordinal);
        return [.. novos.Select(g => g.Presuncao is null && respostas.TryGetValue(g.Id, out var r) && Cabe(r, g) ? g with { Presuncao = r } : g)];
    }

    /// <summary>
    /// Só vende serviço em geral, e até 120 mil no ano, por 12 vezes o mês: aí a profissão decide se são 16% ou 32% no IRPJ.
    /// </summary>
    public static bool PodeSerServicoPequeno(DadosDaEmpresa e)
    {
        var vendas = e.Grupos.Where(g => g.Area == Area.Vendas && g.Operacao.ValorDaOperacao != 0).ToList();
        // Uma receita de 12 meses já informada vale mais que o mês vezes 12.
        var informada = Math.Max(e.Simples?.Receita12Meses ?? 0, e.SimplesParaComparar?.Receita12Meses ?? 0);
        return vendas.Count > 0 && informada <= LimiteDoServicoPequeno && e.VendasComStFora is null or 0
            && vendas.TrueForAll(g => De(g, e.Encargos?.AtividadeDoServico) == Presuncao.Servico)
            && vendas.Sum(g => g.Operacao.ValorDaOperacao) * 12 <= LimiteDoServicoPequeno;
    }

    public static bool Cabe(Presuncao p, Grupo g) => g.Operacao.Tipo == TipoOperacao.Servico
        ? p is Presuncao.Servico or Presuncao.Carga or Presuncao.Passageiros or Presuncao.Hospitalar or Presuncao.Construcao
        : p is Presuncao.Mercadoria || (p is Presuncao.Combustivel && PodeSerCombustivel(g));

    /// <summary>Lucro negativo não paga. Prejuízo de anos anteriores, adições e exclusões ficam de fora.</summary>
    public static (decimal Irpj, decimal Csll) Real(decimal lucroDoMes, DateOnly dia, ITabelas t)
    {
        var lucro = Math.Max(0, lucroDoMes);
        return (Irpj(lucro, dia, t), Centavos(lucro * t.Encargo("csll", dia).Valor / 100));
    }

    public static EncargosDaFolha Folha(EncargosParaComparar? respostas, DateOnly dia, ITabelas t)
    {
        if (respostas?.FolhaAnual is not { } folha)
        {
            return new(null, null, null);
        }
        decimal? patronal = respostas.Desonerada != true && respostas.ProLaboreAnual is { } socios
            ? Centavos((folha + socios) / 12 * t.Encargo("patronal", dia).Valor / 100)
            : null;
        decimal? SobreAFolha(decimal? aliquota) => aliquota is { } a ? Centavos(folha / 12 * a / 100) : null;
        return new(patronal, SobreAFolha(respostas.RatFap), SobreAFolha(respostas.Terceiros));
    }

    private static decimal Irpj(decimal lucroDoMes, DateOnly dia, ITabelas t) => Centavos(
        lucroDoMes * t.Encargo("irpj", dia).Valor / 100
        + Math.Max(0, lucroDoMes - t.Encargo("limiteDoAdicional", dia).Valor) * t.Encargo("adicionalIrpj", dia).Valor / 100);

    private static decimal Centavos(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);
}
