using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Sped;

/// <summary>Lê a EFD ICMS/IPI: as compras por item e fornecedor, as vendas por alíquota, o ICMS a recolher e o estoque.</summary>
public static class LeitorDaEfdIcmsIpi
{
    private const string Entra = "0", Sai = "1", DeTerceiros = "2";

    // Cupom fiscal e resumo de caixa: têm venda, e o programa ainda não lê.
    private static readonly HashSet<string> NaoLidos = ["C300", "C350", "C400", "C600", "C800", "C860", "D300", "D400", "D500", "D600"];

    private static readonly HashSet<string> Registros =
        ["0000", "0150", "0200", "C100", "C170", "C190", "C500", "D100", "E110", "H005", "H010", .. NaoLidos];

    private readonly record struct Chave(string Participante, string Ncm, bool TemSt);

    private sealed class Soma
    {
        public decimal Valor { get; set; }
        public decimal Icms { get; set; }
        public Dictionary<string, decimal> PorItem { get; } = [];
    }

    public static EfdIcmsIpi Ler(Stream arquivo, IProgress<decimal>? progresso = null, CancellationToken cancelar = default)
    {
        var l = new LeitorDeLinhas(arquivo, Registros, progresso, cancelar);
        EfdIcmsIpi? efd = null;
        var itens = new Dictionary<string, (string Nome, string Ncm)>(StringComparer.Ordinal);
        var participantes = new Dictionary<string, FornecedorLido>(StringComparer.Ordinal);
        Dictionary<Chave, Soma> compras = [];
        List<string> pulados = [];
        List<ItemDoInventario> inventario = [];
        DateOnly? dataDoInventario = null;
        decimal vendas = 0, icms = 0, comSt = 0, exportacao = 0, devolucoes = 0, uso = 0, ativo = 0, energia = 0, frete = 0, icmsDoFrete = 0, aRecolher = 0;
        var (vale, sai, participante) = (false, false, "");

        while (l.Proxima())
        {
            if (efd is null && l.Registro != "0000")
            {
                throw new ErroDoSped(ErroDoSped.NaoEhSped);
            }
            switch (l.Registro)
            {
                case "0000":
                    efd = new() { Nome = l.Campo(6), Cnpj = l.Campo(7), Uf = l.Campo(9), Inicio = l.Data(4), Retificadora = l.Campo(3) == "1", Industria = l.Campo(15) == "0" };
                    break;
                case "0150":
                    participantes[l.Campo(2)] = new(l.Campo(5) is { Length: > 0 } cnpj ? cnpj : l.Campo(6), l.Campo(3));
                    break;
                case "0200":
                    itens[l.Campo(2)] = (l.Campo(3), LeitorDaEfdContribuicoes.Numeros(l.Campo(8)));
                    break;
                case "C100":
                    (vale, sai, participante) = (!Movimentos.NaoVale(l.Campo(6)), l.Campo(2) == Sai, l.Campo(4));
                    break;
                case "C170" when vale && !sai:
                    Comprou(l.Campo(3), l.Campo(11), l.Campo(10), l.Valor(7) - l.Valor(8) + l.Valor(24), l.Valor(15));
                    break;
                case "C190" when vale:
                    Resumir(l.Campo(3), l.Campo(2), l.Valor(5), l.Valor(7));
                    break;
                case "C500" when l.Campo(2) == Entra && !Movimentos.NaoVale(l.Campo(6)):
                    energia += l.Valor(13);
                    break;
                case "D100" when l.Campo(2) == Entra && !Movimentos.NaoVale(l.Campo(6)):
                    frete += l.Valor(15);
                    icmsDoFrete += l.Valor(20);
                    break;
                case "E110":
                    aRecolher += l.Valor(13) - l.Valor(14) + l.Valor(10);
                    break;
                case "H005":
                    // Mais de um inventário no mesmo arquivo: vale o último.
                    if (dataDoInventario is null || l.Data(2) >= dataDoInventario)
                    {
                        dataDoInventario = l.Data(2);
                        inventario.Clear();
                    }
                    break;
                case "H010" when l.Campo(7) != DeTerceiros:
                    var (nome, ncm) = itens.GetValueOrDefault(l.Campo(2), ("", ""));
                    inventario.Add(new(l.Campo(2), nome, ncm, l.Valor(4), l.Valor(6)));
                    break;
                case var outro when NaoLidos.Contains(outro) && !pulados.Contains(outro):
                    pulados.Add(outro);
                    break;
            }
        }

        void Comprou(string item, string cfop, string cst, decimal valor, decimal doIcms)
        {
            if (Movimentos.Ler(cfop) != Movimento.Compra)
            {
                return;
            }
            var chave = new Chave(participante, itens.TryGetValue(item, out var i) ? i.Ncm : "", Movimentos.TemSt(cfop, cst));
            if (!compras.TryGetValue(chave, out var soma))
            {
                compras.Add(chave, soma = new());
            }
            soma.Valor += valor;
            soma.Icms += doIcms;
            soma.PorItem[item] = soma.PorItem.GetValueOrDefault(item) + valor;
        }

        // Um resumo para cada alíquota da nota. Nas entradas, as compras já vieram item por item.
        void Resumir(string cfop, string cst, decimal valor, decimal doIcms)
        {
            var temSt = Movimentos.TemSt(cfop, cst);
            switch (Movimentos.Ler(cfop))
            {
                case Movimento.Venda when temSt:
                    comSt += valor;
                    break;
                case Movimento.Venda:
                    vendas += valor;
                    icms += doIcms;
                    break;
                case Movimento.DevolucaoDeVenda when temSt:
                    comSt -= valor;
                    break;
                case Movimento.DevolucaoDeVenda:
                    vendas -= valor;
                    icms -= doIcms;
                    break;
                case Movimento.DevolucaoDeCompra:
                    devolucoes += valor;
                    break;
                case Movimento.Exportacao:
                    exportacao += valor;
                    break;
                case Movimento.UsoEConsumo:
                    uso += valor;
                    break;
                case Movimento.Ativo:
                    ativo += valor;
                    break;
            }
        }

        if (efd is null)
        {
            throw new ErroDoSped(ErroDoSped.NaoEhSped);
        }
        return efd with
        {
            Vendas = Math.Max(0, vendas),
            IcmsDasVendas = Math.Max(0, icms),
            VendasComSt = Math.Max(0, comSt),
            Exportacao = exportacao,
            Compras =
            [
                .. compras.Where(c => c.Value.Valor > 0).Select(c => new CompraDoProduto(
                    participantes.GetValueOrDefault(c.Key.Participante, new(c.Key.Participante, "")), c.Key.Ncm,
                    itens.TryGetValue(c.Value.PorItem.MaxBy(i => i.Value).Key, out var i) ? i.Nome : "", c.Value.Valor, c.Value.Icms, c.Key.TemSt)).OrderByDescending(c => c.Valor),
            ],
            DevolucoesDeCompra = devolucoes,
            UsoEConsumo = uso,
            Ativo = ativo,
            Energia = energia,
            Frete = frete,
            IcmsDoFrete = icmsDoFrete,
            ARecolher = aRecolher,
            Inventario = dataDoInventario is { } dia ? new(dia, inventario) : null,
            Avisos = pulados.Count == 0 ? [] : [new("icms-pulados", $"A EFD ICMS/IPI tem movimento em registros que o programa ainda não lê ({string.Join(", ", pulados.Order())}). O total pode estar menor.")],
        };
    }
}
