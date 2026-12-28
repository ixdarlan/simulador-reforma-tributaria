using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Testes;

public class PresuncaoDoServicoPequenoTestes
{
    private static readonly Simulador.Parametros.TabelasEmbutidas T = Casos.Tabelas;

    private static Grupo Servico(decimal valor, Presuncao? atividade = null) =>
        new("s", "Serviço", Area.Vendas, Casos.Servico() with { Valor = valor }) { Presuncao = atividade };

    private static DadosDaEmpresa Empresa(bool? regulamentada, params Grupo[] grupos) => new()
    {
        Nome = "Oficina",
        Regime = RegimeVendedor.LucroPresumido,
        Uf = "SP",
        SimplesParaComparar = new(AnexoSimples.III, 120_000, 10_000),
        Encargos = new() { ProfissaoRegulamentada = regulamentada },
        Grupos = grupos,
    };

    private static RegimesComparados Comparar(DadosDaEmpresa e) => RegimesDaEmpresa.Comparar(e, new(), T);

    private static decimal? IrpjECsll(RegimesComparados r) =>
        r.Periodos.Single(p => p.Periodo == CalculoHoje.Id).Valores[RegimeComparado.Presumido].IrpjCsll;

    private static bool Bloqueia(RegimesComparados r) => r.Bloqueios.Any(m => m.Contains("16%", StringComparison.Ordinal));

    [Theory]
    [InlineData("10000.00", false, "528.00", false)]
    [InlineData("10000.00", true, "768.00", false)]
    [InlineData("10000.00", null, "768.00", true)]
    [InlineData("10000.01", false, "768.00", false)]
    public void Servico_pequeno_usa_16_no_IRPJ_so_sem_profissao_regulamentada(string vendas, bool? regulamentada, string irpjECsll, bool trava)
    {
        // Arrange
        var e = Empresa(regulamentada, Servico(decimal.Parse(vendas, System.Globalization.CultureInfo.InvariantCulture)));

        // Act
        var r = Comparar(e);

        // Assert
        Assert.Equal((decimal.Parse(irpjECsll, System.Globalization.CultureInfo.InvariantCulture), trava), (IrpjECsll(r), Bloqueia(r)));
    }

    [Theory]
    [InlineData(Presuncao.Carga)]
    [InlineData(Presuncao.Hospitalar)]
    [InlineData(Presuncao.Construcao)]
    public void Outra_atividade_nas_vendas_tira_o_direito_aos_16(Presuncao outra)
    {
        // Arrange
        var e = Empresa(false, Servico(5_000), new Grupo("o", "Outra", Area.Vendas, Casos.Servico() with { Valor = 1_000 }) { Presuncao = outra });

        // Act
        var pede = EncargosDoRegime.PodeSerServicoPequeno(e);

        // Assert
        Assert.False(pede);
    }

    [Fact]
    public void Venda_com_ICMS_ST_fora_da_conta_tira_o_direito_aos_16()
    {
        // Arrange
        var e = Empresa(false, Servico(5_000)) with { VendasComStFora = 100 };

        // Act
        var pede = EncargosDoRegime.PodeSerServicoPequeno(e);

        // Assert
        Assert.False(pede);
    }

    [Theory]
    [InlineData(10_000, true)]
    [InlineData(10_001, false)]
    [InlineData(0, false)]
    public void A_pergunta_da_profissao_so_vale_ate_120_mil_no_ano(int vendas, bool pede)
    {
        // Act e assert
        Assert.Equal(pede, EncargosDoRegime.PodeSerServicoPequeno(Empresa(null, Servico(vendas))));
    }

    [Theory]
    [InlineData(120_000, true)]
    [InlineData(120_001, false)]
    public void Receita_de_12_meses_informada_acima_de_120_mil_tira_o_direito_aos_16(int receita, bool pede)
    {
        // Arrange
        var e = Empresa(false, Servico(5_000)) with { SimplesParaComparar = new(AnexoSimples.III, receita, 5_000) };

        // Act e assert
        Assert.Equal(pede, EncargosDoRegime.PodeSerServicoPequeno(e));
    }

    [Fact]
    public void Com_16_a_tela_avisa_da_diferenca_e_nao_diz_que_supos_32()
    {
        // Act
        var r = Comparar(Empresa(false, Servico(10_000)));

        // Assert
        Assert.Contains("Usamos 16% no IRPJ. Se a receita passar de R$ 120.000,00 no ano, a diferença dos meses anteriores é devida.", r.Avisos);
        Assert.DoesNotContain(r.Avisos, a => a.StartsWith("Supusemos 32%", StringComparison.Ordinal));
        Assert.Contains(r.Avisos, a => a.StartsWith("Supusemos serviço em geral", StringComparison.Ordinal));
    }

    [Fact]
    public void O_arquivo_da_empresa_guarda_a_resposta_da_profissao()
    {
        // Arrange
        var e = Empresa(false, Servico(10_000));

        // Act
        var lida = ArquivoDaEmpresa.Ler(ArquivoDaEmpresa.Escrever(new(e, new())), T)!.Empresa;

        // Assert
        Assert.False(lida.Encargos!.ProfissaoRegulamentada);
    }
}
