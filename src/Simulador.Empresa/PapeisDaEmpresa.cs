using Simulador.Motor;

namespace Simulador.Empresa;

public enum RespostaDoPapel { NaoSei, Fabrico, Importo, VendoNoAtacado, VendoNoVarejo }

/// <summary>Uma pergunta da empresa sobre um tipo de monofásico, com a resposta que está gravada.</summary>
public sealed record PerguntaDoPapel(string Tipo, string Nome, RespostaDoPapel Resposta);

public enum RespostaDoFornecedor { NaoSei, Revende, FabricaOuImporta, Atacado, Varejo, Fabrica, Importa }

/// <summary>
/// Uma pergunta sobre o fornecedor de um tipo de monofásico. Só em bebidas o atacado ou varejo muda a conta, e a fábrica difere do
/// importador: o Seletivo dele é pago na entrada no país, e não na venda.
/// </summary>
public sealed record PerguntaDoFornecedor(string Tipo, string Nome, RespostaDoFornecedor Resposta, IReadOnlyList<RespostaDoFornecedor> Opcoes);

/// <summary>O que a empresa e os fornecedores dela são em cada tipo de monofásico: o que perguntar e o que a resposta grava.</summary>
public static class PapeisDaEmpresa
{
    /// <summary>O tipo da tabela em que o atacado paga e o varejo não.</summary>
    internal const string Bebidas = "bebidasFrias";

    private static readonly (string Tipo, string Nome)[] Tipos =
    [
        ("remedios", "Remédios"), ("perfumaria", "Perfumaria"), ("autopecas", "Autopeças"), ("pneus", "Pneus"), ("bebidasFrias", "Bebidas frias"),
    ];

    /// <summary>Os tipos que a empresa vende ou compra, e os que já têm resposta. No Simples, só as bebidas: atacado ou varejo muda o DAS.</summary>
    public static IReadOnlyList<PerguntaDoPapel> Perguntas(DadosDaEmpresa e, ITabelas t)
    {
        var simples = e.Regime == RegimeVendedor.SimplesNacional;
        var daLista = e.Grupos.Where(g => g.Operacao.Tipo == TipoOperacao.Mercadoria).Select(g => t.RegraDoPisCofins(g.Operacao.Produto)?.Tipo).ToHashSet();
        return
        [
            .. from tipo in Tipos
               where !simples || tipo.Tipo == Bebidas
               let papel = e.PapeisNosMonofasicos?.FirstOrDefault(p => p.Tipo == tipo.Tipo)
               where papel is not null || daLista.Contains(tipo.Tipo)
               select new PerguntaDoPapel(tipo.Tipo, tipo.Nome, Resposta(papel)),
        ];
    }

    private static readonly RespostaDoFornecedor[] DoFornecedor = [RespostaDoFornecedor.NaoSei, RespostaDoFornecedor.Revende, RespostaDoFornecedor.FabricaOuImporta];

    private static readonly RespostaDoFornecedor[] DoFornecedorDeBebidas =
        [RespostaDoFornecedor.NaoSei, RespostaDoFornecedor.Atacado, RespostaDoFornecedor.Varejo, RespostaDoFornecedor.Fabrica, RespostaDoFornecedor.Importa];

    /// <summary>Os tipos que a empresa compra de quem não está no Simples, e os que já têm resposta.</summary>
    public static IReadOnlyList<PerguntaDoFornecedor> PerguntasDosFornecedores(DadosDaEmpresa e, ITabelas t)
    {
        var comprados = e.Grupos
            .Where(g => g.Area is Area.Compras or Area.Despesas or Area.ContratosDeCompra && g.Operacao.Tipo == TipoOperacao.Mercadoria && g.Operacao.Vendedor != RegimeVendedor.SimplesNacional)
            .Select(g => t.RegraDoPisCofins(g.Operacao.Produto)?.Tipo).ToHashSet();
        return
        [
            .. from tipo in Tipos
               let papel = e.PapeisDosFornecedores?.FirstOrDefault(p => p.Tipo == tipo.Tipo)
               where papel is not null || comprados.Contains(tipo.Tipo)
               let bebidas = tipo.Tipo == Bebidas
               select new PerguntaDoFornecedor(tipo.Tipo, tipo.Nome, Resposta(papel, bebidas), bebidas ? DoFornecedorDeBebidas : DoFornecedor),
        ];
    }

    /// <summary>A lista dos fornecedores com a resposta trocada no lugar. Nula quando não sobra nenhuma.</summary>
    public static IReadOnlyList<PapelNoMonofasico>? ResponderFornecedor(IReadOnlyList<PapelNoMonofasico>? papeis, string tipo, RespostaDoFornecedor resposta) => Trocar(papeis, tipo, resposta switch
    {
        RespostaDoFornecedor.Revende => new(tipo, PapelDoVendedor.Revende),
        RespostaDoFornecedor.FabricaOuImporta or RespostaDoFornecedor.Fabrica => new(tipo, PapelDoVendedor.Fabrica),
        RespostaDoFornecedor.Importa => new(tipo, PapelDoVendedor.Importa),
        RespostaDoFornecedor.Atacado => new(tipo, PapelDoVendedor.Revende, TipoDeRevenda.Atacado),
        RespostaDoFornecedor.Varejo => new(tipo, PapelDoVendedor.Revende, TipoDeRevenda.Varejo),
        _ => null,
    });

    /// <summary>A lista com a resposta trocada no lugar. Nula quando não sobra nenhuma.</summary>
    public static IReadOnlyList<PapelNoMonofasico>? Responder(IReadOnlyList<PapelNoMonofasico>? papeis, string tipo, RespostaDoPapel resposta) => Trocar(papeis, tipo, resposta switch
    {
        RespostaDoPapel.Fabrico => new(tipo, PapelDoVendedor.Fabrica),
        RespostaDoPapel.Importo => new(tipo, PapelDoVendedor.Importa),
        RespostaDoPapel.VendoNoAtacado => new(tipo, PapelDoVendedor.Revende, TipoDeRevenda.Atacado),
        RespostaDoPapel.VendoNoVarejo => new(tipo, PapelDoVendedor.Revende, TipoDeRevenda.Varejo),
        _ => null,
    });

    private static List<PapelNoMonofasico>? Trocar(IReadOnlyList<PapelNoMonofasico>? papeis, string tipo, PapelNoMonofasico? novo)
    {
        List<PapelNoMonofasico> novos = [.. papeis ?? []];
        var onde = novos.FindIndex(p => p.Tipo == tipo);
        if (onde >= 0)
        {
            novos.RemoveAt(onde);
        }
        if (novo is not null)
        {
            novos.Insert(onde >= 0 ? onde : novos.Count, novo);
        }
        return novos.Count == 0 ? null : novos;
    }

    private static RespostaDoFornecedor Resposta(PapelNoMonofasico? papel, bool bebidas) => papel switch
    {
        null => RespostaDoFornecedor.NaoSei,
        { Papel: PapelDoVendedor.Fabrica or PapelDoVendedor.Importa } when !bebidas => RespostaDoFornecedor.FabricaOuImporta,
        _ when !bebidas => RespostaDoFornecedor.Revende,
        { Papel: PapelDoVendedor.Fabrica } => RespostaDoFornecedor.Fabrica,
        { Papel: PapelDoVendedor.Importa } => RespostaDoFornecedor.Importa,
        { Revenda: TipoDeRevenda.Atacado } => RespostaDoFornecedor.Atacado,
        { Revenda: TipoDeRevenda.Varejo } => RespostaDoFornecedor.Varejo,
        _ => RespostaDoFornecedor.NaoSei,
    };

    private static RespostaDoPapel Resposta(PapelNoMonofasico? papel) => papel switch
    {
        { Papel: PapelDoVendedor.Fabrica } => RespostaDoPapel.Fabrico,
        { Papel: PapelDoVendedor.Importa } => RespostaDoPapel.Importo,
        { Revenda: TipoDeRevenda.Atacado } => RespostaDoPapel.VendoNoAtacado,
        { Revenda: TipoDeRevenda.Varejo } => RespostaDoPapel.VendoNoVarejo,
        _ => RespostaDoPapel.NaoSei,
    };
}
