using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Empresa;

/// <summary>Os números do alto das páginas da empresa, cada um com a história em todos os períodos.</summary>
public static class IndicadoresDaEmpresa
{
    private static readonly (Camada Camada, Func<Imposto, bool> Tem)[] DasCamadas =
    [
        (Camada.ImpostosDeHoje, i => i is not (Imposto.Cbs or Imposto.Ibs or Imposto.Seletivo)),
        (Camada.Cbs, i => i == Imposto.Cbs),
        (Camada.Ibs, i => i == Imposto.Ibs),
        (Camada.Seletivo, i => i == Imposto.Seletivo),
    ];

    public static Indicador Um(ResultadoDaEmpresa r, string periodo, Medida medida, string titulo, Func<MesDaEmpresa, decimal> valor)
    {
        ValorDoPeriodo[] serie = [.. r.Periodos.Select(m => new ValorDoPeriodo(m.Periodo, valor(m), m.Situacao == Situacao.Projecao))];
        var (hoje, agora) = (valor(r.Hoje), serie.First(v => v.Periodo == periodo).Valor);
        return new(medida, titulo, agora, agora - hoje, hoje, serie);
    }

    /// <summary>Um número feito de impostos: o gráfico mostra quanto é dos de hoje, da CBS e do IBS.</summary>
    public static Indicador DosImpostos(ResultadoDaEmpresa r, string periodo, Medida medida, string titulo, Func<ImpostoDoMes, decimal> valor) =>
        Um(r, periodo, medida, titulo, m => m.Impostos.Values.Sum(valor)) with
        {
            Partes = [.. r.Periodos.Select(m => new SerieDoPeriodo(m.Periodo, [.. DasCamadas.Select(c =>
            {
                var destes = m.Impostos.Where(i => c.Tem(i.Key)).Select(i => i.Value).ToList();
                return new ParteDaBarra(c.Camada, destes.Sum(valor), destes.Any(i => i.Situacao == Situacao.Projecao));
            })]))],
        };

    public static Indicador ARecolher(ResultadoDaEmpresa r, string periodo) => DosImpostos(r, periodo, Medida.ARecolher, "A recolher", i => i.ARecolher);

    public static Indicador Creditos(ResultadoDaEmpresa r, string periodo) => DosImpostos(r, periodo, Medida.Creditos, "Créditos", i => i.Credito);

    public static Indicador Sobra(ResultadoDaEmpresa r, string periodo) => Um(r, periodo, Medida.SobraDoMes, "Sobra do mês", m => m.Sobra);

    /// <summary>Os quatro da Visão geral. Sem venda não há empate, e ficam três.</summary>
    public static IReadOnlyList<Indicador> DaEmpresa(ResultadoDaEmpresa r, IReadOnlyList<ReajusteDeEmpate> empate, string periodo)
    {
        List<Indicador> lista = [ARecolher(r, periodo), Sobra(r, periodo), Creditos(r, periodo)];
        if (empate.Count > 0)
        {
            var vendas = empate.ToDictionary(x => x.Periodo, x => x.Vendas);
            lista.Add(Um(r, periodo, Medida.VendasQueEmpatam, "Vendas que empatam no caixa", m => vendas.GetValueOrDefault(m.Periodo, m.Vendas)));
        }
        return lista;
    }
}
