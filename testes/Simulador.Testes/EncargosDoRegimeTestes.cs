using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Testes;

/// <summary>IRPJ, CSLL e contribuição sobre a folha. Os números são os das regras do Especialista Fiscal.</summary>
public class EncargosDoRegimeTestes
{
    private static readonly Simulador.Parametros.TabelasEmbutidas T = Casos.Tabelas;
    private static readonly DateOnly Hoje = new(2026, 12, 31), Janeiro = new(2027, 2, 28), Marco = new(2027, 12, 31);

    private static Dictionary<Presuncao, decimal> So(Presuncao qual) => new() { [qual] = 1 };

    public static TheoryData<int, DateOnly, decimal, decimal> Mercadoria => new()
    {
        { 100_000, Hoje, 1_200.00m, 1_080.00m },
        { 500_000, Hoje, 8_166.67m, 5_490.00m },
        { 500_000, Janeiro, 8_333.33m, 5_490.00m },
        { 500_000, Marco, 8_333.33m, 5_580.00m },
    };

    [Theory]
    [MemberData(nameof(Mercadoria))]
    public void Presumido_com_o_acrescimo_acima_do_limite(int receita, DateOnly dia, decimal irpj, decimal csll) =>
        Assert.Equal((irpj, csll), EncargosDoRegime.Presumido(receita, So(Presuncao.Mercadoria), dia, T));

    [Theory]
    [InlineData(Presuncao.Combustivel, 240.00, 1_080.00)]
    [InlineData(Presuncao.Servico, 6_000.00, 2_880.00)]
    [InlineData(Presuncao.Carga, 1_200.00, 1_080.00)]
    [InlineData(Presuncao.Passageiros, 2_400.00, 1_080.00)]
    [InlineData(Presuncao.Hospitalar, 1_200.00, 1_080.00)]
    [InlineData(Presuncao.Construcao, 1_200.00, 1_080.00)]
    public void Cada_atividade_tem_a_sua_presuncao(Presuncao qual, decimal irpj, decimal csll) =>
        Assert.Equal((irpj, csll), EncargosDoRegime.Presumido(100_000, So(qual), Hoje, T));

    [Theory]
    [InlineData(100_000, Presuncao.Mercadoria, 20_000, 480.00, 1_296.00)]
    [InlineData(1_000_000, Presuncao.Servico, 100_000, 10_745.45, 14_529.82)]
    public void Atividades_misturadas_somam_cada_uma_com_o_seu_percentual(int combustivel, Presuncao outra, int valor, decimal irpj, decimal csll)
    {
        decimal total = combustivel + valor;
        var partes = new Dictionary<Presuncao, decimal> { [Presuncao.Combustivel] = combustivel / total, [outra] = valor / total };

        Assert.Equal((irpj, csll), EncargosDoRegime.Presumido(total, partes, Hoje, T));
    }

    [Theory]
    [InlineData(600_000, 10_500.00, 4_500.00)]
    [InlineData(-10_000, 0, 0)]
    public void IRPJ_e_CSLL_do_Real(int lucroAnual, decimal irpj, decimal csll) =>
        Assert.Equal((irpj, csll), EncargosDoRegime.Real(lucroAnual / 12m, Hoje, T));

    [Fact]
    public void Folha_do_exemplo_da_regra()
    {
        var respostas = new EncargosParaComparar { FolhaAnual = 130_000, ProLaboreAnual = 24_000, RatFap = 2, Terceiros = 5.8m };

        var folha = EncargosDoRegime.Folha(respostas, Hoje, T);

        Assert.Equal((2_566.67m, 216.67m, 628.33m), (folha.Patronal, folha.Rat, folha.Terceiros));
    }

    [Fact]
    public void Com_folha_desonerada_a_patronal_nao_e_calculada()
    {
        var folha = EncargosDoRegime.Folha(new() { FolhaAnual = 130_000, ProLaboreAnual = 0, RatFap = 2, Desonerada = true }, Hoje, T);

        Assert.Null(folha.Patronal);
        Assert.Equal(216.67m, folha.Rat);
    }
}
