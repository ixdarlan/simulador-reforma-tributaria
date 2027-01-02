using Simulador.Motor;
using Simulador.Relatorio;
using static Simulador.Relatorio.FormatoBr;

namespace Simulador.Empresa;

/// <summary>Estoque, máquinas e contratos: o que tem data para acabar, e por isso não está no mês da empresa.</summary>
public static partial class PaginasDaEmpresa
{
    public static PaginaDaEmpresa Estoque(ContasDaEmpresa c, string periodo, int maximo = LinhasNaTela)
    {
        var (e, m) = (c.Empresa, c.Mes(periodo));
        var credito = EstoqueDeAbertura.Total(EstoqueDeAbertura.ComDireito(e, c.Tabelas));
        var real = e.Regime == RegimeVendedor.LucroReal;
        var parcela = m.Valor("estoque.parcela");
        var bens = c.Bens.Where(b => c.Bem(b.Id) is not null).ToList();
        var fora = c.Bens.Where(b => c.Bem(b.Id) is null).ToList();
        BemNoPeriodo Bem(Grupo b, string quando) => c.Bem(b.Id)!.First(x => x.Periodo == quando);

        var resposta = credito > 0 ? $"O estoque de {EstoqueDeAbertura.DataDoEstoque(c.Hipoteses)} dá {Reais(credito)} de crédito, em {EstoqueDeAbertura.Parcelas} parcelas de {Reais(EstoqueDeAbertura.Parcela(credito))}."
            : bens.Count > 0 ? OsBens()
            : real && e.Inventario.Count > 0 ? "No Lucro Real, nenhum item da lista dá crédito novo."
            : real ? "No Lucro Real, só a lista de itens mostra se o estoque dá crédito."
            : e.Regime == RegimeVendedor.SimplesNacional ? "No Simples, o estoque não dá esse crédito."
            : "Nenhum item do estoque dá crédito.";
        const string SoMonofasico = "No Lucro Real, contam só os itens com PIS e Cofins cobrados na fábrica, como remédio, perfume, autopeça, pneu, veículo e cigarro.";
        var complemento = credito > 0 ? $"{PorAno()} É preciso pedir {EstoqueDeAbertura.FimDoPrazo(c.Hipoteses)}. Ele só abate a CBS, e o que passar da CBS do mês não volta em dinheiro."
                + (real ? " " + SoMonofasico : "") + (bens.Count > 0 ? " " + OsBens() : "")
            : real && e.EstoqueComCredito > 0 ? SoMonofasico + (e.Inventario.Count == 0 ? " Traga a lista com o NCM de cada item." : " O resto já deu crédito na compra.")
            : "";

        MesDaEmpresa[] meses = [.. new[] { c.Hoje, m, c.Resultado.Periodos[^1] }.DistinctBy(x => x.Periodo)];
        List<LinhaDaPagina> linhas = [];
        if (credito > 0)
        {
            linhas.Add(new("Crédito do estoque, por mês", [.. meses.Select(x => x.Valor("estoque.parcela") is 0 ? new Celula(Nada) : Do(x, "estoque.parcela"))], Forte: true));
            if (meses.Any(x => x.Valor("estoque.naoAbatido") > 0))
            {
                linhas.Add(new("Não abatido neste mês", [.. meses.Select(x => x.Valor("estoque.naoAbatido") is 0 ? new Celula(Nada) : Do(x, "estoque.naoAbatido"))], Apoio: true));
            }
            linhas.Add(new("CBS a recolher, sem ele", [.. meses.Select(x => x.Impostos.ContainsKey(Imposto.Cbs) ? Do(x, "cbs.aRecolher") : new(Nada))], Apoio: true));
        }
        foreach (var b in bens.Take(maximo))
        {
            LinhaDaPagina Linha(string titulo, Func<BemNoPeriodo, decimal> valor, string id, bool forte = false) =>
                new(titulo, [.. meses.Select(x => Bem(b, x.Periodo) is var n && valor(n) != 0 ? new Celula(Numero(valor(n)), x.Periodo, id, b.Id) : new(Nada))], Forte: forte, Apoio: !forte);
            // Quem não toma crédito não tem a linha do custo: ele é o preço.
            var temCusto = c.Bem(b.Id)![0].Memoria.Any(l => l.Id == "custo");
            linhas.Add(Linha(b.Nome, x => x.Preco, "precoFinal", forte: true));
            linhas.Add(Linha("Crédito na hora", x => x.CreditoNaHora, "creditos"));
            linhas.Add(Linha("Custo depois dele", x => x.Custo, temCusto ? "custo" : "precoFinal"));
            linhas.Add(Linha($"ICMS por mês, em {BensDoAtivo.MesesDoIcms} vezes", x => x.IcmsPorMes, "bem.icms"));
        }
        if (bens.Count > maximo)
        {
            linhas.Add(new($"Outros {bens.Count - maximo}", [.. meses.Select(x => new Celula(Numero(bens.Skip(maximo).Sum(b => Bem(b, x.Periodo).Preco))))], Apoio: true));
        }

        List<Indicador> numeros = [];
        if (credito > 0)
        {
            numeros.Add(IndicadoresDaEmpresa.Um(c.Resultado, periodo, Medida.CreditoDoEstoque, "Crédito do estoque, por mês", x => x.Valor("estoque.parcela")));
            numeros.Add(IndicadoresDaEmpresa.Um(c.Resultado, periodo, Medida.CbsARecolher, "CBS a recolher, sem ele", x => x.Impostos.ContainsKey(Imposto.Cbs) ? x.Valor("cbs.aRecolher") : 0));
        }
        if (bens.Count > 0)
        {
            numeros.Add(IndicadoresDaEmpresa.Um(c.Resultado, periodo, Medida.CreditoDosBens, "Máquinas: crédito na hora", x => bens.Sum(b => Bem(b, x.Periodo).CreditoNaHora)));
            numeros.Add(IndicadoresDaEmpresa.Um(c.Resultado, periodo, Medida.CustoDosBens, "Máquinas: custo", x => bens.Sum(b => Bem(b, x.Periodo).Custo)));
        }
        var limite = fora.Count > 0 ? $"{(fora.Count == 1 ? $"{fora[0].Nome} ficou" : $"{fora.Count} bens ficaram")} fora da conta. "
            : e.Inventario.Count == 0 && credito > 0 ? "Conta sobre o estoque inteiro. Item comprado com alíquota zero ou isento não entra. " : "";
        // A lei permite ainda a parte do estoque com crédito vedado por receita cumulativa (art. 381, III), que o programa não sabe medir.
        if (real && e.EstoqueComCredito > 0)
        {
            limite += "Quem tem parte da receita no cumulativo pode ter mais crédito, que fica fora desta conta. ";
        }
        var compras = e.Inventario.Select(i => (Item: i, Compra: EstoqueDeAbertura.Compra(i.Codigo, c.Tabelas))).ToList();
        if (e.Regime != RegimeVendedor.SimplesNacional && compras.Any(x => x.Compra is CompraDoItem.BebidaFria or CompraDoItem.TalvezBebidaFria))
        {
            limite += "Bebidas frias em estoque têm crédito próprio: o PIS e a Cofins informados na nota de compra (Lei 15.588/2026, art. 39). Não entram nas 12 parcelas e o programa ainda não calcula. A Receita vai regulamentar. ";
        }
        if (e.Regime == RegimeVendedor.LucroPresumido && compras.Any(x => x.Compra == CompraDoItem.TalvezBebidaFria && x.Item.ForaDoCredito))
        {
            limite += "Há item que pode ser bebida fria e está desmarcado: marque se não for. ";
        }
        var naoAbatido = m.Valor("estoque.naoAbatido");
        var aviso = naoAbatido == 0 ? ""
            : $"{Reais(naoAbatido)} não abatido neste mês: {(c.Periodo(periodo)!.EhTeste ? "ainda não há CBS cobrada" : "a CBS das vendas é menor que a parcela")}. ";
        return new(resposta, complemento, aviso + limite + "Nada disto está na sobra do mês, porque acaba.", numeros, new("Estoque e máquinas", [.. meses.Select(x => Textos.NaRegua(x.Periodo))], linhas));

        string PorAno()
        {
            var anos = EstoqueDeAbertura.PorAno(EstoqueDeAbertura.Pedido(e, c.Hipoteses));
            var uma = EstoqueDeAbertura.Parcela(credito);
            return $"São {anos[0].Parcelas} parcelas em {anos[0].Ano} ({Reais(anos[0].Parcelas * uma)}) e {anos[1].Parcelas} em {anos[1].Ano} ({Reais(anos[1].Parcelas * uma)}).";
        }

        string OsBens()
        {
            var (hoje, agora) = (bens.Sum(b => Bem(b, CalculoHoje.Id).Custo), bens.Sum(b => Bem(b, periodo).Custo));
            var nome = bens.Count == 1 ? $"{bens[0].Nome} custa" : $"As {bens.Count} máquinas custam";
            return $"{nome} {Reais(agora)} em {Quando(m)}, depois do crédito: {(Mesmo(c, agora - hoje) is { } mesmo ? $"{mesmo} que hoje" : $"{AMais(agora - hoje)} que hoje")}.";
        }
    }

    /// <summary>Um contrato por vez: somar preços de contratos diferentes não responde a pergunta de nenhum.</summary>
    public static PaginaDaEmpresa Contrato(ContasDaEmpresa c, string id, string periodo)
    {
        if (c.Contrato(id) is not { } k)
        {
            var g = c.Empresa.Grupos.First(x => x.Id == id);
            return new($"O programa não calcula {(g.Nome.Length > 0 ? g.Nome : "este contrato")}.", c.MotivoSemConta(g) ?? "Falta o valor do mês.", "", [], new("Período", [], []));
        }
        var (v, compra) = (k.Contrato.Vigencia!, k.Contrato.Area == Area.ContratosDeCompra);
        var ate = $"até {Mes(v.Fim)}";
        var (menos, mais) = (k.AMenos, k.ACobrar);
        var quem = compra ? "para o fornecedor" : "";
        string DeSobra(decimal x) => $"{(quem.Length > 0 ? "sobram " + quem : "sobram")} {Reais(Math.Abs(x))} a {(x > 0 ? "menos" : "mais")}";
        var resposta = Igual(menos) && Igual(mais) ? $"O preço combinado aguenta {ate}: nada muda."
            : v.PrecoTravado ? $"Com o preço travado, {(Arredondado(c, menos) ? $"sobra quase o mesmo{(compra ? " " + quem : "")}" : DeSobra(menos))} {ate}."
            : Mesmo(c, mais) is { } pago ? $"Com os impostos somados ao preço, {(compra ? "você paga" : "o cliente paga")} {pago} {ate}."
            : $"Com os impostos somados ao preço, {(compra ? "você paga" : "o cliente paga")} {AMais(mais)} {ate}.";
        var complemento = Arredondado(c, mais) ? ""
            : !v.PrecoTravado ? compra ? "O fornecedor não perde: o contrato repassa o imposto." : "A empresa não perde: o contrato repassa o imposto."
            : mais < 0 ? $"Para sobrar o mesmo, o preço poderia cair {Reais(-mais)} no período."
            : compra ? $"Para ele, sobrar o mesmo pede {Reais(mais)} a mais no período. Conte com um pedido de reajuste."
            : $"Para sobrar o mesmo, seria preciso cobrar {Reais(mais)} a mais no período." + (k.Contrato.Operacao.CompradorEhEmpresa ? " O seu cliente ganha crédito de CBS e IBS. É o argumento para reajustar." : "");

        List<LinhaDaPagina> linhas = [new("Hoje", [new(Numero(k.PrecoDeHoje), CalculoHoje.Id, "precoFinal", Repassando(id)), new(""), new(Numero(k.SobraDeHoje), CalculoHoje.Id, "precoLiquido", Travado(id)), new("")])];
        linhas.AddRange(k.Periodos.Where(p => p.Meses > 0).Select(p => new LinhaDaPagina($"{Textos.NaRegua(p.Periodo)} ({Meses(p.Meses)})",
        [
            new(Numero(p.PrecoIgual), p.Periodo, "precoFinal", Repassando(id)),
            new(Numero(k.ACobrarEm(p)), p.Periodo, $"aCobrar.{p.Periodo}", id),
            new(Numero(p.SobraTravada), p.Periodo, "precoLiquido", Travado(id)),
            new(Numero(k.AMenosEm(p)), p.Periodo, $"aMenos.{p.Periodo}", id),
        ])));
        linhas.Add(new($"Total ({Meses(k.Periodos.Sum(p => p.Meses))})", [new(""), new(Numero(mais), periodo, "aCobrar", id), new(""), new(Numero(menos), periodo, "aMenos", id)], Forte: true));

        Indicador Um(Medida medida, string titulo, decimal hoje, Func<ContratoNoPeriodo, decimal> valor)
        {
            ValorDoPeriodo[] serie = [.. k.Periodos.Select(p => new ValorDoPeriodo(p.Periodo, valor(p), p.Situacao == Situacao.Projecao))];
            var agora = serie.First(x => x.Periodo == periodo).Valor;
            return new(medida, titulo, agora, agora - hoje, hoje, serie);
        }
        return new(resposta, complemento, compra ? "Entre empresas, a reforma não dá direito a reajuste: é negociação." : DireitoAoReajuste(k.Contrato.Operacao),
            [Um(Medida.PrecoDoContrato, "Preço para sobrar o mesmo", k.PrecoDeHoje, p => p.PrecoIgual), Um(Medida.SobraDoContrato, "Sobra com o preço travado", k.SobraDeHoje, p => p.SobraTravada)],
            new("Período", ["Para sobrar igual", "A cobrar a mais", "Travado, sobra", "A menos"], linhas));
    }

    /// <summary>De quem é a conta do mês: o preço novo ou o travado. Sem sufixo, a do contrato inteiro.</summary>
    public static string Repassando(string contrato) => contrato + "#repassando";

    public static string Travado(string contrato) => contrato + "#travado";

    private static string DireitoAoReajuste(Operacao op) => op.Comprador == TipoComprador.Governo
        ? "Com o governo há direito a reequilíbrio: pedido durante o contrato, com esta conta, e decisão em 90 dias, que podem dobrar (LC 214, arts. 373 a 377)."
        : "Entre particulares, a reforma não dá direito a reajuste: é negociação.";

    private static string Meses(int quantos) => quantos == 1 ? "1 mês" : $"{quantos} meses";

    private static string Mes(DateOnly dia) => $"{dia.Month:00}/{dia.Year}";
}
