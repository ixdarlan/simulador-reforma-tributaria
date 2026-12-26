using Simulador.Empresa;
using Simulador.Empresa.Planilha;

namespace Simulador.Testes.Planilha;

public class ConferidorTestes
{
    private static readonly string Loja = Xlsx.Linha(1, "Relatório de vendas") + Xlsx.Linha(3, "Código", "Descrição", "NCM", "Qtd", "Valor unitário", "Valor total", "ICMS")
        + Xlsx.Linha(4, 101, "Arroz branco 5 kg", 10063021, 100, 5, 500, 0.18m) + Xlsx.Linha(5, 102, "Panela 20 cm", "7323.93.00", 20, 40, 800, 0.18m)
        + Xlsx.Linha(6, null, "Subtotal", null, null, null, 1300) + Xlsx.Linha(7, 103, "Bolo caseiro", "1905.90", 3, 30, 90, 0.12m)
        + Xlsx.Linha(8, 104, "Devolução", "7323.93.00", -5, 40, -200, 0.18m) + Xlsx.Linha(9, null, null, null, null, null, 1390);

    private static IReadOnlyList<LinhaDaPlanilha> Linhas(string linhas) => ArquivoDePlanilha.Abrir(new Xlsx().Aba(linhas).Gravar()).Ler(0).Linhas;

    private static IReadOnlyList<LinhaConferida> Conferir(string linhas, OndeColar onde = OndeColar.Vendas, EscolhasDaPlanilha? escolhas = null)
    {
        var lidas = Linhas(linhas);
        return Conferidor.Conferir(lidas, Palpite.De(lidas, onde), onde, escolhas);
    }

    [Fact]
    public void Planilha_de_loja_entra_certa_sem_mexer_em_nada()
    {
        var c = Conferir(Loja);
        Assert.Equal("4 Certa, 5 Certa, 6 Total, 7 Aviso, 8 Problema, 9 Total", string.Join(", ", c.Select(l => $"{l.Numero} {l.Situacao}")));
        Assert.Equal(1390, c.Where(l => l.Entra).Sum(l => l.Linha!.Valor));
        Assert.Equal(("10063021", 18m), (c[0].Linha!.Codigo, c[0].Linha!.Aliquota));
        Assert.Equal(["não entendi o código \"1905.90\". O NCM tem 8 números, e a NBS, 9."], c[3].Problemas);
        Assert.Equal(["o valor é negativo: o programa não desconta devolução."], c[4].Problemas);
        // O total que a pessoa quiser incluir está pronto, e a linha com problema, não.
        Assert.Equal(1300, c[2].Linha!.Valor);
        Assert.Null(c[4].Linha);
    }

    [Fact]
    public void So_o_unitario_e_uma_duvida()
    {
        var linhas = Linhas(Xlsx.Linha(1, "Produto", "Qtd", "Valor unitário") + Xlsx.Linha(2, "Arroz", 3, 5));
        var palpite = Palpite.De(linhas, OndeColar.Vendas);
        Assert.Equal("\"Valor unitário\" parece o valor de uma unidade.", palpite.Duvida);
        Assert.Equal(palpite.Duvida + " Copie também a coluna do valor total.", palpite.Impede);
    }

    [Fact]
    public void A_pessoa_diz_onde_esta_o_titulo()
    {
        var linhas = Linhas(Xlsx.Linha(1, "Vendas") + Xlsx.Linha(2, "Produto", "Valor") + Xlsx.Linha(3, "Arroz", 10));
        // "Vendas" sozinho na primeira linha é o nome do relatório.
        Assert.Equal(1, Palpite.De(linhas, OndeColar.Vendas).Titulo);
        Assert.Equal(-1, Palpite.Com(linhas, -1, OndeColar.Vendas).Titulo);
        Assert.Equal(2, Palpite.Com(linhas, 2, OndeColar.Vendas).Titulo);
    }

    [Fact]
    public void Fracao_e_o_que_a_pessoa_disser()
    {
        var linhas = Xlsx.Linha(1, "Produto", "Valor", "ICMS") + Xlsx.Linha(2, "Arroz", 10, 0.18m) + "<row r=\"3\"><c t=\"inlineStr\"><is><t>Sal</t></is></c><c><v>5</v></c><c s=\"1\"><v>0.12</v></c></row>";
        Assert.Equal([18m, 12m], Conferir(linhas).Select(l => l.Linha!.Aliquota!.Value));
        Assert.Equal([0.18m, 12m], Conferir(linhas, escolhas: new(Fracao: false)).Select(l => l.Linha!.Aliquota!.Value));
    }

    [Fact]
    public void Compras_do_tipo_que_a_pessoa_disser()
    {
        var linhas = Xlsx.Linha(1, "Produto", "Valor") + Xlsx.Linha(2, "Farinha", 10) + Xlsx.Linha(3, "Energia", 5) + Xlsx.Linha(4, "Salários", 7);
        IEnumerable<bool> Despesas(TipoDasCompras tipo) => Conferir(linhas, OndeColar.Compras, new(Compras: tipo)).Where(l => l.Entra).Select(l => l.Linha!.Despesa);
        Assert.Equal([false, true], Despesas(TipoDasCompras.PeloNome));
        Assert.Equal([false, false], Despesas(TipoDasCompras.Mercadorias));
        Assert.Equal([true, true], Despesas(TipoDasCompras.Despesas));
        Assert.Equal(SituacaoDaLinha.Fora, Conferir(linhas, OndeColar.Compras)[2].Situacao);
    }

    [Fact]
    public void Linha_escondida_fica_a_vista_e_de_fora()
    {
        var linhas = Xlsx.Linha(1, "Produto", "Valor") + Xlsx.Linha(2, "Arroz", 10) + Xlsx.Linha(3, "Sal", 5).Replace("<row ", "<row hidden=\"1\" ") + Xlsx.Linha(4, "Total", 10);
        Assert.Equal([SituacaoDaLinha.Certa, SituacaoDaLinha.Oculta, SituacaoDaLinha.Total], Conferir(linhas).Select(l => l.Situacao));
        Assert.Equal([SituacaoDaLinha.Certa, SituacaoDaLinha.Certa, SituacaoDaLinha.Total], Conferir(linhas, escolhas: new(ComOcultas: true)).Select(l => l.Situacao));
    }

    [Theory]
    [InlineData("<c r=\"B2\"><f>A1</f></c>", "a fórmula não tem resultado guardado. Abra no Excel e salve.")]
    [InlineData("<c r=\"B2\" t=\"e\"><v>#N/A</v></c>", "a célula do valor tem um erro do Excel, #N/A.")]
    [InlineData("", "está sem valor.")]
    public void Celula_sem_numero_diz_por_que(string celula, string esperado) =>
        Assert.Equal([esperado], Conferir(Xlsx.Linha(1, "Produto", "Valor") + $"<row r=\"2\"><c r=\"A2\" t=\"inlineStr\"><is><t>Arroz</t></is></c>{celula}</row>" + Xlsx.Linha(3, "Sal", 5))[0].Problemas);

    [Fact]
    public void Repetidos_somam_so_quando_sao_o_mesmo()
    {
        LinhaColada[] linhas = [new("Arroz", "10063021", 10, 18), new("ARROZ", "10063021", 5, 18), new("Arroz", "10063021", 7, 12), new("Sal", null, 1, null), new("Arroz", "10063021", 999_999_990, 18), new("Sal", null, 2, null) { Despesa = true }];
        Assert.Equal([15m, 7m, 1m, 999_999_990m, 2m], Conferidor.Somar(linhas).Select(l => l.Valor));
    }

    [Fact]
    public void Cadastro_mostra_o_codigo_como_esta()
    {
        var c = Conferir(Xlsx.Linha(1, "Produto", "NCM") + Xlsx.Linha(2, "Arroz", 10063021) + Xlsx.Linha(3, "Bolo", "1905.90") + Xlsx.Linha(4, "Sal") + Xlsx.Linha(5, "Total"), OndeColar.Cadastros);
        Assert.Equal([SituacaoDaLinha.Certa, SituacaoDaLinha.Aviso, SituacaoDaLinha.Certa, SituacaoDaLinha.Total], c.Select(l => l.Situacao));
        Assert.Equal(["10063021", "1905.90", null], c.Take(3).Select(l => l.Linha!.Codigo));
    }
}
