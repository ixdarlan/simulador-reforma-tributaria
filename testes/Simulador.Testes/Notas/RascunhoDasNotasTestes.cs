using Simulador.Empresa.Notas;
using Simulador.Motor;
using Simulador.Sped;
using static Simulador.Testes.Notas.XmlDeTeste;

namespace Simulador.Testes.Notas;

public class RascunhoDasNotasTestes
{
    private const string SemPisCofins = "<PISNT><CST>06</CST></PISNT>", SemCofins = "<COFINSNT><CST>06</CST></COFINSNT>";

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
}
