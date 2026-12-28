using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Empresa.Notas;

public enum ListaDoCliente { TomaCredito, PagaTudo, FaltaResponder }

/// <param name="Preco">O que se paga pelos itens que entram na conta.</param>
/// <param name="Credito">O que quem compra recupera. Nulo: não se sabe se toma crédito.</param>
public sealed record ValoresDoParceiro(decimal Preco, decimal? Credito)
{
    public decimal? Custo => Preco - Credito;
}

/// <param name="Valor">O total dos itens da nota. Negativo na devolução.</param>
public sealed record NotaNaCarteira(string Numero, string Serie, DateOnly? Emissao, decimal Valor, bool Devolucao);

/// <summary>Um cliente ou um fornecedor, pelo que as notas do mês mostram. Só existe na memória.</summary>
public sealed record Parceiro
{
    /// <summary>O resumo do CNPJ, ou a marca da linha que junta quem não tem um.</summary>
    public required string Chave { get; init; }
    public required string Nome { get; init; }

    /// <summary>Como o cliente compra, ou como o fornecedor vende não entra aqui. Nulo: ninguém sabe.</summary>
    public TipoComprador? Tipo { get; init; }

    /// <summary>Vendido ou comprado, já sem o devolvido, em média de um mês.</summary>
    public required decimal Valor { get; init; }

    /// <summary>A parte de <see cref="Valor"/> que o programa não calcula.</summary>
    public decimal ForaDaConta { get; init; }

    /// <summary>Só dos itens que entram na conta. Nulo quando nenhum entra.</summary>
    public ValoresDoParceiro? Hoje { get; init; }
    public ValoresDoParceiro? Depois { get; init; }

    public required IReadOnlyList<NotaNaCarteira> Notas { get; init; }

    public ListaDoCliente Lista => Tipo switch
    {
        null => ListaDoCliente.FaltaResponder,
        TipoComprador.LucroReal or TipoComprador.LucroPresumido => ListaDoCliente.TomaCredito,
        _ => ListaDoCliente.PagaTudo,
    };

    /// <summary>Quanto o preço muda com o imposto novo todo repassado.</summary>
    public decimal? Reajuste => Depois?.Preco - Hoje?.Preco;

    /// <summary>Quanto o preço pode subir sem o custo de quem compra subir.</summary>
    public decimal? ReajusteAceito => PrecoQueEmpata - Hoje?.Preco;

    /// <summary>Quanto baixar do preço novo para o custo depois do crédito ficar o de hoje. Zero quando o custo não sobe.</summary>
    public decimal? Desconto => Depois?.Preco - PrecoQueEmpata is { } desconto ? Math.Max(0, desconto) : null;

    // Como em CompararFornecedores: o crédito acompanha o preço.
    private decimal? PrecoQueEmpata => Depois is { Custo: > 0 } d && Hoje?.Custo is { } custo
        ? decimal.Round(d.Preco * custo / d.Custo.Value, 2, MidpointRounding.ToEven)
        : null;
}

/// <param name="Vendas">As vendas do mês menos o devolvido, em média de um mês. É a soma dos valores de <see cref="Clientes"/>.</param>
/// <param name="Compras">O mesmo, das compras.</param>
public sealed record Carteira(IReadOnlyList<Parceiro> Clientes, IReadOnlyList<Parceiro> Fornecedores, decimal Vendas, decimal Compras, int Meses);

/// <summary>
/// As notas do mês divididas por quem está do outro lado (decisão 16). Cada item é a mesma conta da página Nota fiscal,
/// com o regime da empresa do mês. O imposto novo vai todo para o preço: é a conversa que o mapa prepara.
/// </summary>
public static class CarteiraDasNotas
{
    public const string Pessoas = "pessoas", PessoasComInscricao = "pessoas-com-ie", DaPlanilha = "planilha";

    public static Carteira Montar(
        NotasSeparadas s, DadosDaEmpresa empresa, IReadOnlyDictionary<string, TipoComprador> respostas, string periodo, Hipoteses h, TabelasEmbutidas t,
        CancellationToken cancelar = default)
    {
        h = h with { Preco = HipoteseDePreco.RepassarTudo };
        // "hoje" é o primeiro, e os períodos vêm na ordem da tabela.
        var indice = 1 + t.Periodos(h.InicioDaCobranca).TakeWhile(p => p.Id != periodo).Count();
        var meses = Math.Max(1, s.Meses.Count);
        // Só com CNPJ se sabe que quem vende para a empresa é o mesmo que compra dela.
        var deFornecedor = s.Compras.Where(n => !n.DePlanilha && n.Emitente is not null).ToLookup(n => n.Emitente!);

        List<Parceiro> Lado(IReadOnlyList<NotaFiscal> notas, IReadOnlyList<NotaFiscal> devolucoes, bool compra)
        {
            var devolvidas = devolucoes.ToHashSet(ReferenceEqualityComparer.Instance);
            return [.. notas.Concat(devolucoes).GroupBy(n => Chave(n, s.Empresa)).Select(grupo =>
            {
                var doParceiro = grupo.Where(n => !devolvidas.Contains(n)).ToList();
                var tipo = compra ? null : Tipo(grupo.Key, doParceiro, deFornecedor[grupo.Key].FirstOrDefault(), respostas);
                var doLado = grupo.Select(n => new NotaNaCarteira(n.Numero, n.Serie, n.Emissao,
                    Total(n) * (devolvidas.Contains(n) ? -1 : 1), devolvidas.Contains(n))).ToList();
                var vendido = doLado.Where(n => !n.Devolucao).Sum(n => n.Valor);
                var devolvido = -doLado.Where(n => n.Devolucao).Sum(n => n.Valor);
                // A devolução abate por igual do que se sabe calcular e do que não.
                var fica = vendido > 0 ? Math.Max(0, vendido - devolvido) / vendido : 0;
                var conta = Somar(doParceiro, tipo, compra, empresa, indice, h, t, cancelar);
                ValoresDoParceiro? Valores(Soma x, bool sabe) => conta.Itens == 0 ? null
                    : new(x.Preco * fica / meses, sabe ? x.Credito * fica / meses : null);
                var sabe = compra || tipo is not null;
                return new Parceiro
                {
                    Chave = grupo.Key,
                    Nome = Nome(grupo.Key, grupo, s.Empresa, compra),
                    Tipo = tipo,
                    Valor = (vendido - devolvido) / meses,
                    ForaDaConta = conta.Fora * fica / meses,
                    Hoje = Valores(conta.Hoje, sabe),
                    Depois = Valores(conta.Depois, sabe),
                    Notas = doLado,
                };
            })];
        }

        var clientes = Lado(s.Vendas, s.Devolucoes, compra: false);
        var fornecedores = Lado(s.Compras, s.DevolucoesDeCompra, compra: true);
        return new(
            [.. clientes.OrderByDescending(p => p.Valor)],
            [.. fornecedores.OrderByDescending(p => p.Desconto ?? 0).ThenByDescending(p => p.Valor)],
            clientes.Sum(p => p.Valor), fornecedores.Sum(p => p.Valor), meses);
    }

    private static decimal Total(NotaFiscal n) => n.Itens.Where(i => i.NoTotal).Sum(i => i.NaNota);

    private static bool DaEmpresa(NotaFiscal n, string? empresa) => n.Emitente is not null && n.Emitente == empresa;

    private static string Chave(NotaFiscal n, string? empresa) =>
        n.DePlanilha ? DaPlanilha
        : (DaEmpresa(n, empresa) ? n.Destinatario : n.Emitente) ?? (n.Contribuinte && DaEmpresa(n, empresa) ? PessoasComInscricao : Pessoas);

    private static string Nome(string chave, IEnumerable<NotaFiscal> notas, string? empresa, bool compra) => chave switch
    {
        Pessoas => "Pessoas sem CNPJ",
        PessoasComInscricao => "Pessoas com inscrição estadual",
        DaPlanilha => "Notas da planilha, sem nome",
        _ => notas.Select(n => DaEmpresa(n, empresa) ? n.NomeDoDestinatario : n.NomeDoEmitente).FirstOrDefault(nome => nome is { Length: > 0 })
            ?? (compra ? "Fornecedor sem nome na nota" : "Cliente sem nome na nota"),
    };

    // Vale a resposta da pessoa. Sem ela, o que as próprias notas dizem.
    private static TipoComprador? Tipo(string chave, List<NotaFiscal> vendas, NotaFiscal? compraDele, IReadOnlyDictionary<string, TipoComprador> respostas)
    {
        if (respostas.TryGetValue(chave, out var respondido))
        {
            return respondido;
        }
        if (chave is DaPlanilha or PessoasComInscricao)
        {
            return null;
        }
        if (vendas.Any(n => n.CompraDeGoverno))
        {
            return TipoComprador.Governo;
        }
        if (compraDele is not null)
        {
            return compraDele.Crt is 1 or 2 or 4 ? TipoComprador.SimplesNacional
                : RespostasDaNota.Sugeridas(compraDele).Regime == RegimeVendedor.LucroPresumido ? TipoComprador.LucroPresumido : TipoComprador.LucroReal;
        }
        // Com CNPJ, "consumidor final sem inscrição" pode ser uma prestadora de serviço, que toma crédito: pergunta.
        return chave == Pessoas ? TipoComprador.ConsumidorFinal : null;
    }

    private readonly record struct Soma(decimal Preco, decimal Credito);

    private static (Soma Hoje, Soma Depois, decimal Fora, int Itens) Somar(
        IReadOnlyList<NotaFiscal> notas, TipoComprador? tipo, bool compra, DadosDaEmpresa empresa, int indice, Hipoteses h, TabelasEmbutidas t, CancellationToken cancelar)
    {
        var (fora, linhas) = (0m, new Dictionary<Operacao, Linha>());
        foreach (var n in notas)
        {
            cancelar.ThrowIfCancellationRequested();
            var respostas = compra ? DaCompra(n, empresa) : DaVenda(n, tipo, empresa);
            foreach (var i in n.Itens.Where(i => i.NoTotal))
            {
                if (ContaDaNota.PorQueFora(n, i, compra) is not null)
                {
                    fora += i.NaNota;
                    continue;
                }
                var op = ContaDaNota.Operacao(n, i, respostas, t);
                if (Validador.Validar(op, h).Count > 0)
                {
                    fora += i.NaNota;
                    continue;
                }
                // Como na soma do mês: o que dá a mesma conta é somado e calculado uma vez só.
                var chave = op with { Valor = 0, Frete = 0, Seguro = 0, Outras = 0, Desconto = 0, Hoje = op.Hoje with { Ipi = 0 } };
                if (!linhas.TryGetValue(chave, out var linha))
                {
                    linhas[chave] = linha = new(chave);
                }
                linha.Juntar(i);
            }
        }

        Soma hoje = default, depois = default;
        var itens = 0;
        foreach (var linha in linhas.Values)
        {
            cancelar.ThrowIfCancellationRequested();
            var conta = Comparador.Comparar(linha.Operacao, h, t);
            if (conta.Periodos.Count == 0)
            {
                fora += linha.NaNota;
                continue;
            }
            itens += linha.Itens;
            var depoisDela = conta.Periodos[indice - 1];
            hoje = new(hoje.Preco + conta.Hoje.PrecoFinal, hoje.Credito + conta.Custos[0].Creditos);
            depois = new(depois.Preco + depoisDela.PrecoFinal, depois.Credito + conta.Custos[indice].Creditos);
        }
        return (hoje, depois, fora, itens);
    }

    /// <summary>Os itens que dão a mesma conta.</summary>
    private sealed class Linha(Operacao modelo)
    {
        private decimal _valor, _frete, _seguro, _outras, _desconto, _ipi;

        public decimal NaNota { get; private set; }
        public int Itens { get; private set; }

        public void Juntar(ItemDaNota i)
        {
            (_valor, _frete, _seguro, _outras, _desconto, _ipi) = (_valor + i.Valor, _frete + i.Frete, _seguro + i.Seguro, _outras + i.Outras, _desconto + i.Desconto, _ipi + i.Ipi);
            NaNota += i.NaNota;
            Itens++;
        }

        public Operacao Operacao
        {
            get
            {
                var basico = _valor + _frete + _seguro + _outras - _desconto;
                return modelo with
                {
                    Valor = _valor,
                    Frete = _frete,
                    Seguro = _seguro,
                    Outras = _outras,
                    Desconto = _desconto,
                    Hoje = modelo.Hoje with { Ipi = basico > 0 ? decimal.Round(_ipi / basico * 100, 6) : 0 },
                };
            }
        }
    }

    // Sem saber quem compra, o preço é o de uma empresa do regime geral, e o crédito não é mostrado.
    private static RespostasDaNota DaVenda(NotaFiscal n, TipoComprador? tipo, DadosDaEmpresa e) => new(
        e.Regime, e.Simples?.Anexo ?? AnexoSimples.I, e.Simples?.Receita12Meses, tipo ?? TipoComprador.LucroReal,
        tipo != TipoComprador.ConsumidorFinal && !n.ConsumidorFinal);

    private static RespostasDaNota DaCompra(NotaFiscal n, DadosDaEmpresa e) => new(
        n.Crt is 1 or 2 ? RegimeVendedor.SimplesNacional : RespostasDaNota.Sugeridas(n).Regime ?? RegimeVendedor.LucroReal,
        AnexoSimples.I, SomaDasNotas.ReceitaDoFornecedor,
        e.Regime switch
        {
            RegimeVendedor.LucroReal => TipoComprador.LucroReal,
            RegimeVendedor.LucroPresumido => TipoComprador.LucroPresumido,
            _ => TipoComprador.SimplesNacional,
        },
        true);
}
