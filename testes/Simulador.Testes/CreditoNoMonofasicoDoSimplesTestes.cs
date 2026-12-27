using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Testes;

/// <summary>Quem compra monofásico para revender não toma crédito de PIS e Cofins, venha de quem vier (Leis 10.637 e 10.833, art. 3º, I, "b").</summary>
public class CreditoNoMonofasicoDoSimplesTestes
{
    private const string Perfume = "33030010", Remedio = "30049099", Autopeca = "87083090", Pneu = "40111000", Refrigerante = "22021000";
    private const string Arroz = "10063021", AvisoDoAtacado = "simples-monofasico-atacado";
    private static readonly Hipoteses H = new();
    private static readonly DadosDoSimples Pequena = new(AnexoSimples.I, 600_000, 50_000);

    private static Operacao Compra(string ncm) => Casos.Mercadoria() with
    {
        Produto = ncm,
        Vendedor = RegimeVendedor.SimplesNacional,
        Simples = Pequena,
        Comprador = TipoComprador.LucroReal,
        CompradorRevende = true,
    };

    private static CustoDoComprador Custo(Operacao op, string periodo = "hoje")
    {
        var r = Comparador.Comparar(op, H, Casos.Tabelas);
        return r.Custos.Single(c => c.Periodo == periodo);
    }

    private static IEnumerable<string> Avisos(Operacao op) => Comparador.Comparar(op, H, Casos.Tabelas).Avisos.Select(a => a.Codigo);

    // Os números do Contador: dos 116,59 de antes, fica só o ICMS que o fornecedor do Simples informa na nota.
    [Theory]
    [InlineData(Perfume)]
    [InlineData(Remedio)]
    [InlineData(Autopeca)]
    [InlineData(Pneu)]
    [InlineData(Refrigerante)]
    public void Na_revenda_de_monofasico_do_Simples_o_credito_e_so_o_do_ICMS(string ncm)
    {
        // Act
        var custo = Custo(Compra(ncm));

        // Assert
        Assert.Equal((24.09m, 975.91m), (custo.Creditos, custo.Custo));
    }

    [Theory]
    [InlineData(Arroz)]
    [InlineData("39241000")]
    public void Mercadoria_comum_e_cesta_compradas_do_Simples_continuam_com_o_credito(string ncm)
    {
        // Act
        var custo = Custo(Compra(ncm));

        // Assert
        Assert.Equal(116.59m, custo.Creditos);
    }

    // Se o PIS e a Cofins saem do DAS do fornecedor, a compra não paga, e nem quem produz credita (art. 3º, § 2º, II).
    [Theory]
    [InlineData(Perfume, PapelDoVendedor.Revende, null, 24.09)]
    [InlineData(Perfume, PapelDoVendedor.Fabrica, null, 116.59)]
    [InlineData(Perfume, PapelDoVendedor.Importa, null, 116.59)]
    [InlineData(Refrigerante, PapelDoVendedor.Revende, TipoDeRevenda.Atacado, 116.59)]
    [InlineData(Refrigerante, PapelDoVendedor.Revende, TipoDeRevenda.Varejo, 24.09)]
    public void Na_producao_o_credito_depende_do_que_o_fornecedor_paga(string ncm, PapelDoVendedor papel, TipoDeRevenda? revenda, double credito)
    {
        // Act
        var custo = Custo(Compra(ncm) with { AtividadeDoComprador = AtividadeDoComprador.Fabricante, Papel = papel, Revenda = revenda });

        // Assert
        Assert.Equal((decimal)credito, custo.Creditos);
    }

    [Fact]
    public void De_marco_de_2027_em_diante_nada_muda()
    {
        // Act
        var custo = Custo(Compra(Perfume), "2027-03");

        // Assert: o crédito de CBS e IBS do Simples, o mesmo de antes da correção.
        Assert.Equal(35.65m, custo.Creditos);
    }

    [Theory]
    [InlineData(AtividadeDoComprador.Atacado)]
    [InlineData(null)]
    public void Ao_atacadista_de_bebidas_o_credito_que_falta_e_avisado(AtividadeDoComprador? atividade)
    {
        // Arrange
        var op = Compra(Refrigerante) with { AtividadeDoComprador = atividade };

        // Act
        var (custo, avisos) = (Custo(op), Avisos(op));

        // Assert
        Assert.Equal(24.09m, custo.Creditos);
        Assert.Contains(AvisoDoAtacado, avisos);
    }

    [Theory]
    [InlineData(Refrigerante, AtividadeDoComprador.Varejo)]
    [InlineData(Perfume, AtividadeDoComprador.Atacado)]
    public void Sem_credito_a_receber_nao_ha_aviso_do_atacado(string ncm, AtividadeDoComprador atividade) =>
        Assert.DoesNotContain(AvisoDoAtacado, Avisos(Compra(ncm) with { AtividadeDoComprador = atividade }));

    [Fact]
    public void Em_Fornecedores_o_Simples_deixa_de_parecer_o_mais_barato()
    {
        // Arrange
        var modelo = Compra(Perfume) with { Vendedor = RegimeVendedor.LucroReal, Simples = null };
        Proposta[] propostas = [new("A", RegimeVendedor.LucroReal, 1000, 18), new("B", RegimeVendedor.SimplesNacional, 900, 0, Pequena)];

        // Act
        var hoje = CompararFornecedores.Calcular(modelo, propostas, H, Casos.Tabelas).Where(c => c.Periodo == "hoje").ToList();

        // Assert
        Assert.Equal([820.00m, 878.32m], hoje.Select(c => c.Custo));
    }

    [Theory]
    [InlineData(Refrigerante, true, AtividadeDoComprador.Atacado, true)]
    [InlineData(Refrigerante, true, AtividadeDoComprador.Varejo, false)]
    [InlineData(Refrigerante, false, AtividadeDoComprador.Atacado, false)]
    [InlineData(Perfume, true, AtividadeDoComprador.Atacado, false)]
    public void Fornecedores_avisa_o_credito_que_falta_so_quando_ha_um(string ncm, bool doSimples, AtividadeDoComprador atividade, bool avisa)
    {
        // Arrange
        var modelo = Compra(ncm) with { Vendedor = RegimeVendedor.LucroReal, Simples = null, AtividadeDoComprador = atividade };
        var outro = doSimples ? new Proposta("B", RegimeVendedor.SimplesNacional, 900, 0, Pequena) : new("B", RegimeVendedor.LucroPresumido, 900, 18);

        // Act
        var texto = CompararFornecedores.CreditoQueFalta(modelo, [new("A", RegimeVendedor.LucroReal, 1000, 18), outro], H, Casos.Tabelas);

        // Assert
        Assert.Equal(avisa, texto.Contains("Lei 13.097", StringComparison.Ordinal));
    }

    private const string AvisoSemConfirmar = "simples-monofasico-credito", RemedioAConfirmar = "30029099", SeForMonofasico = "Se o produto é mesmo monofásico";

    [Fact]
    public void Sem_a_confirmacao_o_credito_fica_e_o_aviso_diz_que_pode_nao_haver()
    {
        // Arrange
        var op = Compra(RemedioAConfirmar);

        // Act
        var (custo, avisos) = (Custo(op), Avisos(op));

        // Assert
        Assert.True(Casos.Tabelas.RegraDoPisCofins(RemedioAConfirmar) is { Confirmar: true, Tipo: not null });
        Assert.Equal(116.59m, custo.Creditos);
        Assert.Contains(AvisoSemConfirmar, avisos);
    }

    [Theory]
    [InlineData(Perfume, true, TipoComprador.LucroReal)]
    [InlineData(RemedioAConfirmar, false, TipoComprador.LucroReal)]
    [InlineData(RemedioAConfirmar, true, TipoComprador.LucroPresumido)]
    public void Sem_credito_em_duvida_nao_ha_o_aviso(string ncm, bool revende, TipoComprador comprador) =>
        Assert.DoesNotContain(AvisoSemConfirmar, Avisos(Compra(ncm) with { CompradorRevende = revende, Comprador = comprador }));

    [Fact]
    public void Quem_respondeu_que_nao_e_da_lista_fica_com_o_credito_sem_aviso()
    {
        // Arrange
        var semResposta = Compra(RemedioAConfirmar);
        var negada = semResposta with { Hoje = semResposta.Hoje with { RegraDoPisCofins = "manual" } };

        // Act
        var (custo, avisos) = (Custo(negada), Avisos(negada));

        // Assert: os 9,25% continuam, como sem resposta.
        Assert.Equal(Custo(semResposta).Creditos, custo.Creditos);
        Assert.Equal(116.59m, custo.Creditos);
        Assert.DoesNotContain(AvisoSemConfirmar, avisos);
    }

    [Fact]
    public void Fornecedores_avisa_o_produto_que_pede_confirmacao()
    {
        // Arrange
        var modelo = Compra(RemedioAConfirmar) with { Vendedor = RegimeVendedor.LucroReal, Simples = null };

        // Act
        var texto = CompararFornecedores.CreditoQueFalta(modelo, [new("A", RegimeVendedor.LucroReal, 1000, 18), new("B", RegimeVendedor.SimplesNacional, 900, 0, Pequena)], H, Casos.Tabelas);

        // Assert
        Assert.Contains(SeForMonofasico, texto, StringComparison.Ordinal);
    }

    // Os avisos do DAS são do fornecedor: nas compras, entram só os do crédito.
    [Theory]
    [InlineData(RemedioAConfirmar, AvisoSemConfirmar)]
    [InlineData(Refrigerante, AvisoDoAtacado)]
    public void Nas_compras_da_empresa_o_aviso_do_credito_sai_sem_os_do_DAS(string ncm, string aviso)
    {
        // Arrange
        var compra = new Grupo("c", "Produto", Area.Compras, Compra(ncm) with { Comprador = TipoComprador.ConsumidorFinal, AtividadeDoComprador = AtividadeDoComprador.Atacado });
        DadosDaEmpresa loja = new()
        {
            Nome = "Loja",
            Uf = "SP",
            Regime = RegimeVendedor.LucroReal,
            Grupos = [compra],
            PapeisNosMonofasicos = [new("bebidasFrias", PapelDoVendedor.Revende, TipoDeRevenda.Atacado)],
            PapeisDosFornecedores = [new("bebidasFrias", PapelDoVendedor.Revende, TipoDeRevenda.Atacado)],
        };

        // Act
        var codigos = CalculoDaEmpresa.Calcular(loja, H, Casos.Tabelas).Avisos.Select(a => a.Codigo).Where(c => c.StartsWith("simples-monofasico", StringComparison.Ordinal));

        // Assert
        Assert.Equal([aviso], codigos);
    }

    [Fact]
    public void Na_empresa_o_credito_das_compras_cai_o_mesmo()
    {
        // Arrange
        var compra = new Grupo("c", "Perfume", Area.Compras, Compra(Perfume) with { Valor = 6_000 });
        var comum = compra with { Operacao = compra.Operacao with { Produto = "39241000" } };
        DadosDaEmpresa Loja(Grupo g) => new() { Nome = "Loja", Uf = "SP", Regime = RegimeVendedor.LucroReal, Grupos = [g] };

        // Act
        var (mono, normal) = (CalculoDaEmpresa.Calcular(Loja(compra), H, Casos.Tabelas).Hoje, CalculoDaEmpresa.Calcular(Loja(comum), H, Casos.Tabelas).Hoje);

        // Assert
        Assert.Equal(144.52m, mono.Creditos);
        Assert.Equal(699.52m, normal.Creditos);
    }
}
