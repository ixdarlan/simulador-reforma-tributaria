using Simulador.Empresa.Notas;
using Simulador.Motor;
using Simulador.Sped;
using static Simulador.Testes.Notas.XmlDeTeste;

namespace Simulador.Testes.Notas;

public class RascunhoDasNotasTestes
{
    private const string SemPisCofins = "<PISNT><CST>06</CST></PISNT>", SemCofins = "<COFINSNT><CST>06</CST></COFINSNT>";

    // CST 99 sem alíquota: não diz o regime nem que o produto é de alíquota zero.
    private const string PisSemAliquota = "<PISOutr><CST>99</CST><pPIS>0.00</pPIS></PISOutr>", CofinsSemAliquota = "<COFINSOutr><CST>99</CST><pCOFINS>0.00</pCOFINS></COFINSOutr>";

    private static NotasLidas Ler(params string[] xmls) => PastaDeNotas.Ler([.. xmls.Select((x, i) => new ArquivoPorLer($"{i}.xml", () => Arquivo(x)))]);

    private static Rascunho Montar(NotasLidas lidas, Dictionary<string, decimal>? respostas = null) =>
        RascunhoDasNotas.Montar(lidas, null, respostas ?? [], new Hipoteses(), Casos.Tabelas);

    [Fact]
    public void Mostra_as_vendas_as_notas_que_nao_contaram_e_se_o_total_fecha()
    {
        // Arrange
        var nota = Nota(Item(), total: 600);
        var lidas = Ler(nota, nota, "<a/>");

        // Act
        var r = Montar(lidas);

        // Assert
        Assert.Single(r.Itens, i => i.Grupo == GrupoDeItens.Vendas && i.Valor == "600,00");
        Assert.Contains(r.Itens, i => i.Grupo == GrupoDeItens.ForaDaConta && i.Motivo!.Contains("repetida", StringComparison.OrdinalIgnoreCase));
        Assert.True(Assert.Single(r.Conferencias).Bate);
        Assert.Contains(r.Avisos, a => a.Texto.StartsWith("2.xml: ", StringComparison.Ordinal));
        Assert.Single(r.Empresa.Grupos);
    }

    [Fact]
    public void A_conferencia_das_vendas_nao_parece_dizer_que_tudo_entrou_na_conta()
    {
        // Arrange
        var lidas = Ler(Nota(Item(), total: 600));

        // Act
        var conferencia = Assert.Single(Montar(lidas).Conferencias);

        // Assert
        Assert.Equal(("Soma dos itens", "Total das notas"), (conferencia.RotuloDaConta, conferencia.RotuloDoArquivo));
        Assert.Equal(
            "Confere: os itens somam o total das notas. São todas as notas de venda lidas, com o que ficou fora, e não o que entrou na conta.",
            conferencia.SeBate);
        Assert.DoesNotContain("na conta, ", conferencia.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Total_que_nao_fecha_com_os_itens_aparece_mesmo_por_pouco()
    {
        var r = Montar(Ler(Nota(Item(), total: 600.50m)));

        Assert.Contains(r.Avisos, a => a.Texto.Contains("0,50", StringComparison.Ordinal));
    }

    [Fact]
    public void Sem_saber_de_quem_e_a_pasta_pergunta_e_a_resposta_vira_compras()
    {
        // Arrange
        var lidas = Ler(Nota(Item(), emitente: Fornecedor, destinatario: Matriz, consumidorFinal: 0, indicadorDoDestinatario: 1));

        // Act
        var antes = Montar(lidas);
        var pergunta = antes.Perguntas.Single(p => p.Id == RascunhoDasNotas.Lado);
        var depois = Montar(lidas, new() { [pergunta.Id] = pergunta.Opcoes![1].Valor });

        // Assert
        Assert.Equal(Como.FaltaResponder, antes.Itens.Single(i => i.Id == "lado").Como);
        Assert.Equal(Simulador.Empresa.Area.Compras, Assert.Single(depois.Empresa.Grupos).Area);
        Assert.Contains(depois.Perguntas, p => p.Id == RascunhoDasNotas.Lado);
    }

    [Fact]
    public void Sem_o_regime_nas_notas_pergunta_e_a_resposta_vale()
    {
        // Arrange
        var lidas = Ler(Nota(Item(ncm: "10063021", pis: SemPisCofins, cofins: SemCofins)));

        // Act
        var antes = Montar(lidas);
        var pergunta = Assert.Single(antes.Perguntas);
        var depois = Montar(lidas, new() { [pergunta.Id] = pergunta.Opcoes![0].Valor });

        // Assert
        Assert.Equal((RascunhoDasNotas.Regime, "Lucro Real", "Lucro Presumido"), (pergunta.Id, pergunta.Opcoes[0].Texto, pergunta.Opcoes[1].Texto));
        Assert.Equal(Como.FaltaResponder, antes.Itens.Single(i => i.Id == "regime").Como);
        Assert.Equal((RegimeVendedor.LucroReal, Como.Lido), (depois.Empresa.Regime, depois.Itens.Single(i => i.Id == "regime").Como));
    }

    private static string VendaNoReal => Nota(Item(pis: "<PISAliq><CST>01</CST><pPIS>1.65</pPIS></PISAliq>", cofins: "<COFINSAliq><CST>01</CST><pCOFINS>7.60</pCOFINS></COFINSAliq>"));

    private static string Compra(int crt = 3, string cfop = "5102") => Nota(
        Item(cfop: cfop, valor: 400, icms: crt == 1 ? "<ICMSSN102><orig>0</orig><CSOSN>102</CSOSN></ICMSSN102>" : "<ICMS00><orig>0</orig><CST>00</CST><pICMS>18.00</pICMS></ICMS00>",
            pis: PisSemAliquota, cofins: CofinsSemAliquota),
        total: 400, crt: crt, emitente: Fornecedor, destinatario: Matriz, consumidorFinal: 0, indicadorDoDestinatario: 1, chave: Chave[..^4] + "0002");

    [Fact]
    public void No_Simples_pergunta_a_receita_de_12_meses_e_a_resposta_vale()
    {
        // Arrange
        var lidas = Ler(Nota(Item(icms: "<ICMSSN102><orig>0</orig><CSOSN>102</CSOSN></ICMSSN102>", pis: SemPisCofins, cofins: SemCofins), crt: 1));

        // Act
        var antes = Montar(lidas);
        var pergunta = antes.Perguntas.Single(p => p.Id == RascunhoDasNotas.Receita);
        var depois = Montar(lidas, new() { [pergunta.Id] = 1_200_000 });

        // Assert
        Assert.True(pergunta.EmReais);
        Assert.Contains("vezes 12", pergunta.PorQue);
        Assert.Equal((7200m, Como.Deduzido), (antes.Empresa.Simples!.Receita12Meses, antes.Itens.Single(i => i.Id == "receita").Como));
        Assert.Equal((1_200_000m, Como.Lido), (depois.Empresa.Simples!.Receita12Meses, depois.Itens.Single(i => i.Id == "receita").Como));
        Assert.Contains(depois.Perguntas, p => p.Id == RascunhoDasNotas.Receita);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0.01, true)]
    [InlineData(4_800_000, true)]
    [InlineData(4_800_000.01, false)]
    public void Receita_respondida_vai_ate_o_limite_do_Simples(double receita, bool vale) =>
        Assert.Equal(vale, RascunhoDasNotas.Aceita(RascunhoDasNotas.Receita, (decimal)receita));

    [Fact]
    public void Fornecedor_sem_PIS_na_nota_pergunta_o_regime_e_a_resposta_vale()
    {
        // Arrange
        var lidas = Ler(VendaNoReal, Compra());

        // Act
        var antes = Montar(lidas);
        var pergunta = antes.Perguntas.Single(p => p.Id.StartsWith(RascunhoDasNotas.RegimeDoFornecedor, StringComparison.Ordinal));
        var depois = Montar(lidas, new() { [pergunta.Id] = pergunta.Opcoes![1].Valor });

        // Assert
        RegimeVendedor DoFornecedor(Rascunho r) => r.Empresa.Grupos.Single(g => g.Area == Simulador.Empresa.Area.Compras).Operacao.Vendedor;
        Assert.Equal((RegimeVendedor.LucroReal, RegimeVendedor.LucroPresumido), (DoFornecedor(antes), DoFornecedor(depois)));
        Assert.Contains("Lucro Real", pergunta.PorQue);
        Assert.Equal((Como.Deduzido, Como.Lido), (antes.Itens.Single(i => i.Id == pergunta.Id).Como, depois.Itens.Single(i => i.Id == pergunta.Id).Como));
    }

    [Fact]
    public void Cada_fornecedor_tem_a_sua_pergunta_e_a_resposta_so_muda_as_compras_dele()
    {
        // Arrange
        var outro = Nota(Item(valor: 200, pis: PisSemAliquota, cofins: CofinsSemAliquota), total: 200, emitente: Cliente, destinatario: Matriz,
            consumidorFinal: 0, indicadorDoDestinatario: 1, chave: Chave[..^4] + "0003");
        var lidas = Ler(VendaNoReal, Compra(), outro);

        // Act
        var perguntas = Montar(lidas).Perguntas.Where(p => p.Id.StartsWith(RascunhoDasNotas.RegimeDoFornecedor, StringComparison.Ordinal)).ToList();
        var depois = Montar(lidas, new() { [perguntas[0].Id] = perguntas[0].Opcoes![1].Valor });

        // Assert
        Assert.Equal(2, perguntas.Count);
        Assert.Equal([RegimeVendedor.LucroReal, RegimeVendedor.LucroPresumido],
            depois.Empresa.Grupos.Where(g => g.Area == Simulador.Empresa.Area.Compras).Select(g => g.Operacao.Vendedor).Order());
    }

    [Fact]
    public void Com_muitos_fornecedores_pergunta_so_dos_cinco_que_mais_vendem()
    {
        var compras = Enumerable.Range(1, 8).Select(n => Nota(Item(valor: n * 100, pis: PisSemAliquota, cofins: CofinsSemAliquota), total: n * 100,
            emitente: $"{n:00}345678000199", destinatario: Matriz, consumidorFinal: 0, indicadorDoDestinatario: 1, chave: Chave[..^4] + $"{n + 10:0000}"));

        var r = Montar(Ler([VendaNoReal, .. compras]));

        Assert.Equal(5, r.Perguntas.Count(p => p.Id.StartsWith(RascunhoDasNotas.RegimeDoFornecedor, StringComparison.Ordinal)));
        Assert.Contains(r.Itens, i => i.Id == "fornecedor.outros" && i.Valor == "3");
    }

    [Theory]
    [InlineData("5102", AnexoSimples.I)]
    [InlineData("5101", AnexoSimples.II)]
    public void Fornecedor_do_Simples_sai_pelo_CFOP_ate_a_pessoa_dizer_o_anexo(string cfop, AnexoSimples suposto)
    {
        // Arrange
        var lidas = Ler(VendaNoReal, Compra(crt: 1, cfop: cfop));
        var outro = suposto == AnexoSimples.I ? AnexoSimples.II : AnexoSimples.I;

        // Act
        var antes = Montar(lidas);
        var pergunta = antes.Perguntas.Single(p => p.Id.StartsWith(RascunhoDasNotas.AnexoDoFornecedor, StringComparison.Ordinal));
        var depois = Montar(lidas, new() { [pergunta.Id] = pergunta.Opcoes![outro == AnexoSimples.I ? 0 : 1].Valor });

        // Assert
        AnexoSimples DoFornecedor(Rascunho r) => r.Empresa.Grupos.Single(g => g.Area == Simulador.Empresa.Area.Compras).Operacao.Simples!.Anexo;
        Assert.Equal((suposto, outro), (DoFornecedor(antes), DoFornecedor(depois)));
        Assert.Equal((Como.Deduzido, Como.Lido), (antes.Itens.Single(i => i.Id == pergunta.Id).Como, depois.Itens.Single(i => i.Id == pergunta.Id).Como));
    }
}
