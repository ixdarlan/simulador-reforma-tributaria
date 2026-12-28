using Simulador.Motor;
using Simulador.Relatorio;
using static Simulador.Relatorio.FormatoBr;

namespace Simulador.Empresa;

/// <param name="Periodo">O da conta que o número abre. Vazio quando não abre nenhuma.</param>
/// <param name="Linha">A linha da memória com este número.</param>
/// <param name="Grupo">De quem é a conta. Vazio quando é do mês inteiro.</param>
public sealed record Celula(string Texto, string Periodo = "", string Linha = "", string Grupo = "");

/// <param name="Texto">O que se lê na última coluna, quando a tabela tem uma de texto.</param>
public sealed record LinhaDaPagina(string Titulo, IReadOnlyList<Celula> Celulas, string Texto = "", bool Forte = false, bool Apoio = false);

/// <param name="TituloDoTexto">O nome da última coluna, de texto. Vazio quando não há.</param>
public sealed record TabelaDaPagina(string Titulo, IReadOnlyList<string> Colunas, IReadOnlyList<LinhaDaPagina> Linhas, string TituloDoTexto = "");

/// <summary>Uma área da empresa, pronta para mostrar: a resposta, a condição dela, os números e uma tabela.</summary>
public sealed record PaginaDaEmpresa(string Resposta, string Complemento, string Limite, IReadOnlyList<Indicador> Numeros, TabelaDaPagina Tabela)
{
    /// <summary>
    /// A tabela da planilha, quando ela não é a da tela: o que já saía, com o mesmo nome e número, e o novo no fim.
    /// Nula quando a planilha é a tela.
    /// </summary>
    public TabelaDaPagina? DoArquivo { get; init; }

    /// <summary>O que a conta avisa e a página ainda não diz. Já estão na frente do limite; a planilha os leva à parte.</summary>
    public IReadOnlyList<string> Avisos { get; init; } = [];
}

/// <summary>O que cada página da empresa diz. Só texto e conta, sem desenho.</summary>
public static partial class PaginasDaEmpresa
{
    public const string Estimativa = "Estimativa para decidir. Não serve para pagar imposto.";

    /// <summary>Com mais que isto, a tela mostra os maiores e soma o resto em uma linha. A planilha leva todos.</summary>
    public const int LinhasNaTela = 200;

    private const string Nada = "—";

    public static PaginaDaEmpresa VisaoGeral(ContasDaEmpresa c, string periodo)
    {
        var (e, hoje, m) = (c.Empresa, c.Hoje, c.Mes(periodo));
        var quando = Quando(m);
        var (imposto, sobra) = (m.ARecolher - hoje.ARecolher, m.Sobra - hoje.Sobra);
        string resposta;
        if (Arredondado(c, imposto) && Arredondado(c, sobra))
        {
            resposta = $"Em {quando}, o mês da empresa fica {(Igual(imposto) && Igual(sobra) ? "" : "quase ")}igual ao de hoje.";
        }
        else
        {
            var recolhe = Mesmo(c, imposto) is { } recolhido ? $"você recolhe {recolhido} de hoje" : $"você recolhe {AMais(imposto)} por mês";
            var fica = Mesmo(c, sobra) is { } sobrado ? $"e sobra {sobrado}"
                : !Arredondado(c, imposto) && imposto > 0 && sobra > 0 ? $"e ainda sobram {AMais(sobra)}"
                : !Arredondado(c, imposto) && imposto < 0 && sobra < 0 ? $"mas sobram {AMais(sobra)}"
                : $"e sobram {AMais(sobra)}";
            resposta = $"Em {quando} {recolhe}, {fica}.";
        }

        List<LinhaDaPagina> linhas = [];
        void Area(string titulo, string id, string porQue) => linhas.Add(new(titulo,
            [Do(hoje, id), Do(m, id), new(Variacao(hoje.Valor(id), m.Valor(id)), m.Periodo, id)], porQue));
        void SoAgora(string titulo, string id, string porQue)
        {
            if (m.Valor(id) != 0)
            {
                linhas.Add(new(titulo, [new(Nada), Do(m, id), new("")], porQue));
            }
        }
        var nada = c.Periodo(periodo)!.EhTeste;
        Area("Vendas", "vendas", nada ? "Ainda valem os impostos de hoje" : c.Segura ? "Preço mantido" : "Preço com o imposto todo repassado");
        if (c.Grupos(Empresa.Area.Compras).Any())
        {
            Area("Compras", "compras.custo", nada ? "Ainda valem os impostos de hoje" : PorQueDasCompras(c, m));
        }
        if (c.Grupos(Empresa.Area.Despesas).Any())
        {
            Area("Despesas", "despesas.custo", nada ? "Ainda valem os impostos de hoje" : PorQueDasDespesas(c, m));
        }
        Area("Fiscal", "aRecolher", nada ? "Ainda valem os impostos de hoje" : PorQueDoFiscal(c, m));
        SoAgora("Caixa", "split.maximo", "Sai no recebimento, quando o split chegar");
        SoAgora("Estoque", "estoque.parcela", PorQueDoEstoque(c, m));
        Area("Resultado", "sobra", "Antes de folha, IRPJ e CSLL");
        var comSaldo = hoje.SaldoCredor + m.SaldoCredor > 0;
        if (comSaldo)
        {
            Area(SaldoNaTela, "saldoCredor", "Não entra na sobra: fica para abater depois");
        }

        if (Parcial(c))
        {
            resposta = "Parcial: " + Minuscula(resposta);
        }
        TabelaDaPagina tabela = new("Área", [Textos.NaRegua(CalculoHoje.Id), Textos.NaRegua(periodo), "Diferença"], linhas, "O que mexe");
        return ComOSaldoDoEmpate(c, Avisar(c, new(resposta, DeOndeVemASobra(c, m, CondicaoDoPreco(c, periodo)), Estimativa, IndicadoresDaEmpresa.DaEmpresa(c.Resultado, c.Empate, periodo), tabela)
        {
            DoArquivo = comSaldo ? ComASobraDeSempre(tabela, "Resultado",
                [new(Numero(hoje.SobraComSaldo)), new(Numero(m.SobraComSaldo)), new(Variacao(hoje.SobraComSaldo, m.SobraComSaldo))], SaldoNaTela) : null,
        }));
    }

    public static PaginaDaEmpresa Vendas(ContasDaEmpresa c, string periodo, int maximo = LinhasNaTela)
    {
        var (hoje, m) = (c.Hoje, c.Mes(periodo));
        var grupos = c.Grupos(Area.Vendas).ToList();
        var precos = c.PrecosQueMantemASobra(periodo);
        var repassando = c.Repassando.Periodos.First(x => x.Periodo == periodo);
        var mudancas = grupos.Where(g => precos.ContainsKey(g.Id)).Select(g => Porcentagem(c.Grupo(g.Id, CalculoHoje.Id).Preco, precos[g.Id])).ToList();
        var subiriam = Porcentagem(hoje.Vendas, repassando.Vendas);

        var quando = Quando(m);
        var (resposta, complemento) = c.Periodo(periodo)!.EhTeste
            ? ($"Em {quando}, os preços ainda não mudam.", "Os impostos de hoje continuam valendo.")
            : mudancas.Count == 0
                ? ($"Repassando todo o imposto, suas vendas vão de {Reais(hoje.Vendas)} para {Reais(repassando.Vendas)} em {quando}.",
                    c.Empresa is { Regime: RegimeVendedor.SimplesNacional, PorForaDoDas: true } ? "" : "Para ver o preço que deixa sobrar o mesmo, o produto precisa ter o mesmo nome em Vendas e em Compras.")
                : ($"Para sobrar o mesmo de hoje, {Mudam(mudancas)} em {quando}.",
                    subiriam == 0 ? "Repassando tudo, eles ficariam iguais." : $"Repassando tudo, {(subiriam > 0 ? "subiriam" : "cairiam")} {UmaCasa(Math.Abs(subiriam))}.");

        // As duas colunas de diferença não batem por causa do crédito das compras.
        if (mudancas.Count > 0 && m.Creditos > 0 && subiriam != 0 && !c.Periodo(periodo)!.EhTeste)
        {
            complemento += " " + (subiriam > 0 && mudancas.Max() < subiriam ? "Não precisa subir tanto: depois do crédito, as compras custam menos."
                : subiriam > 0 && mudancas.Min() > subiriam ? "Precisa subir mais: mesmo com o crédito, as compras custam mais."
                : "A diferença entre as duas colunas é o efeito do crédito das compras.");
        }

        LinhaDaPagina Linha(Grupo g)
        {
            var (antes, depois) = (c.Grupo(g.Id, CalculoHoje.Id), c.GrupoRepassando(g.Id, periodo));
            // A conta aberta é a da empresa como ela está: repassando ou segurando.
            var conta = c.Segura ? new Celula(Numero(depois.Preco)) : new Celula(Numero(depois.Preco), periodo, "precoFinal", g.Id);
            return new(g.Nome,
            [
                new(Numero(antes.Preco), CalculoHoje.Id, "precoFinal", g.Id), conta, new(Variacao(antes.Preco, depois.Preco)),
                precos.TryGetValue(g.Id, out var preco) ? new(Numero(preco)) : new(Nada),
                precos.ContainsKey(g.Id) ? new(ComDuasCasas(antes.Preco, preco)) : new(Nada),
            ]);
        }
        var (mostrados, resto) = Cortar(grupos, maximo, g => c.Grupo(g.Id, CalculoHoje.Id).Preco);
        List<LinhaDaPagina> linhas = [.. mostrados.Select(Linha)];
        if (resto.Count > 0)
        {
            var (antes, depois) = (resto.Sum(g => c.Grupo(g.Id, CalculoHoje.Id).Preco), resto.Sum(g => c.GrupoRepassando(g.Id, periodo).Preco));
            linhas.Add(new($"Outros {resto.Count}", [new(Numero(antes)), new(Numero(depois)), new(Variacao(antes, depois)), new(Nada), new(Nada)], Apoio: true));
        }
        linhas.Add(new("Total", [Do(hoje, "vendas"), c.Segura ? new(Numero(repassando.Vendas)) : Do(m, "vendas"), new(Variacao(hoje.Vendas, repassando.Vendas)), new(""), new("")], Forte: true));

        return Avisar(c, new(resposta, complemento, "A conta é por produto, com a mesma quantidade vendida. Ela não prevê quem deixa de comprar.",
            [
                IndicadoresDaEmpresa.Um(c.Resultado, periodo, Medida.Vendas, "Vendas", x => x.Vendas),
                IndicadoresDaEmpresa.DosImpostos(c.Resultado, periodo, Medida.Debitos, "Impostos das vendas", i => i.Debito),
                IndicadoresDaEmpresa.Um(c.Resultado, periodo, Medida.CreditoDosClientes, "Crédito dos clientes", x => x.Valor("clientes.credito")),
            ],
            new("Produto", ["Hoje", "Repassando", "Diferença", "Para sobrar igual", "Diferença"], linhas)));
    }

    public static PaginaDaEmpresa Compras(ContasDaEmpresa c, string periodo, int maximo = LinhasNaTela)
    {
        var (e, hoje, m) = (c.Empresa, c.Hoje, c.Mes(periodo));
        var grupos = c.Grupos(Area.Compras, Area.Despesas).ToList();
        var mudou = m.CustoDepoisDoCredito - hoje.CustoDepoisDoCredito;
        var resposta = m.Creditos == 0
            ? $"Em {Quando(m)} você paga {Reais(m.Compras)} aos fornecedores, e nada volta como crédito."
            : $"Em {Quando(m)} você paga {Reais(m.Compras)} aos fornecedores, e {Reais(m.Creditos)} voltam como crédito.";
        var complemento = $"Depois do crédito, as compras custam {Reais(m.CustoDepoisDoCredito)}: {(Mesmo(c, mudou) is { } custo ? $"{custo} que hoje" : $"{AMais(mudou)} que hoje")}."
            + (e.Regime == RegimeVendedor.SimplesNacional ? " A conta mantém o preço de compra de hoje."
                : e.RepasseDosFornecedores == 100 ? "" : $" Isso se os fornecedores repassarem {Porcento(e.RepasseDosFornecedores)} do que muda no imposto deles.");

        LinhaDaPagina Linha(Grupo g)
        {
            var (antes, depois) = (c.Grupo(g.Id, CalculoHoje.Id), c.Grupo(g.Id, periodo));
            var temConta = c.Memoria(periodo, g.Id).Any(l => l.Id == "custo");
            return new(g.Nome,
            [
                new(Numero(antes.Fica), CalculoHoje.Id, temConta ? "custo" : "precoFinal", g.Id),
                new(Numero(depois.Preco), periodo, "precoFinal", g.Id),
                temConta ? new(Numero(depois.Imposto), periodo, "creditos", g.Id) : new(Numero(depois.Imposto)),
                new(Numero(depois.Fica), periodo, temConta ? "custo" : "precoFinal", g.Id),
                new(Variacao(antes.Fica, depois.Fica)),
            ]);
        }
        var (mostrados, resto) = Cortar(grupos, maximo, g => c.Grupo(g.Id, CalculoHoje.Id).Preco);
        List<LinhaDaPagina> linhas = [.. mostrados.Select(Linha)];
        if (resto.Count > 0)
        {
            var (antes, depois) = (resto.Select(g => c.Grupo(g.Id, CalculoHoje.Id)).ToList(), resto.Select(g => c.Grupo(g.Id, periodo)).ToList());
            linhas.Add(new($"Outros {resto.Count}",
            [
                new(Numero(antes.Sum(g => g.Fica))), new(Numero(depois.Sum(g => g.Preco))), new(Numero(depois.Sum(g => g.Imposto))), new(Numero(depois.Sum(g => g.Fica))),
                new(Variacao(antes.Sum(g => g.Fica), depois.Sum(g => g.Fica))),
            ], Apoio: true));
        }
        linhas.Add(new("Total", [Do(hoje, "custo"), Do(m, "compras"), Do(m, "creditos"), Do(m, "custo"), new(Variacao(hoje.CustoDepoisDoCredito, m.CustoDepoisDoCredito))], Forte: true));

        return Avisar(c, new(resposta, complemento, "Salário não dá crédito. Juros de empréstimo, só na parte acima da Selic: ficam fora daqui.",
            [
                IndicadoresDaEmpresa.Um(c.Resultado, periodo, Medida.CustoDepoisDoCredito, "Custo depois do crédito", x => x.CustoDepoisDoCredito),
                IndicadoresDaEmpresa.Um(c.Resultado, periodo, Medida.NaNota, "Na nota", x => x.Compras),
                IndicadoresDaEmpresa.Creditos(c.Resultado, periodo),
                IndicadoresDaEmpresa.Um(c.Resultado, periodo, Medida.SemCredito, "Sem crédito", x => x.Valor("semCredito")),
            ],
            new("Compra", ["Custo hoje", "Na nota", "Crédito", "Custo", "Diferença"], linhas)));
    }

    public static PaginaDaEmpresa Fiscal(ContasDaEmpresa c, string periodo)
    {
        var (hoje, m) = (c.Hoje, c.Mes(periodo));
        var p = c.Periodo(periodo)!;
        var mudou = m.ARecolher - hoje.ARecolher;
        var resposta = $"Você recolhe {Reais(m.ARecolher)} por mês em {Quando(m)}: {(Mesmo(c, mudou) is { } recolhido ? $"{recolhido} de hoje" : AMais(mudou))}.";
        var oIcms = Recolhe(m, Imposto.Icms) - Recolhe(hoje, Imposto.Icms);
        var doSaldo = $"Além disso, o crédito das compras passa do imposto em {Reais(m.SaldoCredor)}. É saldo credor, que fica fora da sobra e abate os próximos meses; o de CBS e IBS pode ser pedido de volta.";
        var complemento = p.EhTeste ? "Os impostos de hoje continuam valendo."
            : oIcms > 0.02m && c.Hipoteses.NovosNaBaseDoIcmsEIss ? $"O ICMS sobe {Reais(oIcms)}, porque CBS e IBS entram na base dele. Esse ponto ainda está em aberto."
            : m.SaldoCredor > 0 ? doSaldo
            : c.Empresa.Regime == RegimeVendedor.SimplesNacional && !c.Empresa.PorForaDoDas ? "No Simples, CBS e IBS vão dentro do DAS." : "";

        List<LinhaDaPagina> linhas = [];
        foreach (var i in hoje.Impostos.Keys.Union(m.Impostos.Keys).Order())
        {
            var id = CalculoDaEmpresa.IdDe(i);
            var agora = m.Impostos.GetValueOrDefault(i);
            var antes = hoje.Impostos.GetValueOrDefault(i);
            if ((agora?.Debito ?? 0) + (agora?.Credito ?? 0) + (antes?.Debito ?? 0) + (antes?.Credito ?? 0) == 0)
            {
                continue;
            }
            var existe = agora is not null && agora.Debito + agora.Credito != 0;
            linhas.Add(new(CalculoDaEmpresa.Nome(i),
            [
                antes is null ? new(Nada) : Do(hoje, $"{id}.aRecolher"),
                existe ? Do(m, $"{id}.debito") : new(Nada),
                !existe ? new(Nada) : i == Imposto.Das ? new(Nada) : Do(m, $"{id}.credito"),
                existe ? Do(m, $"{id}.aRecolher") : new(Nada),
            ], existe ? Calendario.NaTela(i, p, c.Tabelas) : "Acabou"));
        }
        linhas.Add(new("Total", [Do(hoje, "aRecolher"), Do(m, "debitos"), Do(m, "creditos"), Do(m, "aRecolher")], Forte: true));

        List<Indicador> numeros =
        [
            IndicadoresDaEmpresa.ARecolher(c.Resultado, periodo),
            IndicadoresDaEmpresa.DosImpostos(c.Resultado, periodo, Medida.Debitos, "Débitos", i => i.Debito),
            IndicadoresDaEmpresa.Creditos(c.Resultado, periodo),
        ];
        if (c.Resultado.Periodos.Append(hoje).Any(x => x.SaldoCredor > 0))
        {
            numeros.Add(IndicadoresDaEmpresa.DosImpostos(c.Resultado, periodo, Medida.SaldoCredor, "Saldo credor", i => i.SaldoCredor));
        }
        return Avisar(c, new(resposta, complemento, "O vencimento é o do primeiro mês do período. Feriado do estado ou da cidade pode adiantar o dia.", numeros,
            new("Imposto", ["Hoje", "Débito", "Crédito", "A recolher"], linhas, "Vence")), dizOSaldo: complemento == doSaldo);
    }

    public static PaginaDaEmpresa Caixa(ContasDaEmpresa c, string periodo)
    {
        var (e, hoje, m) = (c.Empresa, c.Hoje, c.Mes(periodo));
        var giro = m.Valor("split.giro");
        var split = m.Valor("split.maximo");
        var resposta = split == 0
            ? $"Em {Quando(m)}, o dinheiro entra e sai como hoje: ficam {Reais(m.Sobra)} no mês."
            : giro == 0 ? "Quando o split começar, o giro da empresa não muda."
            : $"Quando o split começar, a empresa {(giro < 0 ? "perde" : "ganha")} cerca de {Reais(Math.Abs(giro))} de giro, uma vez.";
        var complemento = split == 0 ? "" : "Ele ainda não tem data para as vendas ao consumidor. " + (giro > 0
            ? "Ganha porque hoje a empresa paga o imposto antes de receber do cliente."
            : "Split é o banco separar o imposto na hora em que o cliente paga.");

        LinhaDaPagina Linha(string titulo, string id, bool forte = false) =>
            new(titulo, [Do(hoje, id), Do(m, id), new(ComSinal(m.Valor(id) - hoje.Valor(id)), m.Periodo, id)], Forte: forte);
        LinhaDaPagina SoAgora(string titulo, string id) => new(titulo, [new(Nada), Do(m, id), new("")]);
        List<LinhaDaPagina> linhas = [Linha("Entra das vendas", "vendas"), Linha("Sai para fornecedores e despesas", "compras"), Linha("Sai para impostos", "aRecolher")];
        var comSaldo = hoje.SaldoCredor + m.SaldoCredor > 0;
        linhas.Add(Linha("Fica", "sobra", forte: true));
        var fica = linhas[^1];
        if (comSaldo)
        {
            linhas.Add(Linha(SaldoNaTela, "saldoCredor"));
        }
        List<Indicador> numeros = [IndicadoresDaEmpresa.Um(c.Resultado, periodo, Medida.Fica, "Fica no mês", x => x.Sobra), IndicadoresDaEmpresa.ARecolher(c.Resultado, periodo)];
        if (split != 0)
        {
            linhas.Add(SoAgora("Split: no máximo, por mês", "split.maximo"));
            linhas.Add(SoAgora("Split: no mínimo, se o crédito já abateu", "split.minimo"));
            foreach (var dias in new[] { 0, 30, 60 }.Append(e.DiasParaReceber).Distinct().Order())
            {
                linhas.Add(new(dias == 0 ? "Giro, se o cliente paga à vista" : $"Giro, se o cliente paga em {dias} dias",
                    [new(Nada), dias == e.DiasParaReceber ? Do(m, "split.giro") with { Texto = ComSinal(giro) } : new(ComSinal(GiroDoSplit.Estimar(split, dias))), new("")], Apoio: dias != e.DiasParaReceber));
            }
        }
        if (c.Resultado.Periodos.Any(x => x.Valor("split.maximo") != 0))
        {
            numeros.Add(IndicadoresDaEmpresa.Um(c.Resultado, periodo, Medida.SplitNoMaximo, "Split, no máximo", x => x.Valor("split.maximo")));
        }
        TabelaDaPagina tabela = new("No mês", ["Hoje", Textos.NaRegua(periodo), "Diferença"], linhas);
        // No arquivo, o saldo continua onde estava, antes do que fica.
        LinhaDaPagina[] deSempre =
        [
            .. linhas.Take(3), Linha("Volta como saldo credor", "saldoCredor"),
            fica with { Celulas = [new(Numero(hoje.SobraComSaldo)), new(Numero(m.SobraComSaldo)), new(ComSinal(m.SobraComSaldo - hoje.SobraComSaldo))] },
        ];
        return Avisar(c, new(resposta, complemento, "O giro é uma estimativa simples: o imposto do mês pelos dias que ele fica no caixa hoje, 45 em média.", numeros, tabela)
        {
            DoArquivo = comSaldo ? tabela with { Linhas = [.. deSempre, .. linhas.Skip(5), fica with { Titulo = fica.Titulo + ComoNaTela }] } : null,
        });
    }

    public static PaginaDaEmpresa Resultado(ContasDaEmpresa c, string periodo)
    {
        var (e, hoje, m) = (c.Empresa, c.Hoje, c.Mes(periodo));
        var fim = c.Resultado.Periodos[^1];
        var mudou = m.Sobra - hoje.Sobra;
        var resposta = $"No fim do mês sobram {Reais(m.Sobra)} em {Quando(m)}: {(Mesmo(c, mudou) is { } sobrado ? $"{sobrado} que hoje" : $"{AMais(mudou)} que hoje")}.";
        var complemento = e.OutrasDespesas > 0
            ? $"Depois de pessoal, juros e outras despesas, ficam {Reais(m.Valor("antesDoIrpj"))} antes de IRPJ e CSLL."
            : "Falta tirar folha, juros, IRPJ e CSLL. Com as outras despesas na Visão geral, a conta vai até antes do IRPJ.";
        MesDaEmpresa[] meses = [.. new[] { hoje, m, fim }.DistinctBy(x => x.Periodo)];
        LinhaDaPagina Linha(string titulo, string id, bool tira = false, bool forte = false) =>
            new(titulo, [.. meses.Select(x => Do(x, id) with { Texto = Numero(tira ? -x.Valor(id) : x.Valor(id)) })], Forte: forte);
        var comSaldo = meses.Any(x => x.SaldoCredor > 0);
        List<LinhaDaPagina> linhas =
        [
            Linha("Vendas", "vendas"), Linha("Impostos das vendas", "debitos", tira: true), Linha("Venda sem impostos", "vendaSemImpostos", forte: true),
            Linha("Mercadorias, depois do crédito", "compras.custo", tira: true), Linha("Despesas, depois do crédito", "despesas.custo", tira: true),
        ];
        if (comSaldo)
        {
            linhas.Add(Linha(SaldoNaConta, "saldoCredor", tira: true));
        }
        linhas.Add(Linha("Sobra do mês", "sobra", forte: true));
        List<Indicador> numeros = [IndicadoresDaEmpresa.Sobra(c.Resultado, periodo), IndicadoresDaEmpresa.Um(c.Resultado, periodo, Medida.VendaSemImpostos, "Venda sem impostos", x => x.Vendas - x.Debitos)];
        if (e.OutrasDespesas > 0)
        {
            linhas.Add(Linha("Pessoal, juros e outras despesas", "outrasDespesas", tira: true));
            linhas.Add(Linha("Antes de IRPJ e CSLL", "antesDoIrpj", forte: true));
            numeros.Add(IndicadoresDaEmpresa.Um(c.Resultado, periodo, Medida.AntesDoIrpj, "Antes de IRPJ e CSLL", x => x.Valor("antesDoIrpj")));
        }
        TabelaDaPagina tabela = new("No mês", [.. meses.Select(x => Textos.NaRegua(x.Periodo))], linhas);
        TabelaDaPagina? arquivo = null;
        if (comSaldo)
        {
            arquivo = ComASobraDeSempre(tabela, "Sobra do mês", [.. meses.Select(x => new Celula(Numero(x.SobraComSaldo)))], SaldoNaConta);
            if (e.OutrasDespesas > 0)
            {
                arquivo = ComASobraDeSempre(arquivo, "Antes de IRPJ e CSLL", [.. meses.Select(x => new Celula(Numero(x.SobraComSaldo - e.OutrasDespesas)))]);
            }
        }
        return Avisar(c, new(resposta, complemento, "O programa não calcula IRPJ nem CSLL.", numeros, tabela) { DoArquivo = arquivo });
    }

    private const string SaldoNaTela = "Saldo credor, para usar depois";
    private const string SaldoNaConta = "Saldo credor, que não virou dinheiro";

    // O nome diz que é o número da tela: no arquivo, a linha de sempre continua somando o saldo.
    private const string ComoNaTela = ", sem o saldo credor (como na tela)";

    /// <summary>A linha volta a ser a de sempre, com o saldo somado. A da tela, e a do saldo, vão para o fim.</summary>
    private static TabelaDaPagina ComASobraDeSempre(TabelaDaPagina tela, string titulo, IReadOnlyList<Celula> deSempre, string? saldo = null)
    {
        var daTela = tela.Linhas.Single(l => l.Titulo == titulo);
        return tela with
        {
            Linhas =
            [
                .. tela.Linhas.Where(l => l.Titulo != saldo).Select(l => l.Titulo == titulo ? l with { Celulas = deSempre } : l),
                .. tela.Linhas.Where(l => l.Titulo == saldo),
                daTela with { Titulo = titulo + ComoNaTela },
            ],
        };
    }

    private static string CondicaoDoPreco(ContasDaEmpresa c, string periodo)
    {
        if (c.Periodo(periodo)!.EhTeste)
        {
            return "Os impostos de hoje continuam valendo.";
        }
        var (hoje, repassando, segurando) = (c.Hoje, c.Repassando.Periodos.First(m => m.Periodo == periodo), c.Segurando.Periodos.First(m => m.Periodo == periodo));
        var mudou = Porcentagem(hoje.Vendas, repassando.Vendas);
        if (hoje.Vendas == 0)
        {
            return "";
        }
        if (mudou == 0)
        {
            return "Isso sem mudar o preço.";
        }
        var preco = $"{UmaCasa(Math.Abs(mudou))} {(mudou > 0 ? "maior" : "menor")}";
        if (c.Segura)
        {
            var premissa = PorFora(c) && mudou > 0 ? " " + PremissaDoPrecoMaior : "";
            return $"Preço de hoje. Repassando tudo, o preço fica {preco} e sobram {Reais(repassando.Sobra)}.{SemOSaldo(repassando, segurando)}{premissa}";
        }
        var diferenca = segurando.Sobra - hoje.Sobra;
        var perto = Math.Abs(diferenca) <= Math.Abs(hoje.Sobra) / 100 || Arredondado(c, diferenca) ? "quase o mesmo" : AMais(diferenca) + " que hoje";
        return $"Preço {preco}. Mantendo o de hoje, sobram {Reais(segurando.Sobra)}, {perto}.{SemOSaldo(segurando, repassando)}";
    }

    /// <summary>A sobra do outro jeito de formar o preço também não soma o saldo. Quando só ele tem saldo, nada mais na página diz.</summary>
    private static string SemOSaldo(MesDaEmpresa citado, MesDaEmpresa naTela) =>
        citado.SaldoCredor > 0 && naTela.SaldoCredor == 0 ? " Esse valor não conta o saldo credor, que volta depois." : "";

    /// <summary>
    /// O aviso do saldo credor fala das vendas que empatam quando a conta da tela tem saldo. O volume de empate é outro,
    /// e pode ter saldo mesmo quando ela não tem.
    /// </summary>
    private static PaginaDaEmpresa ComOSaldoDoEmpate(ContasDaEmpresa c, PaginaDaEmpresa pagina)
    {
        if (c.Resultado.Periodos.Any(m => m.SaldoCredor > 0) || !c.Empate.Any(x => x.ComSaldo))
        {
            return pagina;
        }
        const string aviso = "\"Vendas que empatam no caixa\" não conta o saldo credor que sobra nesse volume de vendas, e que volta depois.";
        return pagina with { Limite = $"{aviso} {pagina.Limite}", Avisos = [.. pagina.Avisos, aviso] };
    }

    /// <summary>
    /// A sobra muda pelo que as vendas rendem sem os impostos e pelo que as compras custam depois do crédito.
    /// Sem dizer qual dos dois, pagar mais imposto e sobrar mais parece engano.
    /// </summary>
    private static string DeOndeVemASobra(ContasDaEmpresa c, MesDaEmpresa m, string condicao)
    {
        var hoje = c.Hoje;
        var sobra = m.Sobra - hoje.Sobra;
        if (c.Periodo(m.Periodo)!.EhTeste || Arredondado(c, sobra))
        {
            return condicao;
        }
        var saldo = m.SaldoCredor - hoje.SaldoCredor;
        var doSaldo = Arredondado(c, saldo) ? "" : $"O crédito que passa do débito, fora da sobra, fica {AMais(saldo)}.";
        var vendas = m.Valor("vendaSemImpostos") - hoje.Valor("vendaSemImpostos");
        var compras = m.CustoDepoisDoCredito - hoje.CustoDepoisDoCredito;
        var credito = m.Creditos > 0 ? "depois do crédito, " : "";
        var custam = $"compras e despesas{(m.Creditos > 0 ? ", depois do crédito," : "")} custam {AMais(compras)}";
        var motivo = Arredondado(c, vendas) && Arredondado(c, compras) ? ""
            : Arredondado(c, vendas)
            ? $"A sobra a {(sobra > 0 ? "mais" : "menos")} vem das compras: {credito}compras e despesas custam {AMais(compras)}."
            : Arredondado(c, compras) ? $"A diferença vem das vendas: sem os impostos, elas rendem {AMais(vendas)}."
            : $"Sem os impostos, as vendas rendem {AMais(vendas)}, e {custam}.";
        var noPreco = !c.Segura && m.ARecolher - hoje.ARecolher is var aMais && aMais > 0 && !Arredondado(c, aMais) && sobra > 0 ? "O imposto a mais entra no preço. " : "";
        return noPreco + string.Join(' ', new[] { motivo, doSaldo, condicao }.Where(x => x.Length > 0));
    }

    private static string PorQueDasCompras(ContasDaEmpresa c, MesDaEmpresa m)
    {
        if (c.Empresa.Regime == RegimeVendedor.SimplesNacional)
        {
            return c.Empresa.PorForaDoDas ? "Com o preço do fornecedor de hoje, o crédito de CBS e IBS abate"
                : "Dentro do DAS não há crédito, e o preço do fornecedor é o de hoje";
        }
        var antes = c.Grupos(Area.Compras).Sum(g => c.Grupo(g.Id, CalculoHoje.Id).Imposto);
        var depois = c.Grupos(Area.Compras).Sum(g => c.Grupo(g.Id, m.Periodo).Imposto);
        return depois <= antes ? "Muda o preço do fornecedor"
            : c.Empresa.Regime == RegimeVendedor.LucroReal ? "O crédito de CBS toma o lugar do de PIS e Cofins"
            : "O fornecedor passa a dar crédito de CBS";
    }

    private static string PorQueDasDespesas(ContasDaEmpresa c, MesDaEmpresa m)
    {
        var ganham = c.Grupos(Area.Despesas).Where(g => c.Grupo(g.Id, m.Periodo).Imposto > c.Grupo(g.Id, CalculoHoje.Id).Imposto).Select(g => g.Nome).ToList();
        return ganham.Count switch
        {
            0 => c.Empresa.Regime == RegimeVendedor.SimplesNacional ? "O preço do fornecedor é o de hoje" : "Muda o preço do fornecedor",
            1 => $"{ganham[0]} dá crédito",
            2 => $"{ganham[0]} e {ComMinuscula(ganham[1])} dão crédito",
            var n => $"{n} despesas dão crédito",
        };
    }

    /// <summary>Cada período é um mês típico: quem lê precisa saber que não são doze no ano.</summary>
    private static string PorQueDoEstoque(ContasDaEmpresa c, MesDaEmpresa m)
    {
        var ano = c.Periodo(m.Periodo)!.Inicio.Year;
        var quantas = EstoqueDeAbertura.PorAno(EstoqueDeAbertura.Pedido(c.Empresa, c.Hipoteses)).FirstOrDefault(a => a.Ano == ano).Parcelas;
        var noAno = $"{quantas} das {EstoqueDeAbertura.Parcelas} parcelas {(quantas == 1 ? "cai" : "caem")} em {ano}";
        var naoAbatido = m.Valor("estoque.naoAbatido");
        return naoAbatido > 0 ? $"{noAno}; {Reais(naoAbatido)} não abatido neste mês" : noAno;
    }

    private static string PorQueDoFiscal(ContasDaEmpresa c, MesDaEmpresa m)
    {
        if (c.Empresa.Regime == RegimeVendedor.SimplesNacional)
        {
            return c.Empresa.PorForaDoDas ? "CBS e IBS saem do DAS e são pagos à parte" : "CBS e IBS vão dentro do DAS";
        }
        var icms = Recolhe(m, Imposto.Icms) - Recolhe(c.Hoje, Imposto.Icms);
        return icms > 0.02m && c.Hipoteses.NovosNaBaseDoIcmsEIss ? "ICMS maior: CBS e IBS entram na base dele"
            : m.Impostos.GetValueOrDefault(Imposto.Icms, new(0, 0, default)).Debito + m.Impostos.GetValueOrDefault(Imposto.Iss, new(0, 0, default)).Debito == 0 ? "Só CBS e IBS"
            : string.CompareOrdinal(m.Periodo, "2029") >= 0 ? "O IBS toma aos poucos o lugar do ICMS e do ISS"
            : "A CBS toma o lugar do PIS e da Cofins";
    }

    /// <summary>
    /// O que a conta avisa vem antes do limite da página: primeiro o que muda o total, depois o que explica.
    /// Quem já fala do saldo credor com as próprias palavras não repete.
    /// </summary>
    private static PaginaDaEmpresa Avisar(ContasDaEmpresa c, PaginaDaEmpresa pagina, bool dizOSaldo = false)
    {
        var avisos = Avisos(c, dizOSaldo);
        var numeros = c.Empresa.Regime == RegimeVendedor.SimplesNacional ? [.. pagina.Numeros.Select(n => n with { Arredondamento = CentavosDoSimples })] : pagina.Numeros;
        return pagina with { Limite = string.Join(' ', [.. avisos, pagina.Limite]), Avisos = avisos, Numeros = numeros };
    }

    /// <summary>Quando nada entra na conta por falta de resposta sobre monofásico: o que falta e onde se responde. Nulo nos outros casos.</summary>
    public static string? FaltaResponder(ContasDaEmpresa c) =>
        c.Resultado.Grupos.Count == 0 && CalculoDaEmpresa.OQueResponder(c.Resultado.ForaDaConta, c.Hipoteses, c.Tabelas) is { Count: > 0 } falta
            ? string.Join(' ', falta)
            : null;

    /// <summary>O que a conta da empresa avisa, na ordem em que a página diz.</summary>
    public static IReadOnlyList<string> Avisos(ContasDaEmpresa c, bool dizOSaldo = false)
    {
        var fora = c.Resultado.ForaDaConta;
        List<string> avisos = [];
        if (fora.Count > 0)
        {
            avisos.Add($"{(fora.Count == 1 ? $"{fora[0].Nome} ficou" : $"{fora.Count} itens ficaram")} fora da conta: {Reais(fora.Sum(g => g.Operacao.ValorDaOperacao))} por mês{ParteFora(c.Empresa, fora)}.");
            avisos.AddRange(CalculoDaEmpresa.OQueResponder(fora, c.Hipoteses, c.Tabelas));
        }
        ComSt(c.Empresa, avisos);
        void Levar(string codigo, string antes = "")
        {
            if (c.Resultado.Avisos.FirstOrDefault(a => a.Codigo == codigo) is { } aviso)
            {
                avisos.Add(antes + aviso.Texto);
            }
        }
        Levar("sublimite", AcimaDoSublimite);
        DeCoerencia(c.Empresa, avisos);
        Levar("falta-responder");
        // O prazo de uso sai sempre; quem já fala do saldo com as próprias palavras só não repete o que ele é.
        string[] doSaldo = [.. c.Resultado.Avisos.Where(a => a.Codigo == "saldo-credor-prazo" || (a.Codigo == "saldo-credor" && !dizOSaldo)).Select(a => a.Texto)];
        if (doSaldo.Length > 0)
        {
            avisos.Add(string.Join(' ', doSaldo));
        }
        avisos.AddRange(c.Resultado.Avisos.Where(a => a.Codigo.StartsWith("simples-monofasico", StringComparison.Ordinal)).Select(a => a.Texto));
        Levar("monofasico-revenda");
        DaEfd(c.Resultado.Avisos, avisos);
        // Segurando o preço, a frase vai junto da única sobra repassando, na condição do preço.
        if (PorFora(c) && !c.Segura)
        {
            avisos.Add(PremissaDoPrecoMaior);
        }
        return avisos;
    }

    private static bool PorFora(ContasDaEmpresa c) => c.Empresa is { Regime: RegimeVendedor.SimplesNacional, PorForaDoDas: true };

    // Por fora, repassar tudo sobe o preço, e a sobra maior não vale como comparação com ficar no DAS.
    private const string PremissaDoPrecoMaior = "Supõe que os clientes aceitam o preço maior, com a mesma quantidade vendida. Para comparar com ficar no DAS, use o mesmo preço.";

    // Um por texto, com os nomes juntos: com a lista da EFD inteira, um por produto não caberia na página.
    private static void DaEfd(IReadOnlyList<Aviso> daConta, List<string> avisos)
    {
        const int Textos = 3, Nomes = 3;
        var porTexto = daConta.Where(a => a.Codigo == "pis-cofins-efd" && a.De is not null)
            .GroupBy(a => a.Texto[(a.De!.Length + 2)..], a => a.De!)
            .ToList();
        foreach (var grupo in porTexto.Take(Textos))
        {
            var nomes = grupo.ToList();
            var quem = string.Join(", ", nomes.Take(Nomes)) + (nomes.Count > Nomes ? $" e mais {nomes.Count - Nomes}" : "");
            avisos.Add($"{quem}: {grupo.Key}");
        }
        var resto = porTexto.Skip(Textos).Sum(g => g.Count());
        if (resto > 0)
        {
            avisos.Add($"Outros {resto} produtos também têm aviso sobre o PIS e a Cofins da EFD.");
        }
    }

    /// <summary>
    /// O PDF do contrato pode ir ao cliente ou ao fornecedor. Só leva o que muda os números dele, em contrato de venda: o sublimite
    /// e, se a vigência alcança o monofásico, o DAS que pode estar errado e o que o crédito do comprador tem em dúvida.
    /// Do que é da empresa, só diz que a conta está incompleta, sem o motivo.
    /// </summary>
    public static IReadOnlyList<string> AvisosDoContrato(ContasDaEmpresa c, Grupo contrato)
    {
        if (contrato.Area != Area.ContratosDeVenda)
        {
            return [];
        }
        var venda = CalculoDaEmpresa.ParaAConta(contrato, c.Empresa, c.Tabelas).Operacao;
        // Contrato que começa depois do monofásico não leva os avisos dele.
        var alcanca = contrato.Vigencia is not { } v || v.Inicio < c.Hipoteses.InicioDaCobranca;
        var avisos = new List<string>();
        if (c.Resultado.Avisos.Any(a => a.Codigo == "sublimite"))
        {
            avisos.Add("Esta conta está incompleta: não inclui parte do ICMS, do ISS e do IBS.");
        }
        // Sem a resposta, sem a conta de quem fabrica ou no Anexo errado, o DAS de hoje pode estar errado.
        else if (alcanca && Comparador.AvisosDaEmpresa(venda, c.Hipoteses, c.Tabelas).Any(a => a.Codigo is "simples-monofasico-bebidas" or "simples-monofasico-fabrica" or "simples-monofasico-confirmar" or "simples-monofasico-anexo"))
        {
            avisos.Add("Esta conta está incompleta: o imposto de hoje pode ser diferente do mostrado.");
        }
        if (alcanca)
        {
            // O crédito é do comprador, e vai com o motivo. Só estes dois: um aviso novo não vai a terceiros sem revisão.
            avisos.AddRange(Comparador.AvisosDoCredito(venda, c.Hipoteses, c.Tabelas).Where(a => a.Codigo is "simples-monofasico-credito" or "simples-monofasico-atacado").Select(a => a.Texto));
        }
        return avisos;
    }

    /// <summary>
    /// Os números do contrato de quem é do Simples saem da alíquota efetiva do DAS, e quem recebe o PDF pode estimar a receita.
    /// Vai só para a tela. Vazio quando não há o que avisar.
    /// </summary>
    public static string AvisoAntesDoPdf(DadosDaEmpresa e, Grupo contrato) =>
        e.Regime == RegimeVendedor.SimplesNacional && contrato.Area == Area.ContratosDeVenda
            ? "Os valores deste PDF permitem estimar a receita da empresa. Confira antes de enviar."
            : "";

    // O texto da conta não diz a palavra, e quem lê precisa saber de que faixa se fala.
    private const string AcimaDoSublimite = "Receita em 12 meses acima do sublimite do Simples. ";

    private const decimal LimiteDoPresumido = 78_000_000m;

    /// <summary>
    /// Receita, mês e limite do regime que não combinam, quase sempre um zero a mais. Só avisa: a conta segue como foi digitada.
    /// O "três vezes a média" não é da lei: é a folga para o mês forte de quem vende por época.
    /// </summary>
    private static void DeCoerencia(DadosDaEmpresa e, List<string> avisos)
    {
        var mes = e.Grupos.Where(g => g.Area == Area.Vendas).Sum(g => g.Operacao.ValorDaOperacao) + (e.VendasComStFora ?? 0);
        var ano = 12 * mes;
        if (e.Regime == RegimeVendedor.SimplesNacional && e.Simples is { } s)
        {
            if (ano > Validador.LimiteDoSimples)
            {
                avisos.Add($"Vendendo {Reais(mes)} por mês, o ano passa de {Reais(Validador.LimiteDoSimples)}, o limite do Simples. Confira as vendas do mês e a receita em 12 meses.");
            }
            else if (ano > 3 * s.Receita12Meses)
            {
                avisos.Add($"As vendas do mês ({Reais(mes)}) passam de três vezes a média da receita em 12 meses informada ({Reais(s.Receita12Meses / 12)} por mês). Confira os dois valores.");
            }
        }
        // Lei 9.718, art. 13: vale a receita do ano anterior. Quem passa fica no Lucro Real no ano seguinte (art. 14, I).
        else if (e.Regime == RegimeVendedor.LucroPresumido && ano > LimiteDoPresumido)
        {
            avisos.Add($"Vendendo {Reais(mes)} por mês, o ano passa de {Reais(LimiteDoPresumido)}, o limite do Lucro Presumido: quem passa vai para o Lucro Real no ano seguinte. Confira as vendas do mês.");
        }
    }

    /// <summary>" (5% das compras)": a parte de cada área que ficou fora, sobre tudo o que a empresa tem nela.</summary>
    private static string ParteFora(DadosDaEmpresa e, IReadOnlyList<Grupo> fora)
    {
        List<string> partes = [];
        foreach (var (area, nome) in new[] { (Area.Vendas, "das vendas"), (Area.Compras, "das compras"), (Area.Despesas, "das despesas") })
        {
            var valor = fora.Where(g => g.Area == area).Sum(g => g.Operacao.ValorDaOperacao);
            if (valor > 0)
            {
                partes.Add($"{Quanto(valor, e.Grupos.Where(g => g.Area == area).Sum(g => g.Operacao.ValorDaOperacao))} {nome}");
            }
        }
        return partes.Count == 0 ? "" : $" ({string.Join(" e ", partes)})";
    }

    private static string Quanto(decimal parte, decimal total) =>
        100 * parte / total < 1 ? "menos de 1%" : $"{decimal.Round(100 * parte / total, 0, MidpointRounding.AwayFromZero):0}%";

    /// <summary>O que veio com ICMS-ST fala do arquivo: continua verdade se a pessoa digitar essas vendas depois.</summary>
    private static void ComSt(DadosDaEmpresa e, List<string> avisos)
    {
        List<string> semSaber = [];
        // Os grupos somados das notas levam "nfe:" no nome de dentro. Sem grupo nenhum, não dá para saber de onde veio.
        var quem = e.Grupos.Count == 0 ? "Os arquivos trouxeram"
            : e.Grupos.Any(g => g.Id.StartsWith("nfe:", StringComparison.Ordinal)) ? "As notas trouxeram" : "A EFD trouxe";
        foreach (var (nome, area, valor) in new[] { ("vendas", Area.Vendas, e.VendasComStFora), ("compras", Area.Compras, e.ComprasComStFora) })
        {
            var grupos = e.Grupos.Where(g => g.Area == area).ToList();
            if (valor is { } st && st > 0)
            {
                var parte = Quanto(st, st + grupos.Sum(g => g.Operacao.ValorDaOperacao));
                avisos.Add($"{quem} {Reais(st)} por mês de {nome} com ICMS-ST ({parte} das {nome}), que ficaram fora da conta.");
            }
            else if (valor is null && grupos.Any(g => g.Origem != OrigemDoDado.Informado && g.DeOnde?.Contains("EFD", StringComparison.Ordinal) == true))
            {
                semSaber.Add(nome);
            }
        }
        if (semSaber.Count > 0)
        {
            avisos.Add($"Este arquivo não guarda se havia {string.Join(" e ", semSaber)} com ICMS-ST. Importe a EFD de novo para conferir.");
        }
    }

    private static string Mudam(List<decimal> mudancas)
    {
        var (menor, maior) = (mudancas.Min(), mudancas.Max());
        static string Sinal(decimal x) => x == 0 ? "0%" : (x > 0 ? "+" : "−") + UmaCasa(Math.Abs(x));
        return mudancas.Count == 1 ? menor == 0 ? "o preço não muda" : $"o preço muda {Sinal(menor)}"
            : menor == maior ? menor == 0 ? "seus preços não mudam" : $"seus preços mudam {Sinal(menor)}"
            : $"seus preços mudam de {Sinal(menor)} a {Sinal(maior)}";
    }

    private static (List<Grupo> Mostrados, List<Grupo> Resto) Cortar(List<Grupo> grupos, int maximo, Func<Grupo, decimal> tamanho)
    {
        if (grupos.Count <= maximo)
        {
            return (grupos, []);
        }
        var porTamanho = grupos.OrderByDescending(tamanho).ToList();
        return (porTamanho[..maximo], porTamanho[maximo..]);
    }

    private static Celula Do(MesDaEmpresa m, string linha) => new(Numero(m.Valor(linha)), m.Periodo, linha);

    private static decimal Recolhe(MesDaEmpresa m, Imposto i) => m.Impostos.GetValueOrDefault(i)?.ARecolher ?? 0;

    private static string Quando(MesDaEmpresa m) => Textos.NaFrase(m.Periodo) + (m.Situacao == Situacao.Projecao ? " (projeção)" : "");

    private static bool Igual(decimal diferenca) => Math.Abs(diferenca) <= Indicador.Tolerancia;

    // No Simples o preço não muda, e os arredondamentos dos produtos somam centavos que não são ganho nem perda.
    private const decimal CentavosDoSimples = 1m;

    private static bool Arredondado(ContasDaEmpresa c, decimal diferenca) =>
        Igual(diferenca) || (c.Empresa.Regime == RegimeVendedor.SimplesNacional && Math.Abs(diferenca) < CentavosDoSimples);

    /// <summary>"o mesmo" ou "quase o mesmo". Nulo quando mudou de verdade.</summary>
    private static string? Mesmo(ContasDaEmpresa c, decimal diferenca) => Igual(diferenca) ? "o mesmo" : Arredondado(c, diferenca) ? "quase o mesmo" : null;

    private static string AMais(decimal diferenca) => $"{Reais(Math.Abs(diferenca))} a {(diferenca > 0 ? "mais" : "menos")}";

    private static decimal Porcentagem(decimal antes, decimal depois) => antes == 0 ? 0 : decimal.Round((depois / antes - 1) * 100, 1, MidpointRounding.AwayFromZero);

    private static string UmaCasa(decimal porcentagem) => SemZeros(porcentagem) + "%";

    private static string ComDuasCasas(decimal antes, decimal depois) => antes == 0 ? "" : ComSinal(decimal.Round((depois / antes - 1) * 100, 2, MidpointRounding.AwayFromZero)) + "%";

    private static string ComMinuscula(string nome) => nome.Length > 1 && char.IsLower(nome[1]) ? char.ToLowerInvariant(nome[0]) + nome[1..] : nome;
}
