using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Testes;

public class MemoriaNoPdfTestes
{
    private static readonly Hipoteses H = new();
    private static readonly Identificacao Sem = new("1.0.0", "2026-12-23", new(2026, 12, 23, 10, 0, 0));
    private static readonly Operacao Refrigerante = Casos.Mercadoria() with { Comprador = TipoComprador.LucroReal, CompradorRevende = true, Produto = "22021000", Revenda = TipoDeRevenda.Varejo };

    private static Resultado Comparar(Operacao op) => Comparador.Comparar(op, H, Casos.Tabelas);

    /// <summary>O texto do PDF, uma escrita por linha. Nulo onde o sistema não tem a fonte.</summary>
    private static string? Escrito(Identificacao id, string periodo, Operacao? venda = null)
    {
        var op = venda ?? Refrigerante;
        var fontes = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        if (!File.Exists(Path.Combine(fontes, "segoeui.ttf")))
        {
            return null;
        }
        var pdf = RelatorioPdf.Gerar(op, H, Comparar(op), periodo, _ => Comparar(op), id,
            File.ReadAllBytes(Path.Combine(fontes, "segoeui.ttf")), File.ReadAllBytes(Path.Combine(fontes, "seguisb.ttf")));
        return RelatorioTestes.TextoDoPdf(pdf);
    }

    [Fact]
    public void A_memoria_vai_de_hoje_ate_o_periodo_escolhido()
    {
        if (Escrito(Sem, "2028") is not { } texto)
        {
            return;
        }

        var titulos = texto.Split('\n').Where(l => l.StartsWith("Memória de cálculo: ", StringComparison.Ordinal)).ToList();

        Assert.Equal(["Memória de cálculo: hoje", "Memória de cálculo: 2026", "Memória de cálculo: janeiro e fevereiro de 2027",
            "Memória de cálculo: março a dezembro de 2027", "Memória de cálculo: 2028"], titulos);
    }

    [Fact]
    public void Cada_linha_da_memoria_diz_a_norma()
    {
        if (Escrito(Sem, "2027-03") is not { } texto)
        {
            return;
        }

        var linhas = Comparar(Refrigerante).MemoriaDe("2027-03");

        // A norma vai embaixo da linha e, uma vez, na lista de fontes do fim.
        var norma = linhas.First(l => l.Id == "cbs").Fontes[0].Norma;
        Assert.True(texto.Split(norma).Length - 1 >= 2, norma);
        Assert.All(linhas, l => Assert.Contains("Norma: " + l.Fontes[0].Norma[..12], texto, StringComparison.Ordinal));
    }

    [Fact]
    public void A_primeira_pagina_identifica_cliente_produto_codigo_classificacao_e_responsavel()
    {
        var id = Sem with { Cliente = "Padaria Exemplo", Responsavel = "Ana Souza", Produto = "Refrigerante", Codigo = "NCM 2202.10.00" };
        if (Escrito(id, "2027-03") is not { } texto)
        {
            return;
        }

        Assert.Contains("Cliente: Padaria Exemplo", texto);
        Assert.Contains("Responsável: Ana Souza", texto);
        Assert.Contains("Produto: Refrigerante · NCM 2202.10.00 · cClassTrib 000001", texto);
    }

    [Fact]
    public void Sem_nome_nem_produto_a_pagina_nao_inventa()
    {
        if (Escrito(Sem, "2027-03") is not { } texto)
        {
            return;
        }

        Assert.DoesNotContain("Cliente:", texto);
        Assert.DoesNotContain("Responsável:", texto);
        Assert.Contains("Produto: não informado · cClassTrib 000001", texto);
    }

    private static readonly Operacao NoSimples = Casos.Mercadoria() with
    {
        Vendedor = RegimeVendedor.SimplesNacional,
        Simples = new(AnexoSimples.I, 600_000, 50_000),
        Comprador = TipoComprador.LucroReal,
        CompradorRevende = true,
    };

    // Com a receita, a alíquota efetiva ou a repartição do DAS, o cliente chega ao faturamento de quem vende.
    [Fact]
    public void Para_um_cliente_o_Simples_nao_abre_a_receita_nem_o_DAS()
    {
        if (Escrito(Sem with { Cliente = "Padaria Exemplo" }, "2029", NoSimples) is not { } texto)
        {
            return;
        }

        var linhas = texto.Split('\n');
        Assert.All(["600.000", "Alíquota efetiva", "7,19%", "7,75%", "IRPJ", "CSLL", "24,09 ", "3,95", "36,67", "30,20"],
            segredo => Assert.DoesNotContain(segredo, texto, StringComparison.Ordinal));
        Assert.DoesNotContain("ICMS", linhas);
        Assert.DoesNotContain("PIS e Cofins", linhas);
        Assert.Contains("O detalhe do DAS foi omitido", texto, StringComparison.Ordinal);
        Assert.Contains("Preço final", linhas);
        Assert.Contains("Total de impostos", linhas);
        Assert.Contains("Custo de quem compra", linhas);
    }

    [Fact]
    public void Sem_cliente_o_Simples_leva_a_conta_inteira()
    {
        if (Escrito(Sem, "2029", NoSimples) is not { } texto)
        {
            return;
        }

        Assert.Contains("(600.000,00 × 9,5% − 13.860,00) ÷ 600.000,00", texto);
        Assert.Contains("IRPJ", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("foi omitido", texto, StringComparison.Ordinal);
    }

    [Fact]
    public void Para_um_cliente_quem_nao_e_do_Simples_leva_a_conta_inteira()
    {
        if (Escrito(Sem with { Cliente = "Padaria Exemplo" }, "2029") is not { } texto)
        {
            return;
        }

        Assert.Contains("Alíquota", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("foi omitido", texto, StringComparison.Ordinal);
    }

    // O total sobre o preço ainda dá a alíquota: quem envia o relatório precisa saber antes.
    [Fact]
    public void No_Simples_com_cliente_ha_aviso_antes_do_PDF() =>
        Assert.Equal("Os valores deste PDF permitem estimar a receita da empresa. Confira antes de enviar.", RelatorioPdf.AvisoAntesDoPdf(NoSimples, "Padaria Exemplo"));

    [Theory]
    [InlineData(true, "")]
    [InlineData(true, "  ")]
    [InlineData(true, null)]
    [InlineData(false, "Padaria Exemplo")]
    public void Sem_cliente_ou_fora_do_Simples_nao_ha_aviso(bool noSimples, string? cliente) =>
        Assert.Equal("", RelatorioPdf.AvisoAntesDoPdf(noSimples ? NoSimples : Refrigerante, cliente));

    private static Grupo Contrato(bool travado = true, TipoComprador comprador = TipoComprador.LucroReal) =>
        new("contrato", "Manutenção", Area.ContratosDeVenda, Casos.Servico() with { Valor = 10_000, Comprador = comprador }) { Vigencia = new(new(2027, 1, 1), new(2033, 12, 31), travado) };

    private static FolhaDeTabela Folha(DadosDaEmpresa e, Grupo contrato, string periodo)
    {
        var contas = new ContasDaEmpresa(e with { Grupos = [contrato] }, H, Casos.Tabelas);
        return RelatorioDoContrato.Folha(contas.Contrato(contrato.Id)!, PaginasDaEmpresa.Contrato(contas, contrato.Id, periodo), periodo, H, [], _ => null);
    }

    [Fact]
    public void O_contrato_traz_as_partes_a_memoria_de_um_mes_e_o_custo_de_quem_compra()
    {
        var folha = Folha(Loja.Presumido, Contrato(), "2028");

        var partes = Assert.Single(folha.Notas, n => n.Titulo == "Partes").Textos;
        Assert.Contains("Quem vende: Loja, Lucro Presumido, de SP.", partes);
        Assert.Contains(partes, t => t.StartsWith("Quem compra: Empresa no Lucro Real", StringComparison.Ordinal));
        Assert.Contains(partes, t => t.Contains("cClassTrib 000001", StringComparison.Ordinal));
        Assert.Equal(["Memória de um mês: hoje", "Memória de um mês: janeiro e fevereiro de 2027", "Memória de um mês: março a dezembro de 2027", "Memória de um mês: 2028"],
            folha.Memorias.Select(m => m.Titulo));
        Assert.All(folha.Memorias, m => Assert.Contains(m.Linhas, l => l.Id == "custo"));
    }

    [Fact]
    public void Quem_nao_toma_credito_tem_o_custo_dito_por_extenso()
    {
        var folha = Folha(Loja.Presumido, Contrato(comprador: TipoComprador.ConsumidorFinal), "2027-03");

        Assert.Contains("Quem compra não toma crédito: o custo é o preço.", Assert.Single(folha.Notas, n => n.Titulo == "Partes").Textos);
    }

    [Fact]
    public void O_PDF_do_contrato_sai_com_o_responsavel_e_a_conta_aberta()
    {
        var fontes = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        if (!File.Exists(Path.Combine(fontes, "segoeui.ttf")))
        {
            return;
        }

        var pdf = RelatorioPdf.Gerar(Folha(Loja.Presumido, Contrato(travado: false), "2027-03"), Sem with { Responsavel = "Ana Souza" },
            File.ReadAllBytes(Path.Combine(fontes, "segoeui.ttf")), File.ReadAllBytes(Path.Combine(fontes, "seguisb.ttf")));
        Directory.CreateDirectory(Path.Combine(Repositorio.Raiz, "artefatos"));
        File.WriteAllBytes(Path.Combine(Repositorio.Raiz, "artefatos", "contrato.pdf"), pdf);
        var texto = RelatorioTestes.TextoDoPdf(pdf);

        Assert.Contains("Responsável: Ana Souza", texto);
        Assert.Contains("Memória de um mês: hoje", texto);
        Assert.Contains("Créditos de quem compra", texto);
    }

    // Com a alíquota e a repartição do DAS, quem recebe o PDF chega à receita de quem vende.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void No_PDF_do_contrato_o_Simples_nao_abre_o_imposto_de_quem_vende(bool porFora)
    {
        var empresa = Loja.NoSimples with { PorForaDoDas = porFora };

        var folha = Folha(empresa, Contrato(travado: false), "2029");

        Assert.All(folha.Memorias, m => Assert.Equal(["creditos", "custo"], m.Linhas.Select(l => l.Id)));
        Assert.Contains("O imposto de quem vende é o do Simples e não é detalhado aqui.", Assert.Single(folha.Notas, n => n.Titulo == "Partes").Textos);
    }

    // Na compra, quem vende é o fornecedor, e a empresa é quem compra.
    [Fact]
    public void No_contrato_de_compra_as_partes_vao_nos_lugares_certos()
    {
        var compra = new Grupo("contrato", "Aluguel", Area.ContratosDeCompra,
            Casos.Servico() with { Valor = 10_000, Vendedor = RegimeVendedor.SimplesNacional, Comprador = TipoComprador.LucroPresumido, Simples = new(AnexoSimples.III, 600_000, 50_000) })
        { Vigencia = new(new(2027, 1, 1), new(2028, 12, 31), true) };

        var folha = Folha(Loja.Presumido, compra, "2028");

        var partes = Assert.Single(folha.Notas, n => n.Titulo == "Partes").Textos;
        Assert.Contains("Quem vende: o fornecedor, Simples Nacional, de SP.", partes);
        Assert.Contains("Quem compra: Loja, Lucro Presumido, em SP.", partes);
        Assert.Contains("O imposto de quem vende é o do Simples e não é detalhado aqui.", partes);
        Assert.All(folha.Memorias, m => Assert.Equal(["creditos", "custo"], m.Linhas.Select(l => l.Id)));
    }

    [Fact]
    public void Contrato_do_Simples_para_quem_nao_toma_credito_nao_tem_conta_a_abrir()
    {
        var folha = Folha(Loja.NoSimples, Contrato(comprador: TipoComprador.ConsumidorFinal), "2029");

        Assert.Empty(folha.Memorias);
    }
}
