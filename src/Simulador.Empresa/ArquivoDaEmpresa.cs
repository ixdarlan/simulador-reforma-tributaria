using System.Text.Json;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Empresa;

/// <summary>Uma empresa guardada em arquivo.</summary>
public sealed record EmpresaSalva(DadosDaEmpresa Empresa, Hipoteses Hipoteses);

public static class ArquivoDaEmpresa
{
    public const int Formato = 1;
    private const string TipoEmpresa = "empresa";
    private const decimal MaiorValor = 999_999_999_999m;

    /// <summary>Sem "operacao" na raiz: as versões que só conhecem a venda recusam o arquivo.</summary>
    private sealed record Conteudo(int Formato, string? Tipo, DadosDaEmpresa? Empresa, Hipoteses? Hipoteses);

    public static string Escrever(EmpresaSalva salva, bool semNomes = false) =>
        JsonSerializer.Serialize(new Conteudo(Formato, TipoEmpresa, ParaAsAntigas(semNomes ? SemNomes(salva.Empresa) : salva.Empresa), salva.Hipoteses), ArquivoDeCaso.Opcoes) + "\n";

    /// <summary>As versões até a 2.4.0 não leem a lista do estoque: o total que elas usam já sai sem o que não dá crédito.</summary>
    private static DadosDaEmpresa ParaAsAntigas(DadosDaEmpresa e) => e with { Estoque = e.EstoqueComCredito };

    /// <summary>Nulo quando o arquivo é outra coisa, está estragado, é de versão futura ou tem um valor que o programa não aceita.</summary>
    public static EmpresaSalva? Ler(string json, ITabelas t) => ArquivoDeCaso.Tentar(() =>
        JsonSerializer.Deserialize<Conteudo>(json, ArquivoDeCaso.Opcoes) is { Formato: Formato, Tipo: TipoEmpresa, Empresa: { } e } c && Serve(e, c.Hipoteses ?? new(), t)
            ? new EmpresaSalva(e, c.Hipoteses ?? new())
            : null);

    /// <summary>Para mandar a alguém: os números ficam, quem é a empresa e de quem ela compra, não. Lucro e folha também saem.</summary>
    private static DadosDaEmpresa SemNomes(DadosDaEmpresa e) =>
        e with { Nome = "Empresa", Cnpj = null, Encargos = null, Grupos = [.. e.Grupos.Select(g => g with { Nome = g.Vigencia is null ? g.Nome : "Contrato", Fornecedor = null, DeOnde = null })] };

    private static bool Serve(DadosDaEmpresa e, Hipoteses h, ITabelas t)
    {
        if (string.IsNullOrWhiteSpace(e.Nome) || e.Grupos is null || e.Grupos.Any(g => g?.Operacao?.Hoje is null || string.IsNullOrEmpty(g.Id) || g.Nome is null)
            || e.Grupos.Select(g => g.Id).Distinct().Count() != e.Grupos.Count
            || e.Grupos.Any(g => (g.Area is Area.ContratosDeVenda or Area.ContratosDeCompra) != (g.Vigencia is not null) || (g.Vigencia is { } v && v.Fim < v.Inicio))
            || !PapeisServem(e.PapeisNosMonofasicos) || !FornecedoresServem(e.PapeisDosFornecedores)
            || e.Inventario is null || e.Inventario.Any(i => i?.Nome is null || i.Valor is < 0 or > MaiorValor)
            || (e.Regime == RegimeVendedor.SimplesNacional) != (e.Simples is not null)
            || (e.SimplesParaComparar is { } s && (s.Receita12Meses is < 0 or > MaiorValor || s.ReceitaDoMes is < 0 or > MaiorValor || !Enum.IsDefined(s.Anexo)))
            || (e.Encargos is { } x && !EncargosServem(x))
            || e.RepasseDosFornecedores is < 0 or > 100 || e.OutrasDespesas is < 0 or > MaiorValor || e.Estoque is < 0 or > MaiorValor
            || e.VendasComStFora is < 0 or > MaiorValor || e.ComprasComStFora is < 0 or > MaiorValor
            || e.ReceitaSupostaNasNotas is <= 0
            || e.DiasParaReceber is < 0 or > 3650 || e.DiasParaPagar is < 0 or > 3650
            || (e.ApropriacaoDoEstoque is { } pedido && !EstoqueDeAbertura.NoPrazo(pedido)))
        {
            return false;
        }
        t.IcmsInterno(e.Uf);
        foreach (var op in e.Grupos.Select(g => CalculoDaEmpresa.ParaAConta(g, e, t).Operacao))
        {
            t.IcmsInterno(op.Origem);
            t.IcmsInterno(op.Destino);
            if (op.ValorDaOperacao != 0 && Validador.Validar(op, h).Count > 0)
            {
                return false;
            }
        }
        // Classificação ou cenário desconhecido só aparece ao calcular.
        CalculoDaEmpresa.Calcular(e, h, t);
        var contas = new ContasDaEmpresa(e, h, t);
        foreach (var g in e.Grupos.Where(g => g.Operacao.ValorDaOperacao != 0))
        {
            _ = g.Area == Area.Bens ? contas.Bem(g.Id) : g.Vigencia is null ? null : (object?)contas.Contrato(g.Id);
        }
        return true;
    }

    // Só o lucro pode ser negativo: é prejuízo.
    private static bool EncargosServem(EncargosParaComparar x) =>
        x.LucroAnual is not (< -MaiorValor or > MaiorValor)
        && x.FolhaAnual is not (< 0 or > MaiorValor) && x.ProLaboreAnual is not (< 0 or > MaiorValor)
        && x.RatFap is not (< 0 or > 100) && x.Terceiros is not (< 0 or > 100)
        && (x.RegimeDoLucro is not { } r || Enum.IsDefined(r))
        && (x.AtividadeDoServico is not { } a || Enum.IsDefined(a));

    // Do fornecedor que revende, o atacado ou varejo só é guardado em bebidas.
    private static bool FornecedoresServem(IReadOnlyList<PapelNoMonofasico>? papeis) => papeis is null
        || (papeis.All(p => p?.Tipo is not null && (p.Papel == PapelDoVendedor.Revende || p.Revenda is null))
            && papeis.Select(p => p.Tipo).Distinct().Count() == papeis.Count);

    // Recusa só o que se contradiz. Tipo que esta versão não conhece fica guardado e não responde nada.
    private static bool PapeisServem(IReadOnlyList<PapelNoMonofasico>? papeis) => papeis is null
        || (papeis.All(p => p?.Tipo is not null && (p.Papel == PapelDoVendedor.Revende) == (p.Revenda is not null))
            && papeis.Select(p => p.Tipo).Distinct().Count() == papeis.Count);
}
