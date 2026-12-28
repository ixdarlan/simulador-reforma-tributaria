using Simulador.App.Telas;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.App.Testes;

public class CompraDePessoaNaTelaTestes
{
    private static readonly TabelasEmbutidas Tabelas = TabelasEmbutidas.Carregar();

    private static readonly Operacao CompraDePessoa = new()
    {
        Tipo = TipoOperacao.Mercadoria,
        Valor = 600m,
        Vendedor = RegimeVendedor.LucroPresumido,
        VendedorNaoContribuinte = true,
        Papel = PapelDoVendedor.Revende,
        Comprador = TipoComprador.LucroPresumido,
        CompradorRevende = true,
        Origem = "SP",
        Destino = "SP",
        Hoje = new() { Icms = 18m, PisCofins = PisCofinsHoje.Zero, RegraDoPisCofins = "operacao" },
    };

    [Fact]
    public void Na_compra_de_pessoa_o_formulario_nao_mostra_regime() => Palco.Rodar(() =>
    {
        // Arrange
        var formulario = new FormularioVM(Tabelas, "Compra do mês", "O que a empresa compra", Lados.QuemVende);

        // Act
        formulario.Carregar(CompraDePessoa);

        // Assert
        Assert.Equal((true, false), (formulario.VendedorPessoa, formulario.PedeRegimeDeQuemVende));
    });

    [Fact]
    public void Editar_a_compra_de_pessoa_nao_a_troca_por_compra_de_empresa() => Palco.Rodar(() =>
    {
        // Arrange
        var formulario = new FormularioVM(Tabelas, "Compra do mês", "O que a empresa compra", Lados.QuemVende);
        formulario.Carregar(CompraDePessoa);
        formulario.Valor = "700,00";

        // Act
        var editada = formulario.Montar(new Hipoteses());

        // Assert
        Assert.Equal((true, PisCofinsHoje.Zero), (editada!.VendedorNaoContribuinte, editada.Hoje.PisCofins));
    });
}
