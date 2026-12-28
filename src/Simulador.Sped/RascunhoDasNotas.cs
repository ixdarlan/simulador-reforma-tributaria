using Simulador.Empresa;
using Simulador.Empresa.Notas;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.Sped;

/// <summary>O mês que sai das notas (XML), no mesmo rascunho do SPED: a pessoa confere antes de usar.</summary>
public static class RascunhoDasNotas
{
    public const string Regime = "regime", Lado = "lado", Receita = "receita", RegimeDoFornecedor = "fornecedor.regime:", AnexoDoFornecedor = "fornecedor.anexo:";

    /// <summary>
    /// De cada tipo, os fornecedores que mais vendem. Os outros ficam com o suposto, e a tabela diz. Cada um custa duas contas
    /// do mês inteiro, na linha da tela: por isso o corte vem antes da conta.
    /// </summary>
    private const int MaximoDeFornecedores = 5;

    private const decimal Real = 100, Presumido = 0, Emitiu = 100, Recebeu = 0, Centavo = 0.01m, Comercio = 1, Industria = 2;

    private static string NomeDoAnexo(AnexoSimples anexo) => anexo == AnexoSimples.II ? "Indústria (Anexo II)" : "Comércio (Anexo I)";

    // Sem o nome, que não se guarda: os números das notas dizem de quem se fala.
    private static string Quem(FornecedorDasNotas f) =>
        f.Chave.Length == 0 ? "O fornecedor das compras da planilha"
        : f.Chave == SomaDasNotas.SemCnpj ? $"Quem vendeu sem CNPJ, nas notas {string.Join(", ", f.Notas.Take(3))}{(f.Notas.Count > 3 ? $" e mais {f.Notas.Count - 3}" : "")},"
        : $"O fornecedor {(f.Notas.Count == 1 ? $"da nota {f.Notas[0]}" : $"das notas {string.Join(", ", f.Notas.Take(3))}{(f.Notas.Count > 3 ? $" e mais {f.Notas.Count - 3}" : "")}")}{(f.Uf.Length > 0 ? $" ({f.Uf})" : "")}";

    /// <summary>A empresa aberta e a resposta sobre o lado dizem de quem é a pasta.</summary>
    public static NotasSeparadas Separar(NotasLidas lidas, DadosDaEmpresa? aberta, IReadOnlyDictionary<string, decimal> respostas) =>
        NotasDoMes.Separar(lidas.Notas, lidas.Canceladas, aberta?.Cnpj is { } cnpj ? LeitorDaNfe.ResumoDaEmpresa(cnpj) : null,
            respostas.TryGetValue(Lado, out var lado) && lado == Recebeu);

    /// <summary>A receita é em reais, até o limite do Simples. As outras perguntas das notas são de escolher.</summary>
    public static bool Aceita(string pergunta, decimal resposta) => pergunta == Receita && resposta is > 0 and <= Validador.LimiteDoSimples;

    public static Rascunho Montar(
        NotasLidas lidas, DadosDaEmpresa? aberta, IReadOnlyDictionary<string, decimal> respostas, Hipoteses h, TabelasEmbutidas t)
    {
        var separadas = Separar(lidas, aberta, respostas);
        RegimeVendedor? respondido = respostas.TryGetValue(Regime, out var r) ? r == Real ? RegimeVendedor.LucroReal : RegimeVendedor.LucroPresumido : null;
        Dictionary<string, decimal> DeCada(string prefixo) =>
            respostas.Where(x => x.Key.StartsWith(prefixo, StringComparison.Ordinal)).ToDictionary(x => x.Key[prefixo.Length..], x => x.Value, StringComparer.Ordinal);
        var sem = new SemNasNotas(
            respostas.TryGetValue(Receita, out var receita) && Aceita(Receita, receita) ? receita : null,
            DeCada(RegimeDoFornecedor).ToDictionary(x => x.Key, x => x.Value == Real ? RegimeVendedor.LucroReal : RegimeVendedor.LucroPresumido),
            DeCada(AnexoDoFornecedor).ToDictionary(x => x.Key, x => x.Value == Industria ? AnexoSimples.II : AnexoSimples.I));
        MesDasNotas Somar(RegimeVendedor? regime, SemNasNotas? outra = null) => SomaDasNotas.Montar(separadas, aberta, regime, h, t, outra ?? sem);
        var mes = Somar(respondido);
        var falta = mes.PerguntarRegime;

        decimal SobraDe(DadosDaEmpresa empresa) =>
            CalculoDaEmpresa.Calcular(empresa, h, t).Periodos.First(m => m.Periodo.StartsWith("2027", StringComparison.Ordinal)).SobraComSaldo;

        List<Pergunta> perguntas = [];
        if (separadas.EmDuvida)
        {
            DadosDaEmpresa DoLado(decimal lado) =>
                SomaDasNotas.Montar(Separar(lidas, aberta, new Dictionary<string, decimal> { [Lado] = lado }), aberta, respondido, h, t, sem).Empresa;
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

        var e = mes.Empresa;
        // Março em diante: com a cobrança começando em março, janeiro de 2027 ainda é igual a hoje e não mostraria diferença.
        decimal DepoisDaTroca(SemNasNotas com) =>
            CalculoDaEmpresa.Calcular(Somar(respondido, com).Empresa, h, t).Periodos.Last(m => m.Periodo.StartsWith("2027", StringComparison.Ordinal)).SobraComSaldo;
        decimal Efeito(SemNasNotas um, SemNasNotas outro) => Math.Abs(DepoisDaTroca(um) - DepoisDaTroca(outro));

        // A empresa aberta que pode ser a das notas já diz a receita: não há o que perguntar.
        var supoeReceita = e.Simples is not null && Somar(respondido, sem with { Receita12Meses = null }).Empresa.Simples != aberta?.Simples;
        if (supoeReceita)
        {
            var suposta = Somar(respondido, sem with { Receita12Meses = null }).Empresa.Simples!.Receita12Meses;
            var exemplo = suposta * 2 <= Validador.LimiteDoSimples ? suposta * 2 : decimal.Round(suposta / 2, 2);
            perguntas.Add(new(Receita, "Quanto a empresa faturou nos últimos 12 meses?",
                $"As notas não dizem, e o programa usou as vendas do mês vezes 12: {FormatoBr.Reais(suposta)}.",
                Efeito(sem with { Receita12Meses = null }, sem with { Receita12Meses = exemplo }), exemplo, EmReais: true));
        }
        IReadOnlyDictionary<string, T> Com<T>(IReadOnlyDictionary<string, T>? ditos, string chave, T valor) =>
            new Dictionary<string, T>(ditos ?? new Dictionary<string, T>(), StringComparer.Ordinal) { [chave] = valor };
        // Os que mais vendem viram pergunta, do maior efeito para o menor; respondida, ela continua na lista.
        List<(FornecedorDasNotas Quem, Pergunta Pergunta)> Perguntar(string prefixo, IReadOnlyList<FornecedorDasNotas> quem, Func<FornecedorDasNotas, Pergunta> pergunta) =>
            [.. quem.Where((f, i) => i < MaximoDeFornecedores || respostas.ContainsKey(prefixo + f.Chave))
                .Select(f => (f, pergunta(f))).Where(x => x.Item2.EfeitoEmReais >= Centavo).OrderByDescending(x => x.Item2.EfeitoEmReais)];

        var doRegime = Perguntar(RegimeDoFornecedor, mes.SemRegime, f => new(RegimeDoFornecedor + f.Chave, $"{Quem(f)} é do Lucro Real ou do Presumido?",
            "As notas dele não dizem, e o programa usou o Lucro Real.",
            Efeito(sem with { Regimes = Com(sem.Regimes, f.Chave, RegimeVendedor.LucroReal) }, sem with { Regimes = Com(sem.Regimes, f.Chave, RegimeVendedor.LucroPresumido) }),
            Presumido, [new("Lucro Real", Real), new("Lucro Presumido", Presumido)]));
        var doAnexo = Perguntar(AnexoDoFornecedor, mes.DoSimples, f => new(AnexoDoFornecedor + f.Chave, $"{Quem(f)}, do Simples, é comércio ou indústria?",
            $"As notas não dizem o anexo. Pelo CFOP, o programa usou {NomeDoAnexo(f.Anexo!.Value)}, com a receita dele suposta em {FormatoBr.Reais(SomaDasNotas.ReceitaDoFornecedor)}.",
            Efeito(sem with { Anexos = Com(sem.Anexos, f.Chave, AnexoSimples.I) }, sem with { Anexos = Com(sem.Anexos, f.Chave, AnexoSimples.II) }),
            Industria, [new(NomeDoAnexo(AnexoSimples.I), Comercio), new(NomeDoAnexo(AnexoSimples.II), Industria)]));
        perguntas.AddRange(doRegime.Concat(doAnexo).Select(x => x.Pergunta));

        List<ItemLido> itens = [];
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
                var disse = sem.Receita12Meses is not null;
                itens.Add(new(Receita, GrupoDeItens.Empresa, "Receita dos últimos 12 meses", FormatoBr.Numero(s.Receita12Meses), !supoeReceita || disse ? Como.Lido : Como.Deduzido,
                    !supoeReceita ? "A empresa aberta" : disse ? "A sua resposta" : "As vendas do mês vezes 12, até você responder"));
            }
        }
        foreach (var (f, p) in doRegime.Concat(doAnexo))
        {
            var disse = respostas.TryGetValue(p.Id, out var resposta);
            var valor = p.Id.StartsWith(RegimeDoFornecedor, StringComparison.Ordinal)
                ? Textos.Nome(disse && resposta == Presumido ? RegimeVendedor.LucroPresumido : RegimeVendedor.LucroReal)
                : NomeDoAnexo(disse ? resposta == Industria ? AnexoSimples.II : AnexoSimples.I : f.Anexo!.Value);
            var suposicao = f.Anexo is null ? "Suposto: as notas não dizem" : $"Suposto pelo CFOP, com a receita dele em {FormatoBr.Reais(SomaDasNotas.ReceitaDoFornecedor)}";
            itens.Add(new(p.Id, GrupoDeItens.Compras, Quem(f), valor, disse ? Como.Lido : Como.Deduzido, disse ? "A sua resposta" : suposicao));
        }
        var semPergunta = mes.SemRegime.Count + mes.DoSimples.Count - doRegime.Count - doAnexo.Count;
        if (mes.SemRegime.Count > MaximoDeFornecedores || mes.DoSimples.Count > MaximoDeFornecedores)
        {
            itens.Add(new("fornecedor.outros", GrupoDeItens.Compras, "Outros fornecedores", semPergunta == 1 ? "1" : $"{semPergunta}", Como.Deduzido,
                "Ficam com o suposto: Lucro Real, ou o anexo pelo CFOP"));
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
