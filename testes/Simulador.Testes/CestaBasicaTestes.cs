using System.Globalization;
using System.Text.Json;
using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Testes;

/// <summary>PIS e Cofins de hoje pelo produto: Lei 10.925/2004, art. 1º, e o corte de 10% da LC 224/2025.</summary>
public class CestaBasicaTestes
{
    private static readonly Hipoteses H = new();

    private static decimal D(string texto) => decimal.Parse(texto, CultureInfo.InvariantCulture);

    private static Operacao Venda(string? ncm, RegimeVendedor regime = RegimeVendedor.LucroReal, TributosDeHoje? hoje = null) =>
        Casos.Mercadoria() with { Produto = ncm, Vendedor = regime, Hoje = hoje ?? new() { Icms = 18 } };

    private static decimal PisECofins(Operacao op)
    {
        var hoje = Comparador.Comparar(op, H, Casos.Tabelas).Hoje;
        return hoje.Valor(Tributo.Pis) + hoje.Valor(Tributo.Cofins);
    }

    [Theory]
    [InlineData("10063021", RegimeVendedor.LucroReal, "0")]
    [InlineData("10063021", RegimeVendedor.LucroPresumido, "0")]
    [InlineData("48181000", RegimeVendedor.LucroReal, "7.58")]
    [InlineData("48181000", RegimeVendedor.LucroPresumido, "2.99")]
    [InlineData("10064000", RegimeVendedor.LucroReal, "75.85")]
    [InlineData("10064000", RegimeVendedor.LucroPresumido, "29.93")]
    [InlineData("39241000", RegimeVendedor.LucroReal, "75.85")]
    public void A_venda_paga_pela_lei_do_produto(string ncm, RegimeVendedor regime, string esperado) =>
        Assert.Equal(D(esperado), PisECofins(Venda(ncm, regime)));

    [Theory]
    [InlineData("07133319", "0")]
    [InlineData("09012100", "0")]
    [InlineData("02071400", "0")]
    [InlineData("02074300", "7.58")]
    [InlineData("03021100", "7.58")]
    [InlineData("19023000", "7.58")]
    [InlineData("19021100", "0")]
    [InlineData("15079011", "7.58")]
    [InlineData("10019900", "7.58")]
    [InlineData("33061000", "7.58")]
    [InlineData("25010020", "75.85")]
    [InlineData("09030090", "75.85")]
    [InlineData("07020000", "0")]
    [InlineData("08081000", "0")]
    [InlineData("03029190", "75.85")]
    [InlineData("15021090", "75.85")]
    [InlineData("15021012", "7.58")]
    [InlineData("08061000", "0")]
    [InlineData("08041010", "0")]
    public void Cada_produto_da_lei_no_Lucro_Real(string ncm, string esperado) => Assert.Equal(D(esperado), PisECofins(Venda(ncm)));

    [Fact]
    public void No_Simples_o_produto_nao_muda_o_DAS()
    {
        var comum = Venda(null, RegimeVendedor.SimplesNacional) with { Simples = new(AnexoSimples.I, 600_000, 50_000) };

        var arroz = Comparador.Comparar(comum with { Produto = "10063021" }, H, Casos.Tabelas).Hoje;

        Assert.Equal(Comparador.Comparar(comum, H, Casos.Tabelas).Hoje.TotalTributos, arroz.TotalTributos);
    }

    [Theory]
    [InlineData("10063021", "Oficial")]
    [InlineData("48181000", "EmDisputa")]
    public void A_conta_diz_a_lei_e_a_situacao(string ncm, string situacao)
    {
        var resultado = Comparador.Comparar(Venda(ncm), H, Casos.Tabelas);

        var linha = resultado.MemoriaDe("hoje").First(l => l.Fontes.Any(f => f.Norma == "Lei 10.925/2004"));
        Assert.Equal(Enum.Parse<Situacao>(situacao), linha.Situacao);
        Assert.Contains(resultado.Avisos, a => a.Codigo == "pis-cofins-regra" && a.Texto.Contains("Lei 10.925, art. 1º", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("04069090")]
    [InlineData("04012090")]
    [InlineData("19059090")]
    [InlineData("02109900")]
    [InlineData("34011190")]
    [InlineData("07133590")]
    [InlineData("08021200")]
    [InlineData("02068000")]
    [InlineData("08062000")]
    [InlineData("07108000")]
    [InlineData("08030000")]
    [InlineData("08043000")]
    [InlineData("08111000")]
    [InlineData("03049500")]
    [InlineData("03044990")]
    [InlineData("12011000")]
    [InlineData("10061010")]
    [InlineData("06022000")]
    [InlineData("31021010")]
    [InlineData("11062000")]
    [InlineData("30024999")]
    [InlineData("25202090")]
    [InlineData("19019090")]
    [InlineData("04049000")]
    public void Codigo_que_a_lei_cobre_em_parte_fica_sem_conta_ate_a_resposta(string ncm)
    {
        var resultado = Comparador.Comparar(Venda(ncm), H, Casos.Tabelas);

        Assert.Empty(resultado.Periodos);
        Assert.Contains(resultado.Avisos, a => a.Codigo == "sem-conta" && a.Texto.Contains("PIS e Cofins", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("04069090", "queijosComCorte", "7.58")]
    [InlineData("04069020", "queijos", "0")]
    [InlineData("02068000", "miudezasDeOvinos", "0")]
    [InlineData("11062000", "farinhaDeMandioca", "0")]
    [InlineData("12011000", "sementes", "7.58")]
    public void Quem_confirma_que_e_o_produto_da_lei_leva_a_regra(string ncm, string regra, string esperado)
    {
        var venda = Venda(ncm);

        var confirmado = venda with { Hoje = venda.Hoje with { RegraDoPisCofins = regra } };

        Assert.Equal(regra, Casos.Tabelas.RegraDoPisCofins(ncm)?.Id);
        Assert.Null(Comparador.MotivoSemConta(confirmado, H, Casos.Tabelas));
        Assert.Equal(D(esperado), PisECofins(confirmado));
    }

    [Theory]
    [InlineData("19059090", "pão francês")]
    [InlineData("19012010", "pão francês")]
    [InlineData("03049500", "salmão")]
    public void A_pergunta_diz_qual_e_o_produto_da_lei(string ncm, string trecho) =>
        Assert.Contains(trecho, Comparador.MotivoSemConta(Venda(ncm), H, Casos.Tabelas), StringComparison.Ordinal);

    /// <summary>LC 224/2025, art. 14, I: para PIS e Cofins o corte começa em 1º de abril de 2026.</summary>
    [Theory]
    [InlineData("parametros")]
    [InlineData("congeladas")]
    public void O_corte_da_LC_224_so_vale_a_partir_de_abril_de_2026(string qual)
    {
        var pasta = qual == "parametros" ? Path.Combine("dados", "parametros") : Path.Combine("testes", "tabelas-congeladas", "2026-12-24");
        using var arquivo = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repositorio.Raiz, pasta, "federais.json")));

        var inicios = arquivo.RootElement.EnumerateObject()
            .Where(p => p.Value.ValueKind == JsonValueKind.Array)
            .SelectMany(p => p.Value.EnumerateArray())
            .Where(v => v.GetProperty("id").GetString()!.Contains("Corte.", StringComparison.Ordinal))
            .Select(v => v.GetProperty("de").GetString())
            .ToList();

        Assert.Equal(4, inicios.Count);
        Assert.All(inicios, de => Assert.Equal("2026-04-01", de));
    }

    [Theory]
    [InlineData("10063021", PisCofinsHoje.Normal, "manual", "75.85")]
    [InlineData("04069090", PisCofinsHoje.Normal, "manual", "75.85")]
    [InlineData("39241000", PisCofinsHoje.Zero, null, "0")]
    [InlineData("10063021", PisCofinsHoje.ZeroComCorte, null, "7.58")]
    public void A_escolha_da_pessoa_vale_mais_que_a_regra(string ncm, PisCofinsHoje escolha, string? marca, string esperado)
    {
        var op = Venda(ncm, hoje: new() { Icms = 18, PisCofins = escolha, RegraDoPisCofins = marca });

        Assert.Equal(D(esperado), PisECofins(op));
    }

    [Fact]
    public void Regra_que_o_programa_nao_conhece_fica_sem_conta()
    {
        var op = Venda("10063021", hoje: new() { Icms = 18, RegraDoPisCofins = "de-outra-versao" });

        Assert.NotNull(Comparador.MotivoSemConta(op, H, Casos.Tabelas));
    }

    [Fact]
    public void EFD_que_tributa_o_que_a_lei_zera_perde_para_a_lei_com_aviso()
    {
        var op = Venda("10063021", hoje: new() { Icms = 18, RegraDoPisCofins = "declarado" });

        var resultado = Comparador.Comparar(op, H, Casos.Tabelas);

        Assert.Equal(0, PisECofins(op));
        var aviso = Assert.Single(resultado.Avisos, a => a.Codigo == "pis-cofins-efd");
        Assert.Contains("R$ 75,85", aviso.Texto.Replace('\u00A0', ' '));
        Assert.Contains("imposto pago a mais", aviso.Texto);
    }

    [Fact]
    public void Zero_na_EFD_com_corte_na_lei_nao_e_erro_da_empresa()
    {
        var op = Venda("48181000", hoje: new() { Icms = 18, PisCofins = PisCofinsHoje.Zero, RegraDoPisCofins = "declarado" });

        var aviso = Assert.Single(Comparador.Comparar(op, H, Casos.Tabelas).Avisos, a => a.Codigo == "pis-cofins-efd");

        Assert.Equal(D("7.58"), PisECofins(op));
        Assert.Contains("não aparece no item", aviso.Texto);
        Assert.DoesNotContain("pago a mais", aviso.Texto);
    }

    [Fact]
    public void Fora_das_listas_vale_o_que_a_EFD_declarou_com_aviso()
    {
        var op = Venda("39241000", hoje: new() { Icms = 18, PisCofins = PisCofinsHoje.Zero, RegraDoPisCofins = "declarado" });

        var resultado = Comparador.Comparar(op, H, Casos.Tabelas);

        Assert.Equal(0, PisECofins(op));
        Assert.Contains(resultado.Avisos, a => a.Codigo == "pis-cofins-efd");
    }

    [Fact]
    public void Declarado_igual_a_regra_nao_avisa()
    {
        var op = Venda("10063021", hoje: new() { Icms = 18, PisCofins = PisCofinsHoje.Zero, RegraDoPisCofins = "declarado" });

        Assert.DoesNotContain(Comparador.Comparar(op, H, Casos.Tabelas).Avisos, a => a.Codigo == "pis-cofins-efd");
    }

    [Theory]
    [InlineData("operacao", "daquela venda")]
    [InlineData("operacao.07", "não aparece no item")]
    [InlineData("operacao.zonaFranca", "Zona Franca")]
    public void Beneficio_daquela_venda_vale_o_declarado(string marca, string trecho)
    {
        var op = Venda("10019900", hoje: new() { Icms = 18, PisCofins = PisCofinsHoje.Zero, RegraDoPisCofins = marca });

        var resultado = Comparador.Comparar(op, H, Casos.Tabelas);

        Assert.Equal(0, PisECofins(op));
        Assert.Contains(trecho, Assert.Single(resultado.Avisos, a => a.Codigo == "pis-cofins-efd").Texto);
    }

    [Theory]
    [InlineData("10063021", false)]
    [InlineData("48181000", false)]
    [InlineData("10064000", true)]
    public void Quem_compra_o_que_nao_paga_ou_paga_com_corte_nao_toma_credito(string ncm, bool daCredito)
    {
        var op = Venda(ncm) with { Comprador = TipoComprador.LucroReal, CompradorRevende = true };

        var hoje = Comparador.Comparar(op, H, Casos.Tabelas).Custos[0];

        Assert.Equal(daCredito, hoje.PorTributo.ContainsKey(Tributo.Pis));
    }

    private static DadosDaEmpresa Empresa(string id, PisCofinsHoje salvo, string nome = "Papel") => new()
    {
        Nome = "Loja",
        Uf = "SP",
        Regime = RegimeVendedor.LucroReal,
        Grupos = [new(id, nome, Area.Vendas, Venda("48181000", hoje: new() { Icms = 18, PisCofins = salvo }))],
    };

    [Theory]
    [InlineData("efd:v:48181000", "Papel", "7.58")]
    [InlineData("efd:v:48181000", "Nome trocado", "7.58")]
    [InlineData("meu", "Papel", "0")]
    public void Empresa_salva_antes_da_regra_sabe_o_que_veio_da_EFD(string id, string nome, string esperado)
    {
        var e = Empresa(id, PisCofinsHoje.Zero, nome);

        var venda = CalculoDaEmpresa.DaEmpresa(e.Grupos[0], e).Operacao;

        Assert.Equal(D(esperado), PisECofins(venda));
    }

    [Fact]
    public void Na_empresa_o_aviso_da_EFD_diz_o_produto()
    {
        var e = Empresa("efd:v:48181000", PisCofinsHoje.Normal);

        var resultado = CalculoDaEmpresa.Calcular(e, H, Casos.Tabelas);

        var aviso = Assert.Single(resultado.Avisos, a => a.Codigo == "pis-cofins-efd");
        Assert.StartsWith("Papel: ", aviso.Texto);
        Assert.Contains("imposto pago a mais", aviso.Texto);
    }

    [Fact]
    public void Aliquota_propria_salva_por_versao_anterior_pede_para_importar_de_novo()
    {
        var e = Empresa("efd:v:39241000", PisCofinsHoje.Informado);
        e = e with { Grupos = [e.Grupos[0] with { Operacao = Venda("39241000", hoje: new() { Icms = 18, PisCofins = PisCofinsHoje.Informado, PisInformado = 2, CofinsInformado = 9 }) }] };

        var aviso = Assert.Single(CalculoDaEmpresa.Calcular(e, H, Casos.Tabelas).Avisos, a => a.Codigo == "pis-cofins-efd");

        Assert.Contains("Importe a EFD de novo", aviso.Texto);
    }

    /// <summary>A tabela de hoje contra o Anexo I, pela base oficial: nele não há corte; fora dele, há.</summary>
    [Fact]
    public void Zero_sem_corte_e_so_o_que_esta_tambem_no_Anexo_I()
    {
        var erradas =
            from ncm in Casos.Tabelas.Ncm.Keys
            where ncm.Length == 8
            let regra = Casos.Tabelas.RegraDoPisCofins(ncm)
            where regra is not null && regra.Lei.StartsWith("Lei 10.925", StringComparison.Ordinal) && !regra.Confirmar
            let noAnexoI = Casos.Tabelas.ClassificacoesDoProduto(ncm).Any(c => c.Codigo == "200003")
            where noAnexoI != (regra.Tratamento == TratamentoDoPisCofins.Zero)
            select $"{ncm} {regra.Id}";

        Assert.Empty(erradas);
    }
}
