using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Testes;

/// <summary>Na revenda de monofásico, o PIS e a Cofins saem do DAS enquanto o monofásico existe (LC 123, art. 18, § 4º-A, I).</summary>
public class DasDoMonofasicoTestes
{
    private const string Perfume = "33030010", Refrigerante = "22021000", Arroz = "10063021";

    private static readonly Hipoteses H = new();

    private static Operacao NoSimples(string ncm = Perfume, PapelDoVendedor papel = PapelDoVendedor.Revende, TipoDeRevenda? revenda = null) =>
        Casos.Mercadoria() with { Produto = ncm, Vendedor = RegimeVendedor.SimplesNacional, Papel = papel, Revenda = revenda, Simples = new(AnexoSimples.I, 600_000, 50_000) };

    private static Resultado Comparar(Operacao op, Hipoteses? h = null) => Comparador.Comparar(op, h ?? H, Casos.Tabelas);

    private static Apuracao Em(Resultado r, string periodo) => r.Periodos.Single(p => p.Periodo == periodo);

    [Fact]
    public void O_perfume_revendido_paga_60_76_de_DAS_enquanto_o_monofasico_existe()
    {
        var r = Comparar(NoSimples());

        Assert.Equal([60.76m, 60.76m, 60.76m], new[] { r.Hoje, Em(r, "2026"), Em(r, "2027-01") }.Select(a => a.TotalTributos));
        Assert.Equal((0m, 0m, 939.24m), (r.Hoje.Valor(Tributo.Pis), r.Hoje.Valor(Tributo.Cofins), r.Hoje.PrecoLiquido));
        Assert.Contains(r.MemoriaDe("hoje"), l => l.Id == "cofins" && Textos.Conta(l).Contains("fora do DAS", StringComparison.Ordinal));
    }

    // Em março de 2027 as leis monofásicas acabam e o DAS volta inteiro: para sobrar o mesmo, o preço sobe.
    [Fact]
    public void Em_marco_o_DAS_volta_inteiro_e_o_preco_sobe_para_sobrar_o_mesmo()
    {
        var depois = Em(Comparar(NoSimples()), "2027-03");

        Assert.Equal((1012.01m, 939.25m), (depois.PrecoFinal, depois.PrecoLiquido));
        Assert.Equal(72.76m, depois.TotalTributos);
    }

    [Theory]
    [InlineData(Arroz, PapelDoVendedor.Revende, null, 71.90)]
    [InlineData(Perfume, PapelDoVendedor.Fabrica, null, 71.90)]
    [InlineData(Refrigerante, PapelDoVendedor.Revende, TipoDeRevenda.Atacado, 71.90)]
    [InlineData(Refrigerante, PapelDoVendedor.Revende, null, 71.90)]
    [InlineData(Refrigerante, PapelDoVendedor.Revende, TipoDeRevenda.Varejo, 60.76)]
    [InlineData(Perfume, PapelDoVendedor.Revende, TipoDeRevenda.Atacado, 60.76)]
    public void So_sai_do_DAS_o_que_a_revenda_nao_deve(string ncm, PapelDoVendedor papel, TipoDeRevenda? revenda, double das) =>
        Assert.Equal((decimal)das, Comparar(NoSimples(ncm, papel, revenda)).Hoje.TotalTributos);

    [Fact]
    public void O_aviso_explica_a_saida_e_nao_diz_mais_que_o_DAS_esta_a_mais()
    {
        var aviso = Assert.Single(Comparar(NoSimples()).Avisos, a => a.Codigo == "simples-monofasico").Texto;

        Assert.StartsWith("Até fevereiro de 2027, o DAS sai sem o PIS e a Cofins", aviso, StringComparison.Ordinal);
        Assert.DoesNotContain("a mais", aviso, StringComparison.Ordinal);
    }

    [Fact]
    public void O_preco_para_sobrar_o_de_hoje_e_o_de_hoje()
    {
        var precos = PrecoParaSobrar.Calcular(939.24m, NoSimples(), H, Casos.Tabelas);

        Assert.Equal(1_000m, precos[0].Valor);
    }

    private static DadosDaEmpresa Loja(params Grupo[] grupos) => new()
    {
        Nome = "Loja",
        Uf = "SP",
        Regime = RegimeVendedor.SimplesNacional,
        Simples = new(AnexoSimples.I, 600_000, 0),
        Grupos = grupos,
    };

    private static Grupo Venda(string id, string ncm) => new(id, id, Area.Vendas, NoSimples(ncm));

    private static decimal DasDoMes(DadosDaEmpresa e, string periodo) =>
        new ContasDaEmpresa(e, H, Casos.Tabelas).Resultado.Periodos.Single(p => p.Periodo == periodo).Impostos[Imposto.Das].Debito;

    // O DAS do mês é um só: dos 143,80 sobre R$ 2.000,00 saem o PIS e a Cofins dos R$ 1.000,00 de perfume.
    [Fact]
    public void Na_empresa_so_a_receita_monofasica_sai_sem_PIS_e_Cofins()
    {
        var e = Loja(Venda("p", Perfume), Venda("a", Arroz));

        var depois = new ContasDaEmpresa(e, H, Casos.Tabelas).Resultado.Periodos.Single(p => p.Periodo == "2027-03");

        Assert.Equal((132.66m, 132.66m), (DasDoMes(e, "2026"), DasDoMes(e, "2027-01")));
        Assert.Equal(7.19m, Math.Round(depois.Impostos[Imposto.Das].Debito * 100 / depois.Vendas, 2));
    }

    [Fact]
    public void Na_empresa_de_bebidas_o_varejo_e_perguntado_e_tira_do_DAS()
    {
        var sem = Loja(Venda("r", Refrigerante));
        var varejo = sem with { PapeisNosMonofasicos = [new("bebidasFrias", PapelDoVendedor.Revende, TipoDeRevenda.Varejo)] };

        Assert.Equal(["Bebidas frias"], PapeisDaEmpresa.Perguntas(sem, Casos.Tabelas).Select(p => p.Nome));
        Assert.Equal((71.90m, 60.76m), (DasDoMes(sem, "2026"), DasDoMes(varejo, "2026")));
    }

    [Fact]
    public void O_PDF_do_contrato_so_diz_incompleta_quando_falta_saber_atacado_ou_varejo()
    {
        IReadOnlyList<string> Avisos(string ncm)
        {
            var contrato = new Grupo("c", "Contrato", Area.ContratosDeVenda, NoSimples(ncm)) { Vigencia = new(new(2027, 1, 1), new(2028, 12, 31)) };
            return PaginasDaEmpresa.AvisosDoContrato(new ContasDaEmpresa(Loja(contrato), H, Casos.Tabelas), contrato);
        }

        Assert.Empty(Avisos(Perfume));
        Assert.Equal("Esta conta está incompleta: o imposto de hoje pode ser diferente do mostrado.", Assert.Single(Avisos(Refrigerante)));
    }
}
