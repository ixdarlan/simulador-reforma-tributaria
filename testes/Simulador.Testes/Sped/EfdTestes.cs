using System.Text;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;
using Simulador.Sped;

namespace Simulador.Testes.Sped;

public class EfdTestes
{
    private static readonly GeradorDeEfd G = GeradorDeEfd.Exemplo;
    private static readonly ClassificadorDeContas Classificador = new(PlanoReferencial.Carregar());

    private static EfdContribuicoes Contribuicoes(GeradorDeEfd g) => LeitorDaEfdContribuicoes.Ler(GeradorDeEfd.Arquivo(g.Contribuicoes()));

    private static EfdIcmsIpi Icms(GeradorDeEfd g) => LeitorDaEfdIcmsIpi.Ler(GeradorDeEfd.Arquivo(g.IcmsIpi()));

    private static Ecd Ecd() => LeitorDaEcd.Ler(GeradorDeEcd.Exemplo.Arquivo());

    private static ArquivosLidos Tres(GeradorDeEfd? g = null) => new ArquivosLidos().Com(Ecd()).Com(Contribuicoes(g ?? G)).Com(Icms(g ?? G));

    private static Rascunho Montar(ArquivosLidos a, params (string, decimal)[] respostas) =>
        RascunhoDaEmpresa.Montar(a, respostas.ToDictionary(r => r.Item1, r => r.Item2), new(), Casos.Tabelas, Classificador);

    private static decimal Soma(Rascunho r, Area area) => r.Empresa.Grupos.Where(g => g.Area == area).Sum(g => g.Operacao.Valor);

    /// <summary>Para gravar de novo depois de mudar o gerador: GRAVAR_EXEMPLOS=1.</summary>
    [Fact]
    public void Arquivos_guardados_sao_iguais_aos_gerados()
    {
        foreach (var (nome, texto) in new[] { ("efd-contribuicoes-exemplo.txt", G.Contribuicoes()), ("efd-icms-ipi-exemplo.txt", G.IcmsIpi()) })
        {
            var guardado = Path.Combine(Repositorio.Raiz, "exemplos", "sped", nome);
            if (Environment.GetEnvironmentVariable("GRAVAR_EXEMPLOS") == "1")
            {
                File.WriteAllBytes(guardado, GeradorDeEfd.Arquivo(texto).ToArray());
            }
            Assert.Equal(GeradorDeEfd.Arquivo(texto).ToArray(), File.ReadAllBytes(guardado));
        }
    }

    [Theory]
    [InlineData("1")]
    [InlineData("2")]
    public void Vendas_por_produto_consolidadas_ou_por_nota_dao_o_mesmo(string escrita)
    {
        var e = Contribuicoes(G with { Escrita = escrita });
        Assert.Equal(("Empresa de exemplo", "11222333000181", "SP", new DateOnly(2026, 11, 1), 2), (e.Nome, e.Cnpj, e.Uf, e.Inicio, e.Regime!.Value));
        Assert.Equal(G.Produtos.Select(p => (p.Ncm, p.Nome, p.Venda)), e.Vendas.Select(v => (v.Ncm, v.Nome, v.Valor)));
        Assert.All(e.Vendas, v => Assert.Equal((false, PisCofinsDoProduto.Normal), (v.TemSt, v.PisCofins)));
        Assert.Equal((100_000m, 0m, 2_993m), (e.VendaTotal, e.VendaSemProduto, e.ARecolher));
        Assert.Empty(e.Avisos);
    }

    [Fact]
    public void Quem_manda_consolidado_e_nota_nao_vende_duas_vezes()
    {
        var notas = (G with { Escrita = "2" }).Contribuicoes().Split("\r\n").Where(l => l.StartsWith("|C100|", StringComparison.Ordinal) || l.StartsWith("|C170|", StringComparison.Ordinal));
        Assert.Equal(100_000m, Contribuicoes(G with { Mais = string.Join("\r\n", notas) }).VendaTotal);
        var consolidado = G.Contribuicoes().Split("\r\n").Where(l => l.StartsWith("|C18", StringComparison.Ordinal));
        Assert.Equal(100_000m, Contribuicoes(G with { Escrita = "2", Mais = string.Join("\r\n", consolidado) }).VendaTotal);
    }

    [Fact]
    public void Total_declarado_junto_com_os_produtos_nao_soma()
    {
        var total = G with { SoTotal = true };
        var f550 = total.Contribuicoes().Split("\r\n").Single(l => l.StartsWith("|F550|", StringComparison.Ordinal));
        Assert.Equal(100_000m, Contribuicoes(G with { Mais = f550 }).VendaTotal);
    }

    [Fact]
    public void So_o_total_avisa_que_nao_ha_produto()
    {
        var e = Contribuicoes(G with { SoTotal = true });
        Assert.Equal((100_000m, 0), (e.VendaSemProduto, e.Vendas.Count));
        Assert.Contains("só tem o total", Assert.Single(e.Avisos).Texto);
        var venda = Assert.Single(Montar(new ArquivosLidos().Com(e)).Empresa.Grupos, g => g.Area == Area.Vendas);
        Assert.Equal((100_000m, "Revenda de mercadorias"), (venda.Operacao.Valor, venda.Nome));
    }

    [Fact]
    public void Devolucao_e_desconto_diminuem_a_venda()
    {
        var e = Contribuicoes(G with
        {
            Mais = "|C180|55|01112026|30112026|P01|39241000||1000,00|\r\n|C181|01|5102|1000,00|400,00|600,00|0,6500|||3,90||\r\n"
                + "|C190|55|01112026|30112026|P02|76151000||500,00|\r\n|C191||50|1202|500,00|0,00|500,00|1,6500|||8,25||",
        });
        Assert.Equal(18_600m, e.Vendas.Single(v => v.Ncm == "39241000").Valor);
        Assert.Equal(14_500m, e.Vendas.Single(v => v.Ncm == "76151000").Valor);
    }

    [Fact]
    public void Cst_diz_como_o_pis_trata_o_produto()
    {
        var e = Contribuicoes(G with
        {
            Mais = "|C180|55|01112026|30112026|X1|10063021||1000,00|\r\n|C181|06|5102|1000,00|0,00||||||\r\n|C185|06|5102|1000,00|0,00||||||\r\n"
                + "|C180|55|01112026|30112026|X2|33049910||1000,00|\r\n|C181|02|5102|1000,00|0,00|1000,00|2,2000|||22,00||\r\n|C185|02|5102|1000,00|0,00|1000,00|10,3000|||103,00||\r\n"
                + "|C180|55|01112026|30112026|X3|22021000||1000,00|\r\n|C181|04|5405|1000,00|0,00||||||",
        });
        Assert.Equal(PisCofinsDoProduto.Zero, e.Vendas.Single(v => v.Ncm == "10063021").PisCofins);
        var creme = e.Vendas.Single(v => v.Ncm == "33049910");
        Assert.Equal((PisCofinsDoProduto.Informado, 2.2m, 10.3m), (creme.PisCofins, creme.Pis, creme.Cofins));
        Assert.True(e.Vendas.Single(v => v.Ncm == "22021000").TemSt);
        var r = Montar(new ArquivosLidos().Com(e));
        // Arroz é da cesta básica: a regra vem da tabela, e não do arquivo.
        var arroz = r.Empresa.Grupos.Single(g => g.Operacao.Produto == "10063021").Operacao;
        Assert.Equal((PisCofinsHoje.Zero, Casos.Tabelas.Busca.PorCodigo("10063021", null)!.Classificacao.Codigo), (arroz.Hoje.PisCofins, arroz.Classificacao));
        Assert.NotEqual("000001", arroz.Classificacao);
        Assert.DoesNotContain(r.Empresa.Grupos, g => g.Operacao.Produto == "22021000");
        Assert.Equal(("1.000,00", Como.ForaDaConta), r.Itens.Where(i => i.Id == "st").Select(i => (i.Valor, i.Como)).Single());
    }

    // A base da EFD vem sem o ICMS, e a conta aplica a alíquota em uma base sem ICMS: dividir pelo valor do item tirava o ICMS duas vezes.
    [Fact]
    public void Aliquota_do_cst_02_sai_da_base_declarada_e_nao_do_valor_da_venda()
    {
        var e = Contribuicoes(G with
        {
            Mais = "|C180|55|01112026|30112026|X2|33049910||1000,00|\r\n|C181|02|5102|1000,00|0,00|820,00|1,8600|||15,25||\r\n|C185|02|5102|1000,00|0,00|820,00|8,5400|||70,03||",
        });

        var venda = e.Vendas.Single(v => v.Ncm == "33049910");

        Assert.Equal((PisCofinsDoProduto.Informado, 1.8598m, 8.5402m), (venda.PisCofins, venda.Pis, venda.Cofins));
        Assert.Equal(85.28m, decimal.Round(820 * (venda.Pis + venda.Cofins) / 100, 2));
    }

    [Fact]
    public void Imposto_por_unidade_sem_base_em_reais_nao_vira_aliquota()
    {
        var e = Contribuicoes(G with
        {
            Mais = "|C180|55|01112026|30112026|X2|22030000||1000,00|\r\n|C181|02|5102|1000,00|0,00|0,00||100,000|0,0900|9,00||\r\n|C185|02|5102|1000,00|0,00|0,00||100,000|0,4200|42,00||",
        });

        var venda = e.Vendas.Single(v => v.Ncm == "22030000");

        Assert.Equal((PisCofinsDoProduto.Normal, 0m, 0m), (venda.PisCofins, venda.Pis, venda.Cofins));
        Assert.Contains(e.Avisos, a => a.Codigo == "efd-aliquota-por-unidade");
    }

    // Alíquota acima de 20% a empresa salva não aceita ao reabrir, e com base mínima a divisão estoura.
    [Theory]
    [InlineData("1000,00", "500,00", "76,00")]
    [InlineData("1000,00", "16,50", "500,00")]
    [InlineData("0,0000000001", "9999999999999999999", "76,00")]
    public void Imposto_que_nao_bate_com_a_base_nao_vira_aliquota(string baseEmReais, string pis, string cofins)
    {
        var e = Contribuicoes(G with
        {
            Mais = $"|C180|55|01112026|30112026|X2|33049910||1000,00|\r\n|C181|02|5102|1000,00|0,00|{baseEmReais}|1,6500|||{pis}||\r\n|C185|02|5102|1000,00|0,00|{baseEmReais}|7,6000|||{cofins}||",
        });

        var venda = e.Vendas.Single(v => v.Ncm == "33049910");

        Assert.Equal((PisCofinsDoProduto.Normal, 0m, 0m), (venda.PisCofins, venda.Pis, venda.Cofins));
        Assert.Contains(e.Avisos, a => a.Codigo == "efd-aliquota-por-unidade" && a.Texto.Contains("não bate com a base", StringComparison.Ordinal));
    }

    private static string Vendido(string item, string ncm, string cst, string cfop, string bases = "||||||", string cofins = "||||||") =>
        $"|C180|55|01112026|30112026|{item}|{ncm}||1000,00|\r\n|C181|{cst}|{cfop}|1000,00|0,00|{bases}\r\n|C185|{cst}|{cfop}|1000,00|0,00|{cofins}\r\n";

    [Fact]
    public void Venda_da_EFD_guarda_de_onde_veio_o_PIS_e_a_Cofins()
    {
        var r = Montar(new ArquivosLidos().Com(Contribuicoes(G with
        {
            Mais = Vendido("X1", "10019900", "09", "5102") + Vendido("X2", "33030010", "06", "6102") + Vendido("X3", "33030010", "06", "6109")
                + Vendido("X4", "10063021", "07", "5102") + Vendido("X5", "40111000", "05", "5102", "1000,00|1,6500|||16,50||", "1000,00|7,6000|||76,00||"),
        })));
        IEnumerable<Grupo> De(string ncm) => r.Empresa.Grupos.Where(g => g.Operacao.Produto == ncm);
        string? Marca(string ncm) => De(ncm).Single().Operacao.Hoje.RegraDoPisCofins;

        Assert.Equal(("efd:v:10019900", "operacao"), (De("10019900").Single().Id, Marca("10019900")));
        Assert.Equal("operacao.07", Marca("10063021"));
        Assert.Equal(["declarado", "operacao.zonaFranca"], De("33030010").Select(g => g.Operacao.Hoje.RegraDoPisCofins).Order());
        Assert.Equal(2, De("33030010").Select(g => g.Id).Distinct().Count());
        var pneu = De("40111000").Single().Operacao.Hoje;
        Assert.Equal(("declarado.05", PisCofinsHoje.Informado, 1.65m, 7.6m), (pneu.RegraDoPisCofins, pneu.PisCofins, pneu.PisInformado, pneu.CofinsInformado));
    }

    [Fact]
    public void Servicos_despesas_e_receitas_fora_das_notas()
    {
        var e = Contribuicoes(G with
        {
            Mais = "|A100|1|0|C1|00|||||||2000,00|0|0,00|||||||100,00|\r\n|A100|1|0|C1|02|||||||9999,00|0|0,00|||||||999,00|\r\n"
                + "|A100|0|1|F1|00|||||||800,00|0|0,00|||||||0,00|\r\n|A170|1|S1||800,00|50,00|03|0|50|750,00||||||||\r\n"
                + "|F100|0|||30112026|3000,00|50|3000,00|1,6500|49,50|50|3000,00|7,6000|228,00|05|0||||\r\n|F100|1|||30112026|700,00|01|||||||||||||",
        });
        Assert.Equal((2_000m, 100m, 700m), (e.ServicosPrestados, e.Iss, e.OutrasReceitas));
        Assert.Equal((750m, 3_000m), (e.Despesas["03"], e.Despesas["05"]));
        var r = Montar(new ArquivosLidos().Com(e));
        Assert.Equal((2_000m, 5m), r.Empresa.Grupos.Where(g => g.Id == "efd:v:servicos").Select(g => (g.Operacao.Valor, g.Operacao.Hoje.Iss)).Single());
        Assert.Equal([("Aluguéis", 3_000m), ("Serviços de empresas", 750m)], r.Empresa.Grupos.Where(g => g.Area == Area.Despesas).Select(g => (g.Nome, g.Operacao.Valor)));
        Assert.Equal("700,00", r.Itens.Single(i => i.Id == "outrasReceitas").Valor);
    }

    [Fact]
    public void Compras_por_item_e_fornecedor()
    {
        var e = Icms(G);
        Assert.Equal((new DateOnly(2026, 11, 1), 100_000m, 18_000m, 2_000m, false), (e.Inicio, e.Vendas, e.IcmsDasVendas, e.Energia, e.Industria));
        Assert.Equal(60_000m, e.Compras.Sum(c => c.Valor));
        Assert.Equal(7, e.Compras.Select(c => c.Fornecedor).Distinct().Count());
        // 55.400 a 18% e 4.600 a 2,41%.
        Assert.Equal(18_000m - 9_972m - 110.86m, e.ARecolher);
    }

    [Fact]
    public void Frete_cancelado_nao_conta()
    {
        static string D100(string situacao, string valor) => $"|D100|0|1|F1|57|{situacao}|1||9||01112026|01112026|0||{valor}|0,00|1|{valor}|{valor}|12,00||||||";
        Assert.Equal(300m, Icms(G with { Mais = D100("00", "300,00") + "\r\n" + D100("02", "900,00") }).Frete);
    }

    /// <summary>Saldo credor que passa para o mês seguinte é imposto negativo deste mês.</summary>
    [Fact]
    public void Saldo_credor_diminui_o_ICMS_a_recolher()
    {
        var antes = Icms(G).ARecolher;
        Assert.Equal(antes - 250m, Icms(G with { Mais = "|E110|0,00|0,00|0,00|0,00|0,00|0,00|0,00|0,00|0,00|0,00|0,00|0,00|250,00|0,00|" }).ARecolher);
    }

    [Fact]
    public void De_dois_inventarios_vale_o_ultimo()
    {
        var inventario = Icms(G with { Inventario = new(2024, 12, 31), Mais = "|H005|31122025|500,00|01|\r\n|H010|P01|UN|1,000|500,00|500,00|0||||" }).Inventario!;
        Assert.Equal((new DateOnly(2025, 12, 31), 500m), (inventario.Data, inventario.Valor));
    }

    [Fact]
    public void Compra_devolvida_diminui_as_compras()
    {
        const string Devolucao = "|C100|1|0|F1|55|00|1|9||01112026|01112026|800,00|0|0,00|0,00|800,00|9|||||||||||||\r\n|C190|000|5202|18,00|800,00|800,00|144,00||||||";
        Assert.Equal(59_200m, Soma(Montar(new ArquivosLidos().Com(Contribuicoes(G)).Com(Icms(G with { Mais = Devolucao }))), Area.Compras));
    }

    [Theory]
    [InlineData("1403", "000", true)]
    [InlineData("1102", "060", true)]
    [InlineData("1102", "010", true)]
    [InlineData("1102", "000", false)]
    [InlineData("1102", "", false)]
    public void Substituicao_aparece_no_CFOP_ou_no_CST(string cfop, string cst, bool tem) => Assert.Equal(tem, Movimentos.TemSt(cfop, cst));

    [Fact]
    public void Cancelada_transferencia_e_st_nao_viram_venda_nem_compra()
    {
        const string Nota = "|C100|{0}|0|F1|55|{1}|1|9||01112026|01112026|1000,00|0|0,00|0,00|1000,00|9|||||||||||||\r\n";
        string N(string sai, string situacao) => Nota.Replace("{0}", sai).Replace("{1}", situacao);
        const string Item = "|C170|1|P01||1,00000|UN|1000,00|100,00|0|{0}|{1}||900,00|18,00|162,00|||||||||50,00|||||||||||||\r\n";
        string I(string cst, string cfop) => Item.Replace("{0}", cst).Replace("{1}", cfop);
        var e = Icms(G with
        {
            Mais = N("1", "02") + "|C190|000|5102|18,00|1000,00|1000,00|180,00||||||\r\n" + N("1", "00") + "|C190|000|5152|18,00|1000,00|1000,00|180,00||||||\r\n"
                + N("1", "00") + "|C190|060|5405|0,00|3000,00|0,00|0,00||||||\r\n" + N("1", "00") + "|C190|000|7102|0,00|500,00|0,00|0,00||||||\r\n"
                + N("0", "00") + "|C190|000|1202|18,00|200,00|200,00|36,00||||||\r\n" + N("0", "00") + "|C190|000|1556|0,00|70,00|0,00|0,00||||||\r\n" + N("1", "00") + "|C190|000|5202|18,00|80,00|80,00|14,40||||||\r\n"
                + N("0", "02") + I("000", "1102") + N("0", "00") + I("000", "1152") + N("0", "00") + I("060", "1403") + N("0", "00") + I("000", "1551") + N("0", "00") + I("000", "1102").TrimEnd(),
        });
        Assert.Equal((99_800m, 17_964m, 3_000m, 500m, 70m, 80m), (e.Vendas, e.IcmsDasVendas, e.VendasComSt, e.Exportacao, e.UsoEConsumo, e.DevolucoesDeCompra));
        // Com IPI e sem o desconto: 1.000 − 100 + 50.
        Assert.Equal(950m, e.Compras.Single(c => c.TemSt).Valor);
        Assert.Equal(60_950m, e.Compras.Where(c => !c.TemSt).Sum(c => c.Valor));
    }

    [Theory]
    [InlineData("5102", Movimento.Venda)]
    [InlineData("6107", Movimento.Venda)]
    [InlineData("6108", Movimento.Venda)]
    [InlineData("1108", Movimento.Outro)]
    [InlineData("5551", Movimento.Outro)]
    [InlineData("1403", Movimento.Compra)]
    [InlineData("1407", Movimento.UsoEConsumo)]
    [InlineData("5202", Movimento.DevolucaoDeCompra)]
    [InlineData("1202", Movimento.DevolucaoDeVenda)]
    [InlineData("2102", Movimento.Compra)]
    [InlineData("3102", Movimento.Compra)]
    [InlineData("1556", Movimento.UsoEConsumo)]
    [InlineData("1551", Movimento.Ativo)]
    [InlineData("5152", Movimento.Transferencia)]
    [InlineData("1152", Movimento.Transferencia)]
    [InlineData("7102", Movimento.Exportacao)]
    [InlineData("5502", Movimento.Exportacao)]
    [InlineData("5949", Movimento.Outro)]
    [InlineData("102", Movimento.Outro)]
    [InlineData("", Movimento.Outro)]
    public void Cfop_diz_o_que_a_nota_e(string cfop, Movimento movimento) => Assert.Equal(movimento, Movimentos.Ler(cfop));

    [Fact]
    public void Tres_arquivos_dao_o_tamanho_da_ECD_com_a_divisao_das_EFD()
    {
        // As EFD somam 110.000, com 18% em plásticos. A ECD tem 100.000.
        var r = Montar(Tres(G with { Vezes = 1.1m }));
        Assert.Equal((12, 100_000m, 60_000m), (r.Empresa.Grupos.Count(g => g.Area == Area.Vendas), Soma(r, Area.Vendas), Soma(r, Area.Compras)));
        var plasticos = r.Empresa.Grupos.Single(g => g.Area == Area.Vendas && g.Operacao.Produto == "39241000");
        Assert.Equal((18_000m, OrigemDoDado.Deduzido, "ECD, dividida pela EFD-Contribuições"), (plasticos.Operacao.Valor, plasticos.Origem, plasticos.DeOnde));
        var pergunta = r.Perguntas.Single(p => p.Id == RascunhoDaEmpresa.Tamanho);
        Assert.Equal("A ECD tem R$ 100.000,00 de vendas por mês, e as EFD, R$ 110.000,00. Qual usar?", pergunta.Texto);
        Assert.Equal(["ECD, 2025", "EFD, 2026"], pergunta.Opcoes!.Select(o => o.Texto));

        var pelaEfd = Montar(Tres(G with { Vezes = 1.1m }), (RascunhoDaEmpresa.Tamanho, 100));
        Assert.Equal((110_000m, 66_000m, 2026), (Soma(pelaEfd, Area.Vendas), Soma(pelaEfd, Area.Compras), pelaEfd.Empresa.AnoDosDados));
    }

    [Fact]
    public void Ate_dois_por_cento_ninguem_pergunta()
    {
        Assert.DoesNotContain(Montar(Tres(G with { Vezes = 1.02m })).Perguntas, p => p.Id == RascunhoDaEmpresa.Tamanho);
        Assert.Contains(Montar(Tres(G with { Vezes = 1.03m })).Perguntas, p => p.Id == RascunhoDaEmpresa.Tamanho);
    }

    /// <summary>E8 do plano: a soma dos doze produtos, com 1 centavo de folga por grupo.</summary>
    [Fact]
    public void Soma_dos_doze_produtos_fecha_com_a_conta_unica()
    {
        var mes = CalculoDaEmpresa.Calcular(Montar(Tres()).Empresa, new(), Casos.Tabelas);
        Assert.Equal(100_000m, mes.Hoje.Vendas);
        Assert.InRange(mes.Periodos.Single(p => p.Periodo == "2027-03").Vendas, 106_466.74m - 0.12m, 106_466.74m + 0.12m);
    }

    /// <summary>A ECD inventada toma 18% de tudo, e a EFD mostra um fornecedor que só passa 2,41%: a diferença aparece, e não some.</summary>
    [Fact]
    public void Cada_arquivo_se_confere_com_a_conta()
    {
        var c = Montar(Tres()).Conferencias.ToDictionary(x => x.Nome);
        Assert.True(c["ICMS a recolher, pela EFD"].Bate);
        Assert.True(c["PIS e Cofins a recolher, pela EFD"].Bate);
        Assert.True(c["PIS e Cofins a recolher"].Bate);
        Assert.Equal((false, 7_200m), (c["ICMS a recolher"].Bate, c["ICMS a recolher"].NoArquivo));
        Assert.Contains("fornecedor do Simples", c["ICMS a recolher"].SeNaoBate);
        // De outro tamanho, o imposto do mês não se compara.
        Assert.DoesNotContain(Montar(Tres(G with { Vezes = 1.1m })).Conferencias, x => x.Nome.Contains("EFD"));
        Assert.All(Montar(Tres(G with { Vezes = 1.1m }), (RascunhoDaEmpresa.Tamanho, 100)).Conferencias.Where(x => x.Nome.Contains("EFD")), x => Assert.True(x.Bate, x.Nome));
    }

    [Fact]
    public void Credito_pequeno_de_ICMS_e_indicio_de_Simples()
    {
        var r = Montar(Tres());
        var pergunta = r.Perguntas.Single(p => p.Id == RascunhoDaEmpresa.FornecedoresDoSimples);
        Assert.Equal("Ateliê Exemplo é do Simples?", pergunta.Texto);
        Assert.DoesNotContain(r.Perguntas, p => p.Id == RascunhoDaEmpresa.DoSimples);
        // Sem resposta, vale o lado prudente: menos crédito.
        decimal DoSimples(Rascunho x) => x.Empresa.Grupos.Where(g => g.Area == Area.Compras && g.Operacao.Vendedor == RegimeVendedor.SimplesNacional).Sum(g => g.Operacao.Valor);
        Assert.Equal(4_600m, DoSimples(r));
        Assert.Equal(4_600m, DoSimples(Montar(Tres(), (RascunhoDaEmpresa.FornecedoresDoSimples, 100))));
        var nao = Montar(Tres(), (RascunhoDaEmpresa.FornecedoresDoSimples, 0));
        Assert.Equal((0m, 60_000m), (DoSimples(nao), Soma(nao, Area.Compras)));
    }

    [Fact]
    public void So_com_as_EFD_a_empresa_tambem_se_monta()
    {
        var r = Montar(new ArquivosLidos().Com(Contribuicoes(G)).Com(Icms(G)));
        Assert.Equal((RegimeVendedor.LucroPresumido, "SP", 2026, "11222333000181"), (r.Empresa.Regime, r.Empresa.Uf, r.Empresa.AnoDosDados, r.Empresa.Cnpj));
        Assert.Equal((100_000m, 60_000m), (Soma(r, Area.Vendas), Soma(r, Area.Compras)));
        Assert.Equal(("Energia elétrica", 2_000m), r.Empresa.Grupos.Where(g => g.Area == Area.Despesas).Select(g => (g.Nome, g.Operacao.Valor)).Single());
        Assert.All(r.Empresa.Grupos, g => Assert.Equal(OrigemDoDado.Lido, g.Origem));
        Assert.DoesNotContain(r.Itens, i => i.Id is "estoque" or "receber" or "pagar");
        Assert.Equal(["ICMS a recolher, pela EFD", "PIS e Cofins a recolher, pela EFD"], r.Conferencias.Select(c => c.Nome));
        Assert.All(r.Conferencias, c => Assert.True(c.Bate));
        Assert.Equal(RegimeVendedor.LucroReal, Montar(new ArquivosLidos().Com(Contribuicoes(G with { Regime = "1" }))).Empresa.Regime);
    }

    [Fact]
    public void So_com_a_EFD_de_ICMS_a_venda_vem_sem_produto()
    {
        var r = Montar(new ArquivosLidos().Com(Icms(G)));
        Assert.Equal(("Revenda de mercadorias", 100_000m, 18m), r.Empresa.Grupos.Where(g => g.Area == Area.Vendas).Select(g => (g.Nome, g.Operacao.Valor, g.Operacao.Hoje.Icms)).Single());
        Assert.Contains(r.Avisos, a => a.Texto.Contains("não diz o regime"));
    }

    [Fact]
    public void Tres_meses_e_duas_filiais_dao_a_media()
    {
        var outra = G with { Cnpj = "11222333000262" };
        var a = new ArquivosLidos();
        foreach (var (mes, vezes) in new[] { (9, 0.9m), (10, 1.1m), (11, 1m) })
        {
            var g = G with { Inicio = new(2026, mes, 1), Vezes = vezes };
            a = a.Com(Contribuicoes(g)).Com(Icms(g)).Com(Icms(g with { Cnpj = outra.Cnpj }));
        }
        var r = Montar(a);
        Assert.Equal((3, 6), (a.Contribuicoes.Count, a.IcmsIpi.Count));
        Assert.Equal((100_000m, 120_000m), (Soma(r, Area.Vendas), Soma(r, Area.Compras)));
    }

    [Fact]
    public void Do_mesmo_mes_vale_a_retificadora_ou_a_ultima()
    {
        var a = new ArquivosLidos().Com(Contribuicoes(G)).Com(Contribuicoes(G with { Vezes = 2 }));
        Assert.Equal(200_000m, Assert.Single(a.Contribuicoes).VendaTotal);
        a = a.Com(Contribuicoes(G with { Vezes = 3, Finalidade = "1" })).Com(Contribuicoes(G));
        Assert.Equal(300_000m, Assert.Single(a.Contribuicoes).VendaTotal);
    }

    [Fact]
    public void Arquivo_de_outra_empresa_nao_se_mistura()
    {
        Assert.Contains("outra empresa", Assert.Throws<ErroDoSped>(() => new ArquivosLidos().Com(Ecd()).Com(Icms(G with { Cnpj = "99888777000100" }))).Message);
        Assert.Contains("outra empresa", Assert.Throws<ErroDoSped>(() => new ArquivosLidos().Com(Contribuicoes(G with { Cnpj = "99888777000100" })).Com(Ecd())).Message);
    }

    [Fact]
    public void Inventario_de_31_de_dezembro_vale_mais_que_o_da_ECD()
    {
        var r = Montar(Tres(G with { Inventario = new(2025, 12, 31) }));
        Assert.Equal(120_000m, r.Empresa.Estoque);
        Assert.Contains("inventário de 31/12/2025", r.Itens.Single(i => i.Id == "estoque").DeOnde);
        Assert.Contains("ECD", Montar(Tres(G with { Inventario = new(2024, 12, 31) })).Itens.Single(i => i.Id == "estoque").DeOnde);
        Assert.Contains("ECD", Montar(Tres(G with { Inventario = new(2026, 6, 30) })).Itens.Single(i => i.Id == "estoque").DeOnde);
        // O que é de terceiros não é estoque da empresa.
        Assert.Equal(120_000m, Icms(G with { Inventario = new(2025, 12, 31), Mais = "|H010|P01|UN|1,000|500,00|500,00|2||||" }).Inventario!.Valor);
    }

    [Fact]
    public void Inventario_vai_para_a_empresa_item_por_item()
    {
        var g = G with { Inventario = new(2025, 12, 31) };
        var empresa = Montar(Tres(g)).Empresa;
        Assert.Equal((12, 120_000m), (empresa.Inventario.Count, empresa.EstoqueComCredito));
        Assert.Equal(("Potes e pratos de plástico", "39241000", 21_000m), (empresa.Inventario[0].Nome, empresa.Inventario[0].Codigo, empresa.Inventario[0].Valor));
        // Vendido só com alíquota zero: continua na lista, sem dar crédito.
        const string Arroz = "|0200|ARROZ|Arroz||||00|10063021||||";
        var comArroz = Montar(new ArquivosLidos()
            .Com(Contribuicoes(g with { Mais = "|C180|55|01112026|30112026|ARROZ|10063021||1000,00|\r\n|C181|06|5102|1000,00|0,00||||||" }))
            .Com(Icms(g with { Mais = Arroz + "\r\n|H010|ARROZ|UN|1,000|700,00|700,00|0||||" }))).Empresa;
        Assert.True(comArroz.Inventario.Single(i => i.Codigo == "10063021").ForaDoCredito);
        Assert.Equal((120_700m, 120_000m), (comArroz.Estoque, comArroz.EstoqueComCredito));
        // Sem inventário de 31/12, vale só o total da ECD.
        Assert.Empty(Montar(Tres()).Empresa.Inventario);
        Assert.Empty(Montar(Tres(G with { Inventario = new(2026, 6, 30) })).Empresa.Inventario);
        // Vendido às vezes com imposto: dá crédito.
        Assert.DoesNotContain(Montar(Tres(g with { Mais = "|C180|55|01112026|30112026|P01|39241000||100,00|\r\n|C181|06|5102|100,00|0,00||||||" })).Empresa.Inventario, i => i.ForaDoCredito);
    }

    // LC 214, art. 381: o monofásico das Leis 10.147 e 10.485 dá o crédito do estoque; o comprado em alíquota zero, não.
    [Theory]
    [InlineData("33030010", "04", "5102", false)]
    [InlineData("10063021", null, null, true)]
    [InlineData("48181000", null, null, true)]
    [InlineData("22011000", null, null, true)]
    [InlineData("94036000", "08", "7102", false)]
    [InlineData("94036000", "06", "5102", true)]
    public void No_estoque_o_credito_depende_de_como_o_item_foi_comprado(string ncm, string? cst, string? cfop, bool fora)
    {
        var g = G with { Inventario = new(2025, 12, 31) };
        var venda = cst is null ? "" : $"\r\n|C180|55|01112026|30112026|ITEM|{ncm}||1000,00|\r\n|C181|{cst}|{cfop}|1000,00|0,00||||||";
        var item = $"|0200|ITEM|Item||||00|{ncm}||||\r\n|H010|ITEM|UN|1,000|700,00|700,00|0||||";

        var empresa = Montar(new ArquivosLidos().Com(Contribuicoes(g with { Mais = venda.TrimStart() })).Com(Icms(g with { Mais = item }))).Empresa;

        Assert.Equal(fora, empresa.Inventario.Single(i => i.Valor == 700m).ForaDoCredito);
    }

    [Fact]
    public void Inventarios_das_filiais_somam_e_lista_grande_demais_fica_no_total()
    {
        var g = G with { Inventario = new(2025, 12, 31) };
        var duas = Montar(new ArquivosLidos().Com(Contribuicoes(g)).Com(Icms(g)).Com(Icms(g with { Cnpj = "11222333000262" }))).Empresa;
        Assert.Equal((12, 240_000m, 240_000m), (duas.Inventario.Count, duas.Estoque, duas.EstoqueComCredito));
        var muitos = string.Join("\r\n", Enumerable.Range(1, RascunhoDaEmpresa.MaximoDoInventario).Select(i => $"|H010|X{i}|UN|1,000|1,00|1,00|0||||"));
        var demais = Montar(new ArquivosLidos().Com(Contribuicoes(g)).Com(Icms(g with { Mais = muitos }))).Empresa;
        Assert.Equal((0, 125_000m), (demais.Inventario.Count, demais.Estoque));
    }

    [Fact]
    public void Muitos_produtos_viram_uma_linha_no_fim()
    {
        var muitos = Enumerable.Range(0, 250).Select(i => new ProdutoInventado($"M{i}", $"{10_000_000 + i}", $"Produto {i}", 1_000 - i, 500, 1)).ToList();
        var r = Montar(new ArquivosLidos().Com(Contribuicoes(G with { Produtos = muitos })).Com(Icms(G with { Produtos = muitos })));
        var vendas = r.Empresa.Grupos.Where(g => g.Area == Area.Vendas).ToList();
        Assert.Equal((RascunhoDaEmpresa.MaximoDeProdutos + 1, muitos.Sum(p => p.Venda), "Outros 50 produtos"), (vendas.Count, vendas.Sum(g => g.Operacao.Valor), vendas[^1].Nome));
        Assert.Equal(r.Empresa.Grupos.Count, r.Empresa.Grupos.Select(g => g.Id).Distinct().Count());
    }

    [Fact]
    public void Regimes_em_conflito_avisam()
    {
        var r = Montar(new ArquivosLidos().Com(Ecd()).Com(Contribuicoes(G with { Regime = "1" })));
        Assert.Equal(RegimeVendedor.LucroPresumido, r.Empresa.Regime);
        Assert.Contains(r.Avisos, a => a.Texto.Contains("A ECD diz Lucro Presumido, e a EFD-Contribuições, Lucro Real"));
    }

    [Fact]
    public void Registro_que_ainda_nao_se_le_avisa()
    {
        Assert.Contains("C400", Assert.Single(Contribuicoes(G with { Mais = "|C400|2D||1||" }).Avisos).Texto);
        Assert.Contains("C800", Assert.Single(Icms(G with { Mais = "|C800|59|00|1|||||||||||" }).Avisos).Texto);
    }

    [Fact]
    public void Um_leitor_nao_le_o_arquivo_do_outro()
    {
        Assert.Equal((TipoDeArquivo.EfdContribuicoes, TipoDeArquivo.EfdIcmsIpi),
            (Reconhecedor.Reconhecer(GeradorDeEfd.Arquivo(G.Contribuicoes())), Reconhecedor.Reconhecer(GeradorDeEfd.Arquivo(G.IcmsIpi()))));
        Assert.Throws<ErroDoSped>(() => LeitorDaEfdContribuicoes.Ler(GeradorDeEfd.Arquivo(G.IcmsIpi())));
        Assert.Throws<ErroDoSped>(() => LeitorDaEfdIcmsIpi.Ler(GeradorDeEfd.Arquivo(G.Contribuicoes())));
        Assert.Equal(ErroDoSped.Cortado, Assert.Throws<ErroDoSped>(() => LeitorDaEfdIcmsIpi.Ler(GeradorDeEfd.Arquivo(G.IcmsIpi()[..^40]))).Message);
    }

    /// <summary>Dividir a venda entre quem consome e empresas não muda o custo do produto: cada parte leva a dela.</summary>
    [Fact]
    public void Produto_dividido_continua_ligado_a_compra_dele()
    {
        var h = new Hipoteses();
        decimal Preco(DadosDaEmpresa e, string id) => Reajuste.PrecoQueMantemASobra(e, id, h, Casos.Tabelas)!.Single(p => p.Periodo == "2027-03").Valor;
        var (inteira, dividida) = (Montar(Tres()).Empresa, Montar(Tres(), (RascunhoDaEmpresa.ParaEmpresas, 40)).Empresa);
        // Toalhas vêm do fornecedor do Simples: o nome da compra termina em ", do Simples".
        foreach (var ncm in new[] { "39241000", "63026000" })
        {
            Assert.Equal(Preco(inteira, $"efd:v:{ncm}"), Preco(dividida, $"efd:v:{ncm}") + Preco(dividida, $"efd:v:{ncm}:e"), 1);
        }
        // De uma vez, a página acha o mesmo que de um em um.
        var contas = new ContasDaEmpresa(dividida, h, Casos.Tabelas);
        var deUmaVez = contas.PrecosQueMantemASobra("2027-03");
        foreach (var id in new[] { "efd:v:39241000", "efd:v:39241000:e", "efd:v:63026000:e" })
        {
            Assert.Equal(Reajuste.PrecoQueMantemASobra(dividida, id, h, Casos.Tabelas)!.Single(p => p.Periodo == "2027-03").PrecoFinal, deUmaVez[id]);
        }
        var pagina = PaginasDaEmpresa.Vendas(contas, "2027-03");
        Assert.DoesNotContain("precisa ter o mesmo nome", pagina.Resposta + pagina.Complemento);
    }

    [Fact]
    public void Empresa_montada_se_guarda_e_se_abre_igual()
    {
        foreach (var respostas in new (string, decimal)[][] { [], [(RascunhoDaEmpresa.ParaEmpresas, 40), (RascunhoDaEmpresa.FornecedoresDoSimples, 0), (RascunhoDaEmpresa.Crescimento, 12)] })
        {
            var empresa = Montar(Tres(), respostas).Empresa;
            Assert.Equal(empresa.Grupos.Count, empresa.Grupos.Select(g => g.Id).Distinct().Count());
            Assert.Equal(empresa, ArquivoDaEmpresa.Ler(ArquivoDaEmpresa.Escrever(new(empresa, new())), Casos.Tabelas)!.Empresa);
        }
    }

    [Theory]
    [InlineData(2023, true)]
    [InlineData(2025, false)]
    [InlineData(2026, false)]
    [InlineData(2027, true)]
    public void Anos_distantes_avisam(int ano, bool avisa)
    {
        var r = Montar(new ArquivosLidos().Com(Ecd()).Com(Contribuicoes(G with { Inicio = new(ano, 5, 1) })));
        Assert.Equal(avisa ? [$"A ECD é de 2025, e as EFD, de {ano}: os produtos de um ano dividem as vendas do outro."] : [], r.Avisos.Where(a => a.Codigo == "anos").Select(a => a.Texto));
    }

    /// <summary>Quem salva o arquivo no Bloco de Notas troca as letras, e "plástico" virava "plÃ¡stico".</summary>
    [Fact]
    public void Acento_certo_nas_duas_codificacoes()
    {
        var texto = GeradorDeEfd.Exemplo.Contribuicoes();
        string[] Nomes(Encoding letras) => [.. LeitorDaEfdContribuicoes.Ler(new MemoryStream(letras.GetBytes(texto))).Vendas.Select(v => v.Nome)];
        Assert.Contains("Potes e pratos de plástico", Nomes(Encoding.Latin1));
        Assert.Equal(Nomes(Encoding.Latin1), Nomes(new UTF8Encoding(false)));
        Assert.Equal(Nomes(Encoding.Latin1), Nomes(new UTF8Encoding(true)));
    }

    private static ArquivosLidos ComSt()
    {
        var produto = G.Produtos[0].Codigo;
        var venda = "|C180|55|01112026|30112026|X3|22021000||1000,00|\r\n|C181|04|5405|1000,00|0,00||||||";
        var compra = "|C100|0|1|F1|55|00|1|9||01112026|01112026|500,00|0|0,00|0,00|500,00|9|0,00|0,00|0,00|0,00|0,00|0,00|0,00|0,00|0,00|0,00|0,00|0,00|\r\n"
            + $"|C170|1|{produto}||1,00000|UN|500,00|0,00|0|060|1403||500,00|0,00|0,00|0,00|0,00|0,00||||0,00|0,00|0,00|||||||||||||";
        return new ArquivosLidos().Com(Ecd()).Com(Contribuicoes(G with { Mais = venda })).Com(Icms(G with { Mais = compra }));
    }

    [Fact]
    public void O_que_tem_ST_fica_guardado_na_empresa_com_o_mesmo_valor_da_lista()
    {
        // Arrange
        var arquivos = ComSt();

        // Act
        var r = Montar(arquivos);

        // Assert
        string Lista(string id) => r.Itens.Single(i => i.Id == id).Valor;
        Assert.Equal((Lista("st"), Lista("st:c")), (FormatoBr.Numero(r.Empresa.VendasComStFora!.Value), FormatoBr.Numero(r.Empresa.ComprasComStFora!.Value)));
        Assert.True(r.Empresa.VendasComStFora > 0 && r.Empresa.ComprasComStFora > 0);
    }

    [Fact]
    public void O_valor_guardado_cresce_junto_com_os_grupos()
    {
        var arquivos = ComSt();

        var (antes, depois) = (Montar(arquivos).Empresa, Montar(arquivos, (RascunhoDaEmpresa.Crescimento, 10)).Empresa);

        Assert.Equal(decimal.Round(antes.VendasComStFora!.Value * 1.1m, 0), decimal.Round(depois.VendasComStFora!.Value, 0));
        Assert.Equal(decimal.Round(antes.ComprasComStFora!.Value * 1.1m, 0), decimal.Round(depois.ComprasComStFora!.Value, 0));
    }

    [Fact]
    public void EFD_sem_ST_guarda_zero_e_so_a_ECD_nao_sabe()
    {
        var (comEfd, soEcd) = (Montar(Tres()).Empresa, Montar(new ArquivosLidos().Com(Ecd())).Empresa);

        Assert.Equal((0m, 0m), (comEfd.VendasComStFora, comEfd.ComprasComStFora));
        Assert.Equal((null, null), (soEcd.VendasComStFora, soEcd.ComprasComStFora));
    }
}
