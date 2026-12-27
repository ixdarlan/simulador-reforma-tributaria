using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Testes;

/// <summary>O achado do QA: no Simples por fora do DAS, o preço que deixa sobrar o mesmo ficava igual ao de hoje.</summary>
public class ContratoPorForaTestes
{
    private static readonly TabelasEmbutidas T = Casos.Tabelas;
    private static readonly Hipoteses H = new();

    private static readonly Grupo Contrato = new("contrato", "Manutenção", Area.ContratosDeVenda,
        Casos.Servico() with { Valor = 10_000, Comprador = TipoComprador.LucroReal })
    { Vigencia = new(new(2027, 1, 1), new(2027, 12, 31), PrecoTravado: false) };

    private static readonly DadosDaEmpresa PorFora = Loja.NoSimples with
    {
        PorForaDoDas = true,
        Simples = new(AnexoSimples.III, 600_000, 50_000),
        Grupos = [Contrato],
    };

    [Fact]
    public void O_preco_igual_deixa_sobrar_o_mesmo_que_hoje()
    {
        // Act
        var k = ContaDoContrato.Calcular(Contrato, PorFora, H, T);
        var marco = k.Periodos.Single(p => p.Periodo == "2027-03");

        // Assert
        Assert.Equal((8_944.00m, 8_201.68m), (k.SobraDeHoje, marco.SobraTravada));
        Assert.InRange(marco.PrecoIgual, 10_905.06m, 10_905.10m);
        Assert.InRange(marco.PrecoIgual * marco.SobraTravada / k.PrecoDeHoje, k.SobraDeHoje - 0.02m, k.SobraDeHoje + 0.02m);
        Assert.Equal(10 * (marco.PrecoIgual - 10_000), k.ACobrarEm(marco));
        Assert.True(k.ACobrar > 0);
    }

    [Fact]
    public void A_memoria_do_preco_igual_fecha_no_preco_mostrado()
    {
        // Arrange
        var k = ContaDoContrato.Calcular(Contrato, PorFora, H, T);

        // Act
        var preco = k.MemoriaDoMes("2027-03", travado: false).Single(l => l.Id == "precoFinal");

        // Assert
        Assert.Equal(k.Periodos.Single(p => p.Periodo == "2027-03").PrecoIgual, preco.Valor);
        Assert.Contains("sobr", preco.Operandos[0].Nome, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pagina_e_o_PDF_dizem_o_reajuste()
    {
        // Arrange
        var contas = new ContasDaEmpresa(PorFora, H, T);
        var pagina = PaginasDaEmpresa.Contrato(contas, Contrato.Id, "2027-03");

        // Act
        var folha = RelatorioDoContrato.Folha(contas.Contrato(Contrato.Id)!, pagina, "2027-03", H, null, _ => null);

        // Assert
        var marco = pagina.Tabela.Linhas.Single(l => l.Titulo.StartsWith("mar", StringComparison.OrdinalIgnoreCase));
        Assert.NotEqual("10.000,00", marco.Celulas[0].Texto);
        Assert.NotEqual("0,00", marco.Celulas[1].Texto);
        Assert.Contains("a mais", pagina.Resposta);
        Assert.Equal(pagina.Resposta, folha.Resposta);
        Assert.Contains(folha.Linhas, l => l.Celulas[0] == marco.Celulas[0].Texto && l.Celulas[1] == marco.Celulas[1].Texto);
    }

    /// <summary>A mesma causa na página Vendas: "Repassando" mantinha o preço de hoje.</summary>
    [Fact]
    public void Na_pagina_Vendas_repassando_sobe_o_preco_de_quem_esta_por_fora()
    {
        // Arrange
        var venda = new Grupo("v", "Manutenção", Area.Vendas, Contrato.Operacao);
        var empresa = PorFora with { Grupos = [venda] };

        // Act
        var pagina = PaginasDaEmpresa.Vendas(new ContasDaEmpresa(empresa, H, T), "2027-03");
        var r = CalculoDaEmpresa.Calcular(empresa, H, T);

        // Assert
        var marco = r.Periodos.Single(p => p.Periodo == "2027-03");
        Assert.InRange(marco.Vendas, 10_905.06m, 10_905.10m);
        Assert.InRange(r.Grupos.Single(g => g.Periodo == "2027-03").Fica, 8_943.98m, 8_944.02m);
        Assert.StartsWith("Repassando todo o imposto, suas vendas vão de R$", pagina.Resposta);
        Assert.NotEqual(pagina.Tabela.Linhas[0].Celulas[0].Texto, pagina.Tabela.Linhas[0].Celulas[1].Texto);
    }

    [Fact]
    public void Dentro_do_DAS_o_preco_continua_o_mesmo()
    {
        // Act
        var k = ContaDoContrato.Calcular(Contrato, PorFora with { PorForaDoDas = false }, H, T);

        // Assert
        Assert.All(k.Periodos.Where(p => p.Meses > 0), p => Assert.Equal(10_000m, p.PrecoIgual));
    }

    [Theory]
    [InlineData(RegimeVendedor.SimplesNacional, true, Area.ContratosDeVenda, true)]
    [InlineData(RegimeVendedor.SimplesNacional, false, Area.ContratosDeVenda, true)]
    [InlineData(RegimeVendedor.SimplesNacional, false, Area.ContratosDeCompra, false)]
    [InlineData(RegimeVendedor.LucroReal, false, Area.ContratosDeVenda, false)]
    public void O_contrato_de_venda_de_quem_e_do_Simples_avisa_antes_do_PDF(RegimeVendedor regime, bool porFora, Area area, bool avisa)
    {
        // Act
        var aviso = PaginasDaEmpresa.AvisoAntesDoPdf(PorFora with { Regime = regime, PorForaDoDas = porFora }, Contrato with { Area = area });

        // Assert
        Assert.Equal(avisa ? "Os valores deste PDF permitem estimar a receita da empresa. Confira antes de enviar." : "", aviso);
    }

    [Fact]
    public void Com_diferenca_zero_a_resposta_diz_que_o_cliente_paga_o_mesmo()
    {
        // Arrange: dentro do DAS o preço não muda. Até 2033, o que sobra difere em centavos de arredondamento.
        var contrato = new Grupo("contrato", "Fornecimento", Area.ContratosDeVenda, Casos.Mercadoria() with { Valor = 10_000 })
        { Vigencia = new(new(2027, 1, 1), new(2033, 12, 31), PrecoTravado: false) };
        var contas = new ContasDaEmpresa(Loja.NoSimples with { Grupos = [contrato] }, H, T);

        // Act
        var pagina = PaginasDaEmpresa.Contrato(contas, contrato.Id, "2027-03");

        // Assert
        Assert.Equal("Com os impostos somados ao preço, o cliente paga o mesmo até 12/2033.", pagina.Resposta);
    }
}
