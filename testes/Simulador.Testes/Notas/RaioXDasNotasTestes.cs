using System.Globalization;
using Simulador.Empresa.Notas;
using Simulador.Parametros;
using static Simulador.Testes.Notas.XmlDeTeste;

namespace Simulador.Testes.Notas;

public class RaioXDasNotasTestes
{
    private const string Panela = "73239300", Arroz = "10063021", Sabonete = "34011190";

    private static readonly TabelasEmbutidas Tabelas = TabelasEmbutidas.Carregar();

    private static string Numerada(int n) => Chave[..^4] + n.ToString("0000", CultureInfo.InvariantCulture);

    private static NotaFiscal Ler(int n, string? reforma = null, string ncm = Panela, string emitente = Matriz, string? destinatario = Cliente,
        string? situacao = "100", int ambiente = 1, string data = "2026-12-26") =>
        LeitorDaNfe.Ler(Arquivo(Nota(Item(ncm: ncm, outros: reforma ?? IbsCbs()), chave: Numerada(n), emitente: emitente, destinatario: destinatario,
            situacao: situacao, ambiente: ambiente, data: data)
            .Replace("<nNF>123</nNF>", $"<nNF>{n}</nNF>", StringComparison.Ordinal)));

    private static RaioXDasNotas Conferir(IReadOnlySet<string>? canceladas = null, params NotaFiscal[] notas) =>
        RaioXDasNotas.Conferir(NotasDoMes.Separar(notas, canceladas ?? new HashSet<string>()), Tabelas);

    private static RaioXDasNotas Conferir(params NotaFiscal[] notas) => Conferir(null, notas);

    [Fact]
    public void So_as_notas_com_divergencia_sao_listadas()
    {
        // Arrange
        var certa = Ler(1);
        var errada = Ler(2, IbsCbs(valorCbs: 9));

        // Act
        var r = Conferir(certa, errada);

        // Assert
        var nota = Assert.Single(r.ComPontos);
        Assert.Equal("Venda. Nota 2, série 1, de 26/12/2026", nota.Titulo);
        Assert.Same(errada, nota.Nota);
        Assert.StartsWith("Difere, item 1. Valor da CBS.", Assert.Single(nota.Frases));
        Assert.Equal("2 notas conferidas. 1 com pontos para olhar.", r.Resumo);
    }

    [Fact]
    public void Nota_repetida_denegada_cancelada_e_de_teste_ficam_fora()
    {
        // Arrange
        var errada = IbsCbs(valorCbs: 9);
        var cancelada = LeitorDaNfe.LerArquivo(Arquivo(Cancelamento(Numerada(3)))).Cancelada!;

        // Act
        var r = Conferir(new HashSet<string> { cancelada },
            Ler(1, errada), Ler(1, errada), Ler(2, errada, situacao: "302"), Ler(3, errada), Ler(4, errada, ambiente: 2));

        // Assert
        Assert.Equal(1, r.Conferidas);
        Assert.Single(r.ComPontos);
    }

    [Fact]
    public void Nota_de_antes_da_obrigacao_e_contada_e_nao_listada()
    {
        // Arrange
        var antiga = Ler(1, reforma: "", data: "2026-07-01");

        // Act
        var r = Conferir(antiga, Ler(2));

        // Assert
        Assert.Empty(r.ComPontos);
        Assert.Equal("2 notas conferidas. Nenhuma divergência. 1 nota sem os campos da reforma, de antes da data em que passam a valer.", r.Resumo);
    }

    [Fact]
    public void O_que_difere_vem_antes_do_que_so_pede_conferencia_e_a_venda_antes_da_compra()
    {
        // Arrange
        var confira = Ler(1, ncm: Arroz);
        var compra = Ler(2, IbsCbs(valorCbs: 9), emitente: Fornecedor, destinatario: Matriz);
        var venda = Ler(3, ncm: Sabonete);
        var outra = Ler(4);

        // Act
        var r = Conferir(confira, compra, venda, outra);

        // Assert
        Assert.Equal(["Venda. Nota 3", "Compra. Nota 2", "Venda. Nota 1"], r.ComPontos.Select(n => n.Titulo[..n.Titulo.IndexOf(',')]));
    }

    [Fact]
    public void Nota_com_muitos_pontos_mostra_os_primeiros_e_manda_abrir()
    {
        // Arrange: oito itens, cada um com um valor errado diferente.
        var itens = string.Concat(Enumerable.Range(1, 8).Select(n => Item(n, outros: IbsCbs(valorCbs: 9 + n))));
        var nota = LeitorDaNfe.Ler(Arquivo(Nota(itens)));

        // Act
        var frases = Assert.Single(Conferir(nota).ComPontos).Frases;

        // Assert
        Assert.Equal(6, frases.Count);
        Assert.Equal("E mais 3 pontos: abra a nota.", frases[^1]);
    }

    [Fact]
    public void Nota_de_planilha_nao_tem_o_que_conferir()
    {
        // Arrange
        var planilha = Ler(1, reforma: "") with { DePlanilha = true, Identidade = null, Emitente = null, Destinatario = null };

        // Act
        var r = Conferir(planilha);

        // Assert
        Assert.Equal((0, "Não há XML de nota para conferir."), (r.Conferidas, r.Resumo));
    }
}
