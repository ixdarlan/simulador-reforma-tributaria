using Simulador.Motor;

namespace Simulador.Empresa;

/// <summary>Só as três primeiras somam no mês. Bem não se compra todo mês, e a venda de um contrato já está em Vendas.</summary>
public enum Area { Vendas, Compras, Despesas, Bens, ContratosDeVenda, ContratosDeCompra }

public enum OrigemDoDado { Lido, Deduzido, Informado }

/// <summary>Cada um se paga sozinho: crédito de um não abate outro.</summary>
public enum Imposto { Ipi, Icms, DifalEFcp, Iss, PisCofins, Das, Seletivo, Cbs, Ibs }

/// <summary>O mês de um produto, serviço ou despesa, escrito como uma operação só.</summary>
public sealed record Grupo(string Id, string Nome, Area Area, Operacao Operacao)
{
    /// <summary>Só a página dos regimes usa: a presunção do Lucro Presumido desta venda. Nulo: ninguém respondeu.</summary>
    public Presuncao? Presuncao { get; init; }

    public OrigemDoDado Origem { get; init; } = OrigemDoDado.Informado;

    /// <summary>Como "ECD, I355, conta 3.3.04".</summary>
    public string? DeOnde { get; init; }
    public string? Fornecedor { get; init; }
    public bool FaltaResponder { get; init; }

    /// <summary>Só nos contratos: de quando a quando, e o que ele diz do imposto.</summary>
    public Vigencia? Vigencia { get; init; }

    /// <summary>O que o programa supôs ao somar as notas, sem a pessoa dizer. Não muda conta nenhuma.</summary>
    public SupostoNasNotas? SupostoNasNotas { get; init; }

    /// <summary>Só o que ainda é o valor em uso: trocado o regime, o anexo ou a receita, a marca daquele campo some.</summary>
    public SupostoNasNotas? SupostoEmUso
    {
        get
        {
            if (SupostoNasNotas is not { } s)
            {
                return null;
            }
            var emUso = new SupostoNasNotas(
                s.Regime == Operacao.Vendedor ? s.Regime : null,
                Operacao.Vendedor == RegimeVendedor.SimplesNacional && s.Anexo == Operacao.Simples?.Anexo ? s.Anexo : null,
                Operacao.Vendedor == RegimeVendedor.SimplesNacional && s.Receita == Operacao.Simples?.Receita12Meses ? s.Receita : null);
            return emUso == new SupostoNasNotas() ? null : emUso;
        }
    }
}

/// <summary>Os valores supostos, e não um sim ou não: a marca vale enquanto o que está em uso for igual.</summary>
/// <param name="Regime">Do fornecedor sem o PIS na nota.</param>
/// <param name="Anexo">Do fornecedor do Simples, tirado do CFOP.</param>
/// <param name="Receita">A de 12 meses do fornecedor do Simples.</param>
public sealed record SupostoNasNotas(RegimeVendedor? Regime = null, AnexoSimples? Anexo = null, decimal? Receita = null);

/// <param name="PrecoTravado">Falso quando o contrato manda somar os impostos ao preço.</param>
public sealed record Vigencia(DateOnly Inicio, DateOnly Fim, bool PrecoTravado = true);

/// <param name="ForaDoCredito">Alíquota zero, isento, usado, de uso próprio ou comprado de pessoa física.</param>
public sealed record ItemDoInventario(string Nome, string? Codigo, decimal Valor, bool ForaDoCredito = false);

/// <summary>O que a empresa é num tipo de monofásico: indústria, importador, atacado ou varejo.</summary>
/// <param name="Tipo">O da tabela: perfumaria, remedios, autopecas, pneus ou bebidasFrias.</param>
public sealed record PapelNoMonofasico(string Tipo, PapelDoVendedor Papel, TipoDeRevenda? Revenda = null);

/// <summary>Um mês médio da empresa.</summary>
public enum AtividadeDoServico { Geral, Carga, Passageiros, Hospitalar }

/// <summary>A atividade que decide o percentual de presunção (Lei 9.249, arts. 15 e 20).</summary>
public enum Presuncao { Mercadoria, Combustivel, Servico, Carga, Passageiros, Hospitalar, Construcao }

/// <summary>
/// O que só a página dos regimes usa para IRPJ, CSLL e contribuição sobre a folha. Valores por ano.
/// Nulo é sem resposta, e zero é resposta.
/// </summary>
public sealed record EncargosParaComparar
{
    /// <summary>Antes de IRPJ e CSLL, no regime em que a empresa estava quando respondeu.</summary>
    public decimal? LucroAnual { get; init; }
    public RegimeVendedor? RegimeDoLucro { get; init; }
    public decimal? FolhaAnual { get; init; }
    public decimal? ProLaboreAnual { get; init; }

    /// <summary>O RAT já ajustado pelo FAP, em porcentagem.</summary>
    public decimal? RatFap { get; init; }
    public decimal? Terceiros { get; init; }
    public bool? Desonerada { get; init; }
    public AtividadeDoServico? AtividadeDoServico { get; init; }

    /// <summary>Só o serviço pequeno pergunta: quem tem profissão regulamentada não usa os 16% (IN RFB 1.700/2017, art. 33).</summary>
    public bool? ProfissaoRegulamentada { get; init; }
}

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

    /// <summary>Só em quem não é do Simples: o Anexo e a receita para a página que compara os regimes. Nulo: ninguém respondeu.</summary>
    public DadosDoSimples? SimplesParaComparar { get; init; }

    /// <summary>Lucro, folha e o mais que a página dos regimes pede. Nulo: ninguém respondeu nada.</summary>
    public EncargosParaComparar? Encargos { get; init; }
    public int? AnoDosDados { get; init; }
    public IReadOnlyList<Grupo> Grupos { get; init; } = [];

    /// <summary>Pessoal, juros e o mais que não muda com a reforma.</summary>
    public decimal OutrasDespesas { get; init; }

    /// <summary>Por mês, o que a EFD trouxe com ICMS-ST e ficou fora da conta. Nulo: não se sabe. Zero: a EFD foi lida e não havia.</summary>
    public decimal? VendasComStFora { get; init; }
    public decimal? ComprasComStFora { get; init; }
    public decimal Estoque { get; init; }

    /// <summary>O estoque item por item. Com ele, só conta o que dá direito ao crédito.</summary>
    public IReadOnlyList<ItemDoInventario> Inventario { get; init; } = [];

    public decimal EstoqueComCredito => Inventario.Count == 0 ? Estoque : EstoqueDeAbertura.ComDireito(Inventario);

    /// <summary>O mês do pedido do crédito do estoque. Nulo enquanto a pessoa não escolhe: segue o início da cobrança.</summary>
    public DateOnly? ApropriacaoDoEstoque { get; init; }
    public int DiasParaReceber { get; init; }
    public int DiasParaPagar { get; init; }

    /// <summary>Quanto da mudança de imposto dos fornecedores chega ao preço de compra, de 0 a 100.</summary>
    public decimal RepasseDosFornecedores { get; init; } = 100;

    /// <summary>
    /// No Simples, dentro ou fora do DAS, a conta mantém o preço de compra de hoje, e o repasse informado fica só guardado.
    /// É método para não entrar no arquivo da empresa.
    /// </summary>
    public decimal RepasseQueVale() => Regime == RegimeVendedor.SimplesNacional ? 0 : RepasseDosFornecedores;

    /// <summary>Uma resposta por tipo de produto. Nulo quando não há nenhuma.</summary>
    public IReadOnlyList<PapelNoMonofasico>? PapeisNosMonofasicos { get; init; }

    /// <summary>O que o fornecedor é, uma resposta por tipo de produto. Nulo quando não há nenhuma.</summary>
    public IReadOnlyList<PapelNoMonofasico>? PapeisDosFornecedores { get; init; }

    /// <summary>A receita de 12 meses que o programa fez das notas, sem a pessoa dizer: o mês vezes 12.</summary>
    public decimal? ReceitaSupostaNasNotas { get; init; }

    public bool ReceitaAindaSuposta => ReceitaSupostaNasNotas is { } suposta && Simples?.Receita12Meses == suposta;

    /// <summary>Com os mesmos grupos na mesma ordem: a igualdade que o record dá compararia as listas, e não o que há nelas.</summary>
    public bool Equals(DadosDaEmpresa? outra) =>
        outra is not null
        && (Nome, Cnpj, Regime, Uf, Simples, PorForaDoDas, AnoDosDados) == (outra.Nome, outra.Cnpj, outra.Regime, outra.Uf, outra.Simples, outra.PorForaDoDas, outra.AnoDosDados)
        && SimplesParaComparar == outra.SimplesParaComparar
        && Encargos == outra.Encargos
        && (OutrasDespesas, Estoque, DiasParaReceber, DiasParaPagar, RepasseDosFornecedores) == (outra.OutrasDespesas, outra.Estoque, outra.DiasParaReceber, outra.DiasParaPagar, outra.RepasseDosFornecedores)
        && ApropriacaoDoEstoque == outra.ApropriacaoDoEstoque
        && (VendasComStFora, ComprasComStFora) == (outra.VendasComStFora, outra.ComprasComStFora)
        && ReceitaSupostaNasNotas == outra.ReceitaSupostaNasNotas
        && (PapeisNosMonofasicos ?? []).SequenceEqual(outra.PapeisNosMonofasicos ?? [])
        && (PapeisDosFornecedores ?? []).SequenceEqual(outra.PapeisDosFornecedores ?? [])
        && Inventario.SequenceEqual(outra.Inventario)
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
/// <param name="Sobra">O dinheiro do mês, sem o saldo credor. Antes de folha, juros, IRPJ, CSLL e do mais que não dá crédito.</param>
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

    /// <summary>
    /// A sobra contando o crédito que ainda não virou dinheiro: o resultado do mês, o número que o arquivo já levava
    /// e o que o ponto de empate usa.
    /// </summary>
    public decimal SobraComSaldo => Sobra + SaldoCredor;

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
