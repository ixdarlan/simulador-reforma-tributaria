using Simulador.Motor;

namespace Simulador.Sped;

/// <summary>Como o PIS e a Cofins de hoje tratam um produto, pelo CST.</summary>
public enum PisCofinsDoProduto { Normal, Zero, Informado }

/// <summary>As vendas de um código no arquivo, sem as devoluções.</summary>
/// <param name="Ncm">Só números. Vazio quando o arquivo não diz.</param>
/// <param name="Nome">Do item que mais vendeu com esse código.</param>
/// <param name="Pis">Em porcentagem. Só com alíquota diferente da comum.</param>
/// <param name="Motivo">Vazio na venda comum; "05", "07", "08" (CST 08 e 09) ou "zonaFranca" (pelo CFOP).</param>
public sealed record VendaDoProduto(string Ncm, string Nome, decimal Valor, bool TemSt, PisCofinsDoProduto PisCofins, decimal Pis, decimal Cofins, string Motivo = "");

/// <summary>O que o programa usa de um mês de EFD-Contribuições.</summary>
public sealed record EfdContribuicoes
{
    public required string Nome { get; init; }
    public required string Cnpj { get; init; }
    public required string Uf { get; init; }
    public required DateOnly Inicio { get; init; }
    public bool Retificadora { get; init; }

    /// <summary>1 não cumulativo, 2 cumulativo, 3 os dois.</summary>
    public int? Regime { get; init; }
    public IReadOnlyList<VendaDoProduto> Vendas { get; init; } = [];

    /// <summary>Venda que o arquivo traz só no total.</summary>
    public decimal VendaSemProduto { get; init; }
    public decimal Exportacao { get; init; }
    public decimal ServicosPrestados { get; init; }
    public decimal Iss { get; init; }

    /// <summary>Aluguéis, comissões e outras receitas fora das notas.</summary>
    public decimal OutrasReceitas { get; init; }

    /// <summary>Despesas com crédito, pela natureza (tabela 4.3.7).</summary>
    public IReadOnlyDictionary<string, decimal> Despesas { get; init; } = new Dictionary<string, decimal>();
    public decimal ARecolher { get; init; }
    public IReadOnlyList<Aviso> Avisos { get; init; } = [];

    public decimal VendaTotal => Vendas.Sum(v => v.Valor) + VendaSemProduto;
}

/// <summary>Quem vendeu para a empresa.</summary>
public sealed record FornecedorLido(string Documento, string Nome);

/// <summary>As compras de um código com um fornecedor.</summary>
/// <param name="Valor">Com IPI e sem desconto.</param>
public sealed record CompraDoProduto(FornecedorLido Fornecedor, string Ncm, string Nome, decimal Valor, decimal Icms, bool TemSt);

public sealed record ItemDoInventario(string Codigo, string Nome, string Ncm, decimal Quantidade, decimal Valor);

public sealed record Inventario(DateOnly Data, IReadOnlyList<ItemDoInventario> Itens)
{
    public decimal Valor => Itens.Sum(i => i.Valor);
}

/// <summary>O que o programa usa de um mês de EFD ICMS/IPI.</summary>
public sealed record EfdIcmsIpi
{
    public required string Nome { get; init; }
    public required string Cnpj { get; init; }
    public required string Uf { get; init; }
    public required DateOnly Inicio { get; init; }
    public bool Retificadora { get; init; }
    public bool Industria { get; init; }

    /// <summary>Sem ST e sem as devoluções.</summary>
    public decimal Vendas { get; init; }
    public decimal IcmsDasVendas { get; init; }
    public decimal VendasComSt { get; init; }
    public decimal Exportacao { get; init; }
    public IReadOnlyList<CompraDoProduto> Compras { get; init; } = [];
    public decimal DevolucoesDeCompra { get; init; }
    public decimal UsoEConsumo { get; init; }
    public decimal Ativo { get; init; }
    public decimal Energia { get; init; }
    public decimal Frete { get; init; }
    public decimal IcmsDoFrete { get; init; }

    /// <summary>Do mês, sem o saldo que veio do anterior. Negativo quando sobra crédito.</summary>
    public decimal ARecolher { get; init; }
    public Inventario? Inventario { get; init; }
    public IReadOnlyList<Aviso> Avisos { get; init; } = [];
}
