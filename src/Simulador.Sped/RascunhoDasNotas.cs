using Simulador.Empresa;
using Simulador.Empresa.Notas;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.Sped;

/// <summary>O mês que sai das notas (XML), no mesmo rascunho do SPED: a pessoa confere antes de usar.</summary>
public static class RascunhoDasNotas
{
    public const string Regime = "regime", Lado = "lado";

    private const decimal Real = 100, Presumido = 0, Emitiu = 100, Recebeu = 0, Centavo = 0.01m;

    /// <summary>A empresa aberta e a resposta sobre o lado dizem de quem é a pasta.</summary>
    public static NotasSeparadas Separar(NotasLidas lidas, DadosDaEmpresa? aberta, IReadOnlyDictionary<string, decimal> respostas) =>
        NotasDoMes.Separar(lidas.Notas, lidas.Canceladas, aberta?.Cnpj is { } cnpj ? LeitorDaNfe.ResumoDaEmpresa(cnpj) : null,
            respostas.TryGetValue(Lado, out var lado) && lado == Recebeu);

    public static Rascunho Montar(
        NotasLidas lidas, DadosDaEmpresa? aberta, IReadOnlyDictionary<string, decimal> respostas, Hipoteses h, TabelasEmbutidas t)
    {
        var separadas = Separar(lidas, aberta, respostas);
        RegimeVendedor? respondido = respostas.TryGetValue(Regime, out var r) ? r == Real ? RegimeVendedor.LucroReal : RegimeVendedor.LucroPresumido : null;
        MesDasNotas Somar(RegimeVendedor? regime) => SomaDasNotas.Montar(separadas, aberta, regime, h, t);
        var mes = Somar(respondido);
        var falta = mes.PerguntarRegime;

        decimal SobraDe(DadosDaEmpresa empresa) =>
            CalculoDaEmpresa.Calcular(empresa, h, t).Periodos.First(m => m.Periodo.StartsWith("2027", StringComparison.Ordinal)).SobraComSaldo;

        List<Pergunta> perguntas = [];
        if (separadas.EmDuvida)
        {
            DadosDaEmpresa DoLado(decimal lado) =>
                SomaDasNotas.Montar(Separar(lidas, aberta, new Dictionary<string, decimal> { [Lado] = lado }), aberta, respondido, h, t).Empresa;
            perguntas.Add(new(Lado, "A empresa emitiu ou recebeu estas notas?", "Só com elas não dá para saber, e o programa considerou que emitiu.",
                Math.Abs(SobraDe(DoLado(Emitiu)) - SobraDe(DoLado(Recebeu))), Emitiu, [new("Emitiu: são vendas", Emitiu), new("Recebeu: são compras", Recebeu)]));
        }
        // Respondida, a pergunta continua na lista: é por ela que se pode rever.
        if (falta || (respondido is not null && Somar(null).PerguntarRegime))
        {
            var efeito = Math.Abs(SobraDe(Somar(RegimeVendedor.LucroReal).Empresa) - SobraDe(Somar(RegimeVendedor.LucroPresumido).Empresa));
            perguntas.Add(new(Regime, "A empresa é do Lucro Real ou do Presumido?", "As notas não dizem, e o programa usou o Presumido.", efeito, Real,
                [new("Lucro Real", Real), new("Lucro Presumido", Presumido)]));
        }

        List<ItemLido> itens = [];
        var e = mes.Empresa;
        var deOnde = NotasDoMes.DeOnde(lidas.Notas);
        var daPlanilha = lidas.Notas.All(n => n.DePlanilha);
        if (separadas.EmDuvida)
        {
            var disse = respostas.TryGetValue(Lado, out var lado);
            itens.Add(new(Lado, GrupoDeItens.Empresa, "Nas notas, a empresa", disse && lado == Recebeu ? "recebeu" : "emitiu",
                disse ? Como.Lido : Como.FaltaResponder, "A sua resposta"));
        }
        if (e.Grupos.Count > 0)
        {
            var simples = e.Regime == RegimeVendedor.SimplesNacional;
            itens.Add(new("regime", GrupoDeItens.Empresa, "Regime", Textos.Nome(e.Regime),
                falta ? Como.FaltaResponder : Como.Lido, daPlanilha ? "A empresa aberta" : simples ? "O código do regime nas notas" : "O PIS e a Cofins das vendas, ou a sua resposta"));
            itens.Add(new("uf", GrupoDeItens.Empresa, "Estado", e.Uf, Como.Lido, deOnde));
            if (e.Simples is { } s)
            {
                itens.Add(new("receita", GrupoDeItens.Empresa, "Receita dos últimos 12 meses", FormatoBr.Numero(s.Receita12Meses), Como.Deduzido,
                    "As vendas do mês vezes 12. Troque na Visão geral"));
            }
        }
        itens.AddRange(e.Grupos.Select(g => new ItemLido(g.Id, g.Area == Area.Vendas ? GrupoDeItens.Vendas : GrupoDeItens.Compras, g.Nome,
            FormatoBr.Numero(g.Operacao.ValorDaOperacao), Como.Lido, deOnde)));
        if (mes.Devolvido > 0)
        {
            itens.Add(new("devolvido", GrupoDeItens.Vendas, "Devoluções de venda", FormatoBr.Numero(mes.Devolvido), Como.Lido, "Já abatidas das linhas acima"));
        }
        if (mes.DevolvidoNasCompras > 0)
        {
            itens.Add(new("devolvido:c", GrupoDeItens.Compras, "Devoluções de compra", FormatoBr.Numero(mes.DevolvidoNasCompras), Como.Lido, "Já abatidas das linhas acima"));
        }
        itens.AddRange(mes.Fora.Select((f, i) => new ItemLido($"fora:{i}", GrupoDeItens.ForaDaConta,
            $"{(f.Area == Area.Vendas ? "Vendas" : "Compras")}: {(f.Itens == 1 ? "1 item" : $"{f.Itens} itens")}", FormatoBr.Numero(f.Valor), Como.ForaDaConta, deOnde, f.Motivo)));
        void Notas(string id, int quantas, string motivo)
        {
            if (quantas > 0)
            {
                itens.Add(new(id, GrupoDeItens.ForaDaConta, quantas == 1 ? "1 nota" : $"{quantas} notas", "", Como.ForaDaConta, deOnde, motivo));
            }
        }
        Notas("repetidas", separadas.Repetidas, "Nota repetida: cada uma conta uma vez.");
        Notas("canceladas", separadas.Canceladas, "Nota cancelada.");
        foreach (var (g, i) in separadas.Outras.GroupBy(o => o.Motivo).Select((g, i) => (g, i)))
        {
            Notas($"outras:{i}", g.Count(), g.Key);
        }

        List<Aviso> avisos = [.. lidas.Problemas.Concat(mes.Avisos).Select(a => new Aviso("notas", a))];
        if (Math.Abs(mes.NasNotas - mes.NosItens) >= Centavo)
        {
            avisos.Add(new("total", $"A soma dos itens das vendas difere do total das notas em {FormatoBr.Reais(Math.Abs(mes.NasNotas - mes.NosItens))}."));
        }
        if (separadas.Vendas.Count == 0)
        {
            avisos.Add(new("movimento", "Estas notas não têm vendas."));
        }
        if (separadas.SemProtocolo > 0)
        {
            avisos.Add(new("protocolo", $"{(separadas.SemProtocolo == 1 ? "1 nota está" : $"{separadas.SemProtocolo} notas estão")} sem o protocolo de autorização. Entraram na soma: confira no seu emissor se foram aceitas."));
        }
        if (lidas.Notas.Any(n => !n.DePlanilha))
        {
            avisos.Add(new("cancelamento", "O XML da nota não mostra se ela foi cancelada depois. Ponha na pasta os XML de cancelamento, ou confira no seu emissor."));
        }
        List<Conferencia> conferencias = separadas.Vendas.Count == 0 ? []
            : [new("Vendas pelas notas", mes.NosItens, mes.NasNotas, "O total de alguma nota não é a soma dos itens dela.")
            {
                // Soma as notas de todos os meses, com o que ficou fora: não é o que a conta usa.
                RotuloDaConta = "Soma dos itens",
                RotuloDoArquivo = "Total das notas",
                SeBate = "Confere: os itens somam o total das notas. São todas as notas de venda lidas, com o que ficou fora, e não o que entrou na conta.",
            }];
        return new(e, itens, perguntas, conferencias, avisos);
    }
}
