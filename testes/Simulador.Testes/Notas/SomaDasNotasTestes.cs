using Simulador.Empresa;
using Simulador.Empresa.Notas;
using Simulador.Motor;
using static Simulador.Testes.Notas.XmlDeTeste;

namespace Simulador.Testes.Notas;

public class SomaDasNotasTestes
{
    private const string SemPisCofins = "<PISNT><CST>06</CST></PISNT>", SemCofins = "<COFINSNT><CST>06</CST></COFINSNT>";
    private static readonly string Arroz = Item(2, "Arroz", "10063021", valor: 400, pis: SemPisCofins, cofins: SemCofins,
        icms: "<ICMS00><orig>0</orig><CST>00</CST><pICMS>7.00</pICMS></ICMS00>");

    private static string Numerada(int n) => Chave[..^4] + n.ToString("0000", System.Globalization.CultureInfo.InvariantCulture);

    private static NotaFiscal Ler(string xml) => LeitorDaNfe.Ler(Arquivo(xml));

    private static NotaFiscal Venda(int n, string? itens = null, string data = "2026-12-26", decimal total = 1000) =>
        Ler(Nota(itens ?? Item() + Arroz, total: total, chave: Numerada(n), data: data));

    private static NotaFiscal DoCliente(int n, string itens, decimal total) =>
        Ler(Nota(itens, total: total, chave: Numerada(n), emitente: Cliente, destinatario: Matriz, finalidade: 4));

    private static MesDasNotas Somar(DadosDaEmpresa? aberta, params NotaFiscal[] notas) =>
        SomaDasNotas.Montar(NotasDoMes.Separar(notas, new HashSet<string>()), aberta, null, new Hipoteses(), Casos.Tabelas);

    private static MesDasNotas Somar(params NotaFiscal[] notas) => Somar(null, notas);

    private static decimal Valor(MesDasNotas m, Area area) => m.Empresa.Grupos.Where(g => g.Area == area).Sum(g => g.Operacao.ValorDaOperacao);

    [Fact]
    public void Duas_notas_viram_o_mes_da_empresa_por_produto()
    {
        // Arrange e Act
        var m = Somar(Venda(1), Venda(2));
        var conta = CalculoDaEmpresa.Calcular(m.Empresa, new Hipoteses(), Casos.Tabelas);

        // Assert
        Assert.Equal((RegimeVendedor.LucroPresumido, "SP", 2026), (m.Empresa.Regime, m.Empresa.Uf, m.Empresa.AnoDosDados));
        Assert.Equal(["Arroz", "Panela"], m.Empresa.Grupos.Select(g => g.Nome).Order());
        Assert.All(m.Empresa.Grupos, g => Assert.Equal((Area.Vendas, OrigemDoDado.Lido), (g.Area, g.Origem)));
        Assert.Equal(2000m, conta.Hoje.Vendas);
        // Nota a nota são 1.038,80 cada uma. O mês arredonda uma vez só, sobre a soma, e pode diferir em um centavo.
        Assert.InRange(conta.Periodos.First(p => p.Periodo == "2027-03").Vendas, 2077.59m, 2077.61m);
        Assert.False(m.PerguntarRegime);
        Assert.Equal((2000m, 2000m), (m.NosItens, m.NasNotas));
    }

    [Fact]
    public void A_empresa_somada_das_notas_nao_fala_em_EFD_nem_em_beneficio()
    {
        // Arrange: a panela paga o PIS e a Cofins comuns, e a cerveja com ST fica fora.
        var comSt = Item(2, "Cerveja", "22030000", cfop: "5405", valor: 50, icms: "<ICMS60><orig>0</orig><CST>60</CST></ICMS60>");
        var m = Somar(Venda(1, Item() + comSt, total: 650));
        var contas = new ContasDaEmpresa(m.Empresa, new Hipoteses(), Casos.Tabelas);

        // Act
        var avisos = PaginasDaEmpresa.Avisos(contas);
        var visaoGeral = PaginasDaEmpresa.VisaoGeral(contas, "2027-03");

        // Assert
        Assert.Contains(avisos, a => a.StartsWith("As notas trouxeram R$ 50,00 por mês de vendas com ICMS-ST", StringComparison.Ordinal));
        Assert.All(avisos.Append(visaoGeral.Limite), a =>
        {
            Assert.DoesNotContain("EFD", a);
            Assert.DoesNotContain("benefício daquela venda", a);
        });
    }

    [Fact]
    public void Pis_e_Cofins_diferentes_do_comum_sao_ditos_como_da_nota()
    {
        var zerada = Item(pis: SemPisCofins, cofins: SemCofins);
        var contas = new ContasDaEmpresa(Somar(Venda(1, zerada, total: 600)).Empresa, new Hipoteses(), Casos.Tabelas);

        var aviso = Assert.Single(PaginasDaEmpresa.Avisos(contas), a => a.Contains("PIS e a Cofins são os", StringComparison.Ordinal));

        Assert.Equal("Panela: O PIS e a Cofins são os da nota fiscal: valem para aquela venda, e não para o produto.", aviso);
    }

    [Fact]
    public void Devolucao_abate_do_mesmo_produto()
    {
        var m = Somar(Venda(1), Venda(2), DoCliente(3, Item(cfop: "5202"), 600));

        Assert.Equal(600m, m.Empresa.Grupos.Single(g => g.Nome == "Panela").Operacao.ValorDaOperacao);
        Assert.Equal(800m, m.Empresa.Grupos.Single(g => g.Nome == "Arroz").Operacao.ValorDaOperacao);
        Assert.Equal(600m, m.Devolvido);
    }

    [Fact]
    public void Devolucao_de_produto_sem_venda_abate_das_outras_e_avisa()
    {
        var m = Somar(Venda(1), DoCliente(3, Item(nome: "Copo", ncm: "70133700", cfop: "5202", valor: 100), 100));

        Assert.Equal(900m, Valor(m, Area.Vendas));
        Assert.Contains(m.Avisos, a => a.Contains("sem venda", StringComparison.Ordinal));
    }

    [Fact]
    public void Venda_para_empresa_fica_numa_linha_a_parte()
    {
        var paraEmpresa = Ler(Nota(Item(), chave: Numerada(2), destinatario: Cliente, consumidorFinal: 0, indicadorDoDestinatario: 1));

        var m = Somar(Venda(1, Item(), total: 600), paraEmpresa);

        Assert.Equal([TipoComprador.ConsumidorFinal, TipoComprador.LucroReal], m.Empresa.Grupos.Select(g => g.Operacao.Comprador).Order());
        Assert.Single(m.Empresa.Grupos, g => g.Id.EndsWith(":e", StringComparison.Ordinal));
    }

    [Fact]
    public void Duas_contas_do_mesmo_produto_nunca_dividem_o_nome_de_dentro()
    {
        // Arrange: duas empresas compram a mesma panela, uma para revender e outra para usar.
        var revende = Ler(Nota(Item(), chave: Numerada(1), destinatario: Cliente, consumidorFinal: 0, indicadorDoDestinatario: 1));
        var usa = Ler(Nota(Item(), chave: Numerada(2), destinatario: Cliente, consumidorFinal: 1, indicadorDoDestinatario: 1));

        // Act
        var m = Somar(revende, usa);

        // Assert
        Assert.Equal(2, m.Empresa.Grupos.Select(g => g.Id).Distinct().Count());
        Assert.All(m.Empresa.Grupos, g => Assert.EndsWith(":e", g.Id, StringComparison.Ordinal));
    }

    private static bool Reabre(MesDasNotas m) =>
        ArquivoDaEmpresa.Ler(ArquivoDaEmpresa.Escrever(new(m.Empresa, new Hipoteses())), Casos.Tabelas) is not null;

    /// <summary>Achado do AppSec: um XML estranho não pode gravar uma empresa que depois não abre.</summary>
    [Theory]
    [InlineData("SP", "EX")]
    [InlineData("EX", "SP")]
    public void Compra_com_UF_de_fora_do_pais_fica_fora_e_a_empresa_reabre(string origem, string destino)
    {
        // Arrange
        var compra = Ler(Nota(Item(valor: 300), total: 300, chave: Numerada(7), emitente: Fornecedor, destinatario: Matriz, consumidorFinal: 0,
            indicadorDoDestinatario: 1)) with
        { UfDoEmitente = origem, UfDoDestino = destino };

        // Act
        var m = Somar(Venda(1), Venda(2), compra);

        // Assert
        Assert.DoesNotContain(m.Empresa.Grupos, g => g.Area == Area.Compras);
        Assert.Equal(Area.Compras, Assert.Single(m.Fora).Area);
        Assert.True(Reabre(m));
    }

    [Fact]
    public void Grupo_so_com_frete_depois_da_media_nao_entra_e_a_empresa_reabre()
    {
        // Arrange: um centavo de produto em dois meses vira 0,00, e o frete sobraria sozinho.
        var centavo = Venda(1, Item(nome: "Copo", ncm: "70133700", valor: 0.01m, frete: 10), total: 10.01m);

        // Act
        var m = Somar(centavo, Venda(2, data: "2026-11-30"));

        // Assert
        Assert.DoesNotContain(m.Empresa.Grupos, g => g.Nome == "Copo");
        Assert.True(Reabre(m));
    }

    [Fact]
    public void Compra_de_outro_mes_entra_no_mes_das_vendas_e_isso_e_dito()
    {
        var compra = Ler(Nota(Item(valor: 300), total: 300, chave: Numerada(7), emitente: Fornecedor, destinatario: Matriz, data: "2026-11-30",
            consumidorFinal: 0, indicadorDoDestinatario: 1));

        var m = Somar(Venda(1), Venda(2), compra);

        Assert.Equal((2000m, 300m), (Valor(m, Area.Vendas), Valor(m, Area.Compras)));
        Assert.Contains(m.Avisos, a => a.Contains("outro mês", StringComparison.Ordinal));
    }

    [Fact]
    public void Item_com_ST_fica_fora_com_o_valor_e_o_motivo()
    {
        var comSt = Item(2, "Cerveja", "22030000", cfop: "5405", valor: 50, icms: "<ICMS60><orig>0</orig><CST>60</CST></ICMS60>");

        var m = Somar(Venda(1, Item() + comSt, total: 650));

        Assert.Equal(50m, m.Empresa.VendasComStFora);
        var fora = Assert.Single(m.Fora);
        Assert.Equal((Area.Vendas, 50m, 1), (fora.Area, fora.Valor, fora.Itens));
        Assert.Contains("substituição tributária", fora.Motivo);
    }

    [Fact]
    public void Notas_de_dois_meses_valem_a_media_e_isso_e_dito()
    {
        var m = Somar(Venda(1, data: "2026-11-30"), Venda(2));

        Assert.Equal(1000m, Valor(m, Area.Vendas));
        Assert.Contains(m.Avisos, a => a.Contains("2 meses", StringComparison.Ordinal));
    }

    [Fact]
    public void Compras_dos_fornecedores_entram_e_a_devolucao_abate()
    {
        // Arrange
        var compra = Ler(Nota(Item(valor: 300), total: 300, chave: Numerada(7), emitente: Fornecedor, destinatario: Matriz, consumidorFinal: 0, indicadorDoDestinatario: 1));
        var doSimples = Ler(Nota(Item(valor: 100, icms: "<ICMSSN102><orig>0</orig><CSOSN>102</CSOSN></ICMSSN102>"), total: 100, crt: 1, chave: Numerada(8),
            emitente: Fornecedor, destinatario: Matriz, consumidorFinal: 0, indicadorDoDestinatario: 1));
        var devolvida = Ler(Nota(Item(cfop: "5202", valor: 40), total: 40, chave: Numerada(9), destinatario: Fornecedor, finalidade: 4));

        // Act
        var m = Somar(Venda(1), Venda(2), Venda(3), compra, doSimples, devolvida);

        // Assert
        Assert.Equal(360m, Valor(m, Area.Compras));
        var simples = Assert.Single(m.Empresa.Grupos, g => g.Area == Area.Compras && g.Operacao.Vendedor == RegimeVendedor.SimplesNacional);
        Assert.EndsWith(":s", simples.Id, StringComparison.Ordinal);
        Assert.Equal(3000m, Valor(m, Area.Vendas));
    }

    [Fact]
    public void Sem_o_PIS_dizer_o_regime_pergunta_e_a_empresa_aberta_responde()
    {
        // Arrange
        var nota = Venda(1, Arroz, total: 400);
        var aberta = new DadosDaEmpresa { Nome = "Minha loja", Regime = RegimeVendedor.LucroReal, Uf = "SP" };

        // Act
        var (semEmpresa, comEmpresa) = (Somar(nota), Somar(aberta, nota));

        // Assert
        Assert.Equal((true, RegimeVendedor.LucroPresumido), (semEmpresa.PerguntarRegime, semEmpresa.Empresa.Regime));
        Assert.Equal((false, RegimeVendedor.LucroReal, "Minha loja"), (comEmpresa.PerguntarRegime, comEmpresa.Empresa.Regime, comEmpresa.Empresa.Nome));
    }

    [Fact]
    public void No_Simples_a_receita_de_12_meses_sai_das_vendas_do_mes()
    {
        var nota = Ler(Nota(Item(icms: "<ICMSSN102><orig>0</orig><CSOSN>102</CSOSN></ICMSSN102>", pis: SemPisCofins, cofins: SemCofins), crt: 1));

        var m = Somar(nota);

        Assert.Equal((RegimeVendedor.SimplesNacional, new DadosDoSimples(AnexoSimples.I, 7200, 600)), (m.Empresa.Regime, m.Empresa.Simples));
    }
}
