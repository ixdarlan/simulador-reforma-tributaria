using Simulador.Motor;

namespace Simulador.Empresa;

/// <summary>Bens são compras que não se repetem todo mês: ficam fora da soma do mês.</summary>
public enum Area { Vendas, Compras, Despesas, Bens }

public enum OrigemDoDado { Lido, Deduzido, Informado }

/// <summary>Cada um se paga sozinho: crédito de um não abate outro.</summary>
public enum Imposto { Ipi, Icms, DifalEFcp, Iss, PisCofins, Das, Seletivo, Cbs, Ibs }

/// <summary>O mês de um produto, serviço ou despesa, escrito como uma operação só.</summary>
public sealed record Grupo(string Id, string Nome, Area Area, Operacao Operacao)
{
    public OrigemDoDado Origem { get; init; } = OrigemDoDado.Informado;

    /// <summary>Como "ECD, I355, conta 3.3.04".</summary>
    public string? DeOnde { get; init; }
    public string? Fornecedor { get; init; }
    public bool FaltaResponder { get; init; }
}

/// <summary>Um mês médio da empresa.</summary>
public sealed record DadosDaEmpresa
{
    public required string Nome { get; init; }

    /// <summary>Só quando veio de um arquivo do SPED, para não misturar duas empresas.</summary>
    public string? Cnpj { get; init; }
    public required RegimeVendedor Regime { get; init; }
    public required string Uf { get; init; }
    public DadosDoSimples? Simples { get; init; }

    /// <summary>Só no Simples: paga CBS e IBS pelo regime comum.</summary>
    public bool PorForaDoDas { get; init; }
    public int? AnoDosDados { get; init; }
    public IReadOnlyList<Grupo> Grupos { get; init; } = [];

    /// <summary>Pessoal, juros e o mais que não muda com a reforma.</summary>
    public decimal OutrasDespesas { get; init; }
    public decimal Estoque { get; init; }
    public int DiasParaReceber { get; init; }
    public int DiasParaPagar { get; init; }

    /// <summary>Quanto da mudança de imposto dos fornecedores chega ao preço de compra, de 0 a 100.</summary>
    public decimal RepasseDosFornecedores { get; init; } = 100;

    /// <summary>Com os mesmos grupos na mesma ordem: a igualdade que o record dá compararia as listas, e não o que há nelas.</summary>
    public bool Equals(DadosDaEmpresa? outra) =>
        outra is not null
        && (Nome, Cnpj, Regime, Uf, Simples, PorForaDoDas, AnoDosDados) == (outra.Nome, outra.Cnpj, outra.Regime, outra.Uf, outra.Simples, outra.PorForaDoDas, outra.AnoDosDados)
        && (OutrasDespesas, Estoque, DiasParaReceber, DiasParaPagar, RepasseDosFornecedores) == (outra.OutrasDespesas, outra.Estoque, outra.DiasParaReceber, outra.DiasParaPagar, outra.RepasseDosFornecedores)
        && Grupos.SequenceEqual(outra.Grupos);

    public override int GetHashCode() => HashCode.Combine(Nome, Regime, Uf, Grupos.Count, OutrasDespesas, Estoque);
}

public sealed record ImpostoDoMes(decimal Debito, decimal Credito, Situacao Situacao)
{
    public decimal ARecolher => Math.Max(0, Debito - Credito);

    public decimal SaldoCredor => Math.Max(0, Credito - Debito);
}

/// <param name="Vendas">O que os clientes pagam, com os impostos.</param>
/// <param name="Compras">Compras e despesas, pelo valor das notas.</param>
/// <param name="Sobra">Antes de folha, juros, IRPJ, CSLL e do mais que não dá crédito.</param>
public sealed record MesDaEmpresa(
    string Periodo,
    decimal Vendas,
    decimal Compras,
    IReadOnlyDictionary<Imposto, ImpostoDoMes> Impostos,
    decimal CustoDepoisDoCredito,
    decimal Sobra,
    Situacao Situacao,
    IReadOnlyList<LinhaDeMemoria> Memoria)
{
    public decimal ARecolher => Impostos.Values.Sum(i => i.ARecolher);

    public decimal SaldoCredor => Impostos.Values.Sum(i => i.SaldoCredor);

    public decimal Debitos => Impostos.Values.Sum(i => i.Debito);

    public decimal Creditos => Impostos.Values.Sum(i => i.Credito);

    /// <summary>O número de uma linha da conta. Zero quando o mês não tem essa linha.</summary>
    public decimal Valor(string linha) => Memoria.FirstOrDefault(l => l.Id == linha)?.Valor ?? 0;
}

/// <param name="Imposto">Na venda, o imposto dela. Na compra, o crédito.</param>
/// <param name="Situacao">A do número mais fraco da conta.</param>
public sealed record GrupoNoPeriodo(string Periodo, string Grupo, decimal Preco, decimal Imposto, Situacao Situacao)
{
    /// <summary>A venda sem impostos, ou o custo depois do crédito.</summary>
    public decimal Fica => Preco - Imposto;
}

/// <param name="ForaDaConta">Os grupos que o programa não calcula. Não entram em nenhum período, nem em hoje.</param>
public sealed record ResultadoDaEmpresa(
    MesDaEmpresa Hoje,
    IReadOnlyList<MesDaEmpresa> Periodos,
    IReadOnlyList<GrupoNoPeriodo> Grupos,
    IReadOnlyList<Grupo> ForaDaConta,
    IReadOnlyList<Aviso> Avisos);
