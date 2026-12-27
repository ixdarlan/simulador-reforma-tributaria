using Simulador.Motor;

namespace Simulador.Empresa;

public enum RespostaDoPapel { NaoSei, Fabrico, Importo, VendoNoAtacado, VendoNoVarejo }

/// <summary>Uma pergunta da empresa sobre um tipo de monofásico, com a resposta que está gravada.</summary>
public sealed record PerguntaDoPapel(string Tipo, string Nome, RespostaDoPapel Resposta);

/// <summary>O que a empresa é em cada tipo de monofásico: o que perguntar e o que a resposta grava.</summary>
public static class PapeisDaEmpresa
{
    private static readonly (string Tipo, string Nome)[] Tipos =
    [
        ("remedios", "Remédios"), ("perfumaria", "Perfumaria"), ("autopecas", "Autopeças"), ("pneus", "Pneus"), ("bebidasFrias", "Bebidas frias"),
    ];

    /// <summary>Os tipos que a empresa vende ou compra, e os que já têm resposta. No Simples, o produto não muda o DAS.</summary>
    public static IReadOnlyList<PerguntaDoPapel> Perguntas(DadosDaEmpresa e, ITabelas t)
    {
        if (e.Regime == RegimeVendedor.SimplesNacional)
        {
            return [];
        }
        var daLista = e.Grupos.Where(g => g.Operacao.Tipo == TipoOperacao.Mercadoria).Select(g => t.RegraDoPisCofins(g.Operacao.Produto)?.Tipo).ToHashSet();
        return
        [
            .. from tipo in Tipos
               let papel = e.PapeisNosMonofasicos?.FirstOrDefault(p => p.Tipo == tipo.Tipo)
               where papel is not null || daLista.Contains(tipo.Tipo)
               select new PerguntaDoPapel(tipo.Tipo, tipo.Nome, Resposta(papel)),
        ];
    }

    /// <summary>A lista com a resposta trocada no lugar. Nula quando não sobra nenhuma.</summary>
    public static IReadOnlyList<PapelNoMonofasico>? Responder(IReadOnlyList<PapelNoMonofasico>? papeis, string tipo, RespostaDoPapel resposta)
    {
        List<PapelNoMonofasico> novos = [.. papeis ?? []];
        var onde = novos.FindIndex(p => p.Tipo == tipo);
        PapelNoMonofasico? novo = resposta switch
        {
            RespostaDoPapel.Fabrico => new(tipo, PapelDoVendedor.Fabrica),
            RespostaDoPapel.Importo => new(tipo, PapelDoVendedor.Importa),
            RespostaDoPapel.VendoNoAtacado => new(tipo, PapelDoVendedor.Revende, TipoDeRevenda.Atacado),
            RespostaDoPapel.VendoNoVarejo => new(tipo, PapelDoVendedor.Revende, TipoDeRevenda.Varejo),
            _ => null,
        };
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

    private static RespostaDoPapel Resposta(PapelNoMonofasico? papel) => papel switch
    {
        { Papel: PapelDoVendedor.Fabrica } => RespostaDoPapel.Fabrico,
        { Papel: PapelDoVendedor.Importa } => RespostaDoPapel.Importo,
        { Revenda: TipoDeRevenda.Atacado } => RespostaDoPapel.VendoNoAtacado,
        { Revenda: TipoDeRevenda.Varejo } => RespostaDoPapel.VendoNoVarejo,
        _ => RespostaDoPapel.NaoSei,
    };
}
