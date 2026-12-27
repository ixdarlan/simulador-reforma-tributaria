using Simulador.Empresa.Notas;
using static Simulador.Testes.Notas.XmlDeTeste;

namespace Simulador.Testes.Notas;

public class NotasDoMesTestes
{
    private static NotaFiscal Ler(string xml) => LeitorDaNfe.Ler(Arquivo(xml));

    private static string Numerada(int n) => Chave[..^4] + n.ToString("0000", System.Globalization.CultureInfo.InvariantCulture);

    private static NotaFiscal Venda(int n = 1, string? destinatario = null, string emitente = Matriz, string data = "2026-12-26", string? situacao = "100") =>
        Ler(Nota(Item(), chave: Numerada(n), emitente: emitente, destinatario: destinatario, data: data, situacao: situacao));

    private static NotasSeparadas Separar(params NotaFiscal[] notas) => NotasDoMes.Separar(notas, new HashSet<string>());

    [Fact]
    public void Nota_repetida_conta_uma_vez()
    {
        var s = Separar(Venda(1), Venda(1), Venda(2));

        Assert.Equal((2, 1), (s.Vendas.Count, s.Repetidas));
    }

    [Fact]
    public void Nota_cancelada_pelo_evento_fica_fora()
    {
        // Arrange
        var cancelada = LeitorDaNfe.LerArquivo(Arquivo(Cancelamento(Numerada(1)))).Cancelada;

        // Act
        var s = NotasDoMes.Separar([Venda(1), Venda(2)], new HashSet<string> { cancelada! });

        // Assert
        Assert.Equal((1, 1), (s.Vendas.Count, s.Canceladas));
    }

    [Theory]
    [InlineData("110110", "135")]
    [InlineData("110111", "573")]
    public void Outro_evento_ou_cancelamento_recusado_nao_cancela(string tipo, string situacao) =>
        Assert.Null(LeitorDaNfe.LerArquivo(Arquivo(Cancelamento(tipo: tipo, situacao: situacao))).Cancelada);

    [Fact]
    public void Nota_recusada_ou_de_teste_fica_fora()
    {
        var s = Separar(Venda(1, situacao: "302"), Ler(Nota(Item(), chave: Numerada(2), ambiente: 2)), Venda(3), Venda(4, situacao: null));

        // Sem o protocolo entra: muito programa grava a nota sem ele.
        Assert.Equal((2, 2), (s.Vendas.Count, s.Outras.Count));
        Assert.Equal(1, s.SemProtocolo);
    }

    [Fact]
    public void A_empresa_e_quem_aparece_em_todas_e_as_compras_ficam_a_parte()
    {
        // Arrange: duas vendas, uma delas pela filial, e duas compras do mesmo fornecedor.
        var compra1 = Ler(Nota(Item(), chave: Numerada(3), emitente: Fornecedor, destinatario: Matriz, consumidorFinal: 0, indicadorDoDestinatario: 1));
        var compra2 = Ler(Nota(Item(), chave: Numerada(4), emitente: Fornecedor, destinatario: Matriz, consumidorFinal: 0, indicadorDoDestinatario: 1));

        // Act
        var s = Separar(compra1, compra2, Venda(1, destinatario: Cliente), Venda(2, emitente: Filial), Venda(5, emitente: Cliente, destinatario: Fornecedor));

        // Assert
        Assert.Equal((2, 2, 0), (s.Vendas.Count, s.Compras.Count, s.Devolucoes.Count));
        Assert.Contains("não é da empresa", Assert.Single(s.Outras).Motivo);
    }

    private static NotaFiscal Compra(int n, string data = "2026-12-26") =>
        Ler(Nota(Item(), chave: Numerada(n), emitente: Fornecedor, destinatario: Matriz, data: data, consumidorFinal: 0, indicadorDoDestinatario: 1));

    /// <summary>Achado do QA: o fornecedor virava a empresa.</summary>
    [Fact]
    public void Com_a_empresa_aberta_a_compra_sozinha_e_compra()
    {
        var s = NotasDoMes.Separar([Compra(1), Compra(2)], new HashSet<string>(), LeitorDaNfe.ResumoDaEmpresa(Matriz));

        Assert.Equal((0, 2, false), (s.Vendas.Count, s.Compras.Count, s.EmDuvida));
    }

    [Fact]
    public void Sem_como_saber_de_quem_e_a_pasta_fica_a_duvida_e_a_resposta_vale()
    {
        // Act
        var semResposta = Separar(Compra(1), Compra(2));
        var recebeu = NotasDoMes.Separar([Compra(1), Compra(2)], new HashSet<string>(), recebeu: true);

        // Assert
        Assert.Equal((2, 0, true), (semResposta.Vendas.Count, semResposta.Compras.Count, semResposta.EmDuvida));
        Assert.Equal((0, 2, true), (recebeu.Vendas.Count, recebeu.Compras.Count, recebeu.EmDuvida));
    }

    /// <summary>Achado do QA: com as compras de um fornecedor lidas primeiro, a pasta das vendas apagava as compras.</summary>
    [Fact]
    public void Enquanto_o_lado_for_duvida_as_notas_novas_nao_recomecam_a_importacao()
    {
        // Arrange: o programa chutou que a empresa é o fornecedor, que não aparece nas vendas.
        var antes = Separar(Compra(1), Compra(2));
        var semDuvida = Separar(Venda(1), Venda(2));
        NotaFiscal[] vendas = [Venda(5)], deOutra = [Venda(6, emitente: Cliente)];

        // Act e Assert
        Assert.False(NotasDoMes.DeOutraEmpresa(antes, vendas));
        Assert.True(NotasDoMes.DeOutraEmpresa(semDuvida, deOutra));
        Assert.False(NotasDoMes.DeOutraEmpresa(semDuvida, [Compra(3)]));
        Assert.False(NotasDoMes.DeOutraEmpresa(null, vendas));
    }

    [Fact]
    public void Venda_a_consumidor_tira_a_duvida() =>
        Assert.False(Separar(Venda(1, destinatario: Cliente), Venda(2)).EmDuvida);

    /// <summary>Achado do QA: a nota de outra empresa, de outro mês, dividia as vendas por dois.</summary>
    [Fact]
    public void Os_meses_vem_das_vendas_e_nao_de_nota_que_ficou_fora()
    {
        var deFora = Ler(Nota(Item(), chave: Numerada(3), emitente: Cliente, destinatario: Fornecedor, data: "2026-10-01"));

        var s = Separar(Venda(1), Venda(2), deFora, Compra(4, "2026-11-30"));

        Assert.Equal([new DateOnly(2026, 12, 1)], s.Meses);
    }

    [Fact]
    public void Devolucao_de_venda_vem_da_propria_entrada_ou_da_nota_do_cliente()
    {
        // Arrange
        var propria = Ler(Nota(Item(cfop: "1202"), chave: Numerada(2), tipo: 0, finalidade: 4));
        var doCliente = Ler(Nota(Item(cfop: "5202"), chave: Numerada(3), emitente: Cliente, destinatario: Matriz, finalidade: 4));
        var aoFornecedor = Ler(Nota(Item(cfop: "5202"), chave: Numerada(4), destinatario: Fornecedor, finalidade: 4));

        // Act
        var s = Separar(Venda(1, destinatario: Cliente), propria, doCliente, aoFornecedor);

        // Assert
        Assert.Equal((1, 2, 1), (s.Vendas.Count, s.Devolucoes.Count, s.DevolucoesDeCompra.Count));
        Assert.Empty(s.Outras);
    }

    [Fact]
    public void Meses_diferentes_na_pasta_sao_ditos()
    {
        var s = Separar(Venda(1, data: "2026-11-30"), Venda(2), Venda(3));

        Assert.Equal([new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 1)], s.Meses);
    }

    [Fact]
    public void Nota_de_planilha_separa_pela_direcao_do_CFOP()
    {
        // Arrange: a planilha não diz quem emitiu.
        NotaFiscal DaPlanilha(string cfop, bool entrada, int finalidade = 1) =>
            Ler(Nota(Item(cfop: cfop), situacao: null)) with { DePlanilha = true, Identidade = null, Emitente = null, Destinatario = null, Entrada = entrada, Finalidade = finalidade };

        // Act
        var s = Separar(DaPlanilha("5102", false), DaPlanilha("1102", true), DaPlanilha("1202", true, 4), DaPlanilha("5202", false, 4));

        // Assert
        Assert.Equal((1, 1, 1, 1), (s.Vendas.Count, s.Compras.Count, s.Devolucoes.Count, s.DevolucoesDeCompra.Count));
        Assert.Equal(0, s.SemProtocolo);
    }

    [Fact]
    public void Diz_de_que_CNPJ_e_a_empresa_sem_guardar_o_numero()
    {
        var s = Separar(Venda(1), Venda(2, emitente: Filial));

        Assert.Equal(LeitorDaNfe.ResumoDaEmpresa("12.345.678/0009-99"), s.Empresa);
        Assert.DoesNotContain("12345678", s.Empresa);
    }

    [Fact]
    public void Nota_sem_identidade_nunca_e_repetida()
    {
        var sem = Venda(1) with { Identidade = null };

        Assert.Equal(2, Separar(sem, sem).Vendas.Count);
    }
}
