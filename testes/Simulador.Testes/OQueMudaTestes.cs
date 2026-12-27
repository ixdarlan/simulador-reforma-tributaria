using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Testes;

/// <summary>A lista do que é diferente entre duas vendas, e o arquivo que guarda as duas.</summary>
public class OQueMudaTestes
{
    private static readonly Caso A = new(Casos.Mercadoria(), new());

    private static string[] Lista(Operacao b, Hipoteses? h = null) =>
        [.. OQueMuda.Entre(A, new(b, h ?? new()), o => o.Classificacao).Select(m => m.ToString())];

    [Fact]
    public void Iguais_nao_mudam_nada() => Assert.Empty(Lista(Casos.Mercadoria()));

    [Fact]
    public void Regime_preco_e_destino() => Assert.Equal(
        [
            "Valor: R$ 1.000,00 em A, R$ 1.200,00 em B",
            "Quem vende: Lucro Real em A, Lucro Presumido em B",
            "Estado de destino: SP em A, BA em B",
        ],
        Lista(Casos.Mercadoria() with { Valor = 1200, Vendedor = RegimeVendedor.LucroPresumido, Destino = "BA" }));

    /// <summary>No Simples não há ICMS próprio: dizer que ele "mudou" seria repetir a mudança de regime.</summary>
    [Fact]
    public void O_que_so_existe_de_um_lado_nao_entra() => Assert.Equal(
        ["Quem vende: Lucro Real em A, Simples Nacional em B"],
        Lista(Casos.Mercadoria() with { Vendedor = RegimeVendedor.SimplesNacional, Hoje = new(), Simples = new(AnexoSimples.I, 600_000, 50_000) }));

    [Fact]
    public void Hipotese_trocada_entra_e_a_forma_de_preco_nao() => Assert.Equal(
        ["CBS e IBS na base do ICMS e do ISS: entram em A, ficam fora em B"],
        Lista(Casos.Mercadoria(), new() { NovosNaBaseDoIcmsEIss = false, Preco = HipoteseDePreco.SegurarPreco }));

    [Theory]
    [InlineData(RegimeVendedor.LucroReal)]
    [InlineData(RegimeVendedor.SimplesNacional)]
    public void So_a_revenda_trocada_entra_na_lista_e_volta_do_arquivo(RegimeVendedor regime)
    {
        // Arrange
        var a = Casos.Mercadoria() with { Produto = "22021000", Vendedor = regime };
        if (regime == RegimeVendedor.SimplesNacional)
        {
            a = a with { Hoje = new(), Simples = new(AnexoSimples.I, 600_000, 50_000) };
        }
        var (deA, deB) = (new Caso(a, new()), new Caso(a with { Revenda = TipoDeRevenda.Varejo }, new()));

        // Act
        var mudancas = OQueMuda.Entre(deA, deB, o => o.Produto ?? "");
        var lida = ArquivoDeCaso.LerComparacao(ArquivoDeCaso.EscreverComparacao(deA, deB), Casos.Tabelas)!.Value;

        // Assert
        Assert.Equal(["Atacado ou varejo: não sei em A, varejo em B"], mudancas.Select(m => m.ToString()));
        Assert.Equal(TipoDeRevenda.Varejo, lida.B.Operacao.Revenda);
    }

    [Fact]
    public void O_que_o_comprador_faz_e_a_confirmacao_do_PIS_e_Cofins_entram()
    {
        var empresa = Casos.Mercadoria() with { Comprador = TipoComprador.LucroReal, CompradorRevende = true };
        var b = empresa with { AtividadeDoComprador = AtividadeDoComprador.Atacado, Hoje = empresa.Hoje with { RegraDoPisCofins = "operacao.zonaFranca" } };

        var mudancas = OQueMuda.Entre(new(empresa, new()), new(b, new()), o => o.Classificacao);

        Assert.Equal(
            ["O que o comprador faz: não sei em A, atacadista em B", "Resposta sobre o PIS e a Cofins: pela regra do produto em A, benefício desta venda em B"],
            mudancas.Select(m => m.ToString()));
    }

    [Fact]
    public void Arquivo_da_comparacao_volta_igual()
    {
        var b = new Caso(Casos.Servico(), new() { IssForaDoPisCofins = true });
        var json = ArquivoDeCaso.EscreverComparacao(A, b);
        Assert.Equal((A, b), ArquivoDeCaso.LerComparacao(json, Casos.Tabelas));
        // A versão 1 e o abrir de uma venda recusam, em vez de mostrar só A.
        Assert.Null(ArquivoDeCaso.Ler(json, Casos.Tabelas));
        Assert.DoesNotContain("\"operacao\"", json[..json.IndexOf("\"a\"", StringComparison.Ordinal)]);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("nada")]
    [InlineData("{\"formato\":2,\"tipo\":\"comparacao\"}")]
    [InlineData("{\"formato\":1,\"tipo\":\"comparacao\",\"a\":{},\"b\":{}}")]
    public void Arquivo_estragado_nao_abre(string json) => Assert.Null(ArquivoDeCaso.LerComparacao(json, Casos.Tabelas));

    [Fact]
    public void Um_lado_invalido_derruba_os_dois()
    {
        var json = ArquivoDeCaso.EscreverComparacao(A, new(Casos.Mercadoria() with { Valor = -1 }, new()));
        Assert.Null(ArquivoDeCaso.LerComparacao(json, Casos.Tabelas));
        Assert.Null(ArquivoDeCaso.LerComparacao(ArquivoDeCaso.Escrever(A), Casos.Tabelas));
    }
}
