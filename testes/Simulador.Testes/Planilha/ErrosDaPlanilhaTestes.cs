using Simulador.Empresa;
using Simulador.Empresa.Planilha;

namespace Simulador.Testes.Planilha;

/// <summary>O que já entrou calado e mudou a conta: devolução, total sem rótulo, falta de código, substituição tributária e fração.</summary>
public class ErrosDaPlanilhaTestes
{
    private const string SemNome = "está sem nome nem código. Confira se não é um total.";
    private const string SemCodigo = "sem código: entra com a tributação integral.";
    private const string AliquotaZero = "alíquota zero. Se for substituição tributária, o programa não calcula.";
    private const string St = "o programa ainda não faz a conta da substituição tributária.";
    private const string Csosn500 = "li 500 como CST: origem 5, tributação normal. Se for CSOSN, é substituição tributária: desmarque.";

    // Célula a célula: duas barras seguidas são uma célula vazia.
    private static string Tabular(string texto) => string.Join('\n', texto.Split('\n').Select(l => string.Join('\t', l.Split('|').Select(c => c.Trim()))));

    private static IReadOnlyList<LinhaConferida> Conferir(string texto, OndeColar onde = OndeColar.Vendas, EscolhasDaPlanilha? escolhas = null)
    {
        var linhas = TextoEmLinhas.Ler(Tabular(texto));
        return Conferidor.Conferir(linhas, Palpite.De(linhas, onde), onde, escolhas);
    }

    private static decimal Entram(IEnumerable<LinhaConferida> linhas) => linhas.Where(l => l.Entra).Sum(l => l.Linha!.Valor);

    private static IReadOnlyList<string> Avisos(string texto, OndeColar onde = OndeColar.Vendas) => Colagem.Ler(Tabular(texto), onde).Problemas;

    [Theory]
    [InlineData("")]
    [InlineData("Total Bebidas")]
    public void A_devolucao_fecha_o_total_e_o_que_nao_foi_descontado_e_dito(string rotulo)
    {
        var texto = $"Produto | Valor\nArroz | 1.000,00\nPanela | 500,00\nDevolução | -200,00\n{rotulo} | 1.300,00";

        var c = Conferir(texto);

        Assert.Equal([SituacaoDaLinha.Certa, SituacaoDaLinha.Certa, SituacaoDaLinha.Problema, SituacaoDaLinha.Total], c.Select(l => l.Situacao));
        Assert.Equal(1500, Entram(c));
        Assert.Equal(["o valor é negativo, e o programa não desconta."], c[2].Problemas);
        Assert.Contains("R$ 200,00 em linhas negativas, como devolução ou desconto, não foram descontados.", Avisos(texto));
    }

    [Theory]
    [InlineData(1800, false)]
    [InlineData(1500, false)]
    [InlineData(1800, true)]
    [InlineData(1500, true)]
    public void O_total_fecha_com_ou_sem_a_linha_escondida(int total, bool comOcultas)
    {
        var xlsx = new Xlsx().Aba(Xlsx.Linha(1, "Produto", "Valor") + Xlsx.Linha(2, "Arroz", 1000) + Xlsx.Linha(3, "Panela", 500)
            + Xlsx.Linha(4, "Feijão", 300).Replace("<row ", "<row hidden=\"1\" ") + Xlsx.Linha(5, null, total)).Gravar();
        var linhas = ArquivoDePlanilha.Abrir(xlsx).Ler(0).Linhas;

        var c = Conferidor.Conferir(linhas, Palpite.De(linhas, OndeColar.Vendas), OndeColar.Vendas, new(ComOcultas: comOcultas));

        Assert.Equal(SituacaoDaLinha.Total, c[^1].Situacao);
        Assert.Equal(comOcultas ? 1800 : 1500, Entram(c));
    }

    [Fact]
    public void Desde_o_ultimo_subtotal_a_devolucao_tambem_fecha()
    {
        var c = Conferir("Produto | Valor\nArroz | 1.000,00\nSubtotal | 1.000,00\nPanela | 500,00\nDevolução | -200,00\n | 300,00");

        Assert.Equal(SituacaoDaLinha.Total, c[^1].Situacao);
        Assert.Equal(1500, Entram(c));
    }

    // O Subtotal do Excel escreve o grupo antes: "Bebidas Total", sem código.
    [Fact]
    public void Nome_terminado_em_total_sem_codigo_que_fecha_o_bloco_e_total()
    {
        var c = Conferir("Produto | Valor\nCerveja | 60,00\nSuco | 40,00\nBebidas Total | 100,00\nPanela | 30,00\nUtensílios Total | 30,00\nTotal Geral | 130,00");

        Assert.Equal([false, false, true, false, true, true], c.Select(l => l.Situacao == SituacaoDaLinha.Total));
        Assert.Equal(130, Entram(c));
    }

    [Theory]
    // Não fecha a soma do bloco: é um produto.
    [InlineData("Produto | Valor\nArroz | 10,00\nFeijão | 20,00\nCreme dental Total | 12,00")]
    // Fecha a soma, mas tem NCM: é um produto.
    [InlineData("Produto | NCM | Valor\nArroz | | 10,00\nFeijão | | 20,00\nCreme dental Total | 3306.10.00 | 30,00")]
    // O bloco é o que vem depois do último subtotal, e não a lista inteira.
    [InlineData("Produto | Valor\nArroz | 10,00\nSubtotal | 10,00\nFeijão | 20,00\nCreme dental Total | 30,00")]
    public void Produto_com_total_no_fim_do_nome_continua_produto(string texto)
    {
        var c = Conferir(texto);

        Assert.True(c[^1].Entra);
    }

    [Theory]
    [InlineData(OndeColar.Vendas)]
    [InlineData(OndeColar.Estoque)]
    public void Linha_sem_nome_nem_codigo_que_nao_fecha_soma_nunca_e_certa(OndeColar onde)
    {
        var c = Conferir("Item | Custo\nArroz | 100,00\n | 70,00", onde);

        Assert.Equal(SituacaoDaLinha.Aviso, c[1].Situacao);
        Assert.Contains(SemNome, c[1].Problemas);
    }

    [Fact]
    public void Total_no_nome_de_um_produto_com_codigo_continua_produto()
    {
        var c = Conferir("Produto | NCM | Valor\nArroz | 1006.30.21 | 100,00\nTotal Flex, óleo de motor | 2710.19.32 | 100,00");

        Assert.Equal([SituacaoDaLinha.Certa, SituacaoDaLinha.Certa], c.Select(l => l.Situacao));
    }

    [Theory]
    [InlineData(OndeColar.Vendas, true)]
    [InlineData(OndeColar.Compras, true)]
    [InlineData(OndeColar.Contratos, false)]
    [InlineData(OndeColar.Estoque, false)]
    [InlineData(OndeColar.Bens, false)]
    public void Celula_de_codigo_vazia_e_dita_so_em_vendas_e_compras(OndeColar onde, bool diz)
    {
        var c = Conferir("Produto | NCM | Valor\nArroz | | 10.000,00", onde);

        Assert.Equal(diz ? [SemCodigo] : Array.Empty<string>(), c[0].Problemas);
        Assert.Equal((true, 10_000m), (c[0].Entra, c[0].Linha!.Valor));
    }

    [Fact]
    public void Despesa_sem_codigo_nao_e_avisada()
    {
        var c = Conferir("Conta | NCM | Valor\nEnergia | | 10,00", OndeColar.Compras);

        Assert.Equal(SituacaoDaLinha.Certa, c[0].Situacao);
    }

    [Theory]
    [InlineData(OndeColar.Vendas, true)]
    [InlineData(OndeColar.Compras, true)]
    [InlineData(OndeColar.Contratos, false)]
    [InlineData(OndeColar.Bens, false)]
    public void Sem_coluna_de_codigo_ha_um_aviso_so(OndeColar onde, bool diz)
    {
        const string texto = "Produto | Valor\nArroz | 10,00\nPanela | 20,00\nCopo | 30,00";

        var avisos = Avisos(texto, onde);

        Assert.Equal(diz ? [Colagem.SemColunaDeCodigo] : Array.Empty<string>(), avisos);
        Assert.All(Conferir(texto, onde), l => Assert.Equal(SituacaoDaLinha.Certa, l.Situacao));
    }

    [Theory]
    [InlineData("CST", true)]
    [InlineData("CST ICMS", true)]
    [InlineData("CSOSN", true)]
    [InlineData("CST/CSOSN", true)]
    [InlineData("CST PIS", false)]
    [InlineData("CST Cofins", false)]
    [InlineData("CST IPI", false)]
    public void So_o_CST_do_ICMS_e_reconhecido(string titulo, bool reconhece)
    {
        var linhas = TextoEmLinhas.Ler(Tabular($"Produto | Valor | {titulo}\nArroz | 10,00 | 060"));

        var palpite = Palpite.De(linhas, OndeColar.Compras);

        Assert.Equal(reconhece, palpite.Colunas.TryGetValue(Campo.Cst, out var coluna) && coluna == 2);
        Assert.False(palpite.Colunas.ContainsKey(Campo.Aliquota));
        Assert.False(Palpite.De(linhas, OndeColar.Estoque).Colunas.ContainsKey(Campo.Cst));
    }

    [Theory]
    [InlineData("10", true)]
    [InlineData("30", true)]
    [InlineData("60", true)]
    [InlineData("70", true)]
    [InlineData("010", true)]
    [InlineData("030", true)]
    [InlineData("060", true)]
    [InlineData("070", true)]
    [InlineData("160", true)]
    [InlineData("210", true)]
    [InlineData("260", true)]
    [InlineData("201", true)]
    [InlineData("202", true)]
    [InlineData("203", true)]
    [InlineData("500", false)]
    [InlineData("060 - ICMS cobrado antes", true)]
    [InlineData("00", false)]
    [InlineData("000", false)]
    [InlineData("040", false)]
    [InlineData("041", false)]
    [InlineData("101", false)]
    [InlineData("102", false)]
    [InlineData("300", false)]
    [InlineData("900", false)]
    [InlineData("", false)]
    public void Substituicao_tributaria_fica_de_fora_e_da_para_marcar(string cst, bool st)
    {
        var c = Conferir($"Produto | NCM | Valor | CST\nArroz | 1006.30.21 | 100,00 | {cst}");

        Assert.Equal(st ? SituacaoDaLinha.SubstituicaoTributaria : cst == "500" ? SituacaoDaLinha.Aviso : SituacaoDaLinha.Certa, c[0].Situacao);
        Assert.Equal((!st, 100m), (c[0].Entra, c[0].Linha!.Valor));
        Assert.Equal(st ? [St] : cst == "500" ? [Csosn500] : Array.Empty<string>(), c[0].Problemas);
    }

    [Fact]
    public void O_que_ficou_de_fora_por_substituicao_e_somado_no_aviso()
    {
        var (linhas, avisos) = Colagem.Ler(Tabular("Produto | NCM | Valor | CSOSN\nArroz | 1006.30.21 | 100,00 | 500\nCopo | 3924.10.00 | 200,00 | 201\nSal | 2501.00.20 | 5,00 | 102"), OndeColar.Compras);

        Assert.Equal(["Sal"], linhas.Select(l => l.Nome));
        Assert.Equal(["Ficou de fora o que tem substituição tributária, R$ 300,00. O programa ainda não faz essa conta."], avisos);
    }

    [Theory]
    [InlineData(OndeColar.Vendas, "", "0", true)]
    [InlineData(OndeColar.Compras, "", "0%", true)]
    [InlineData(OndeColar.Vendas, "00", "0", false)]
    [InlineData(OndeColar.Vendas, "040", "0", false)]
    [InlineData(OndeColar.Vendas, "41", "0", false)]
    [InlineData(OndeColar.Vendas, "102", "0", false)]
    [InlineData(OndeColar.Vendas, "103", "0", false)]
    [InlineData(OndeColar.Vendas, "300", "0", false)]
    [InlineData(OndeColar.Vendas, "400", "0", false)]
    [InlineData(OndeColar.Vendas, "", "18", false)]
    [InlineData(OndeColar.Vendas, "", "", false)]
    [InlineData(OndeColar.Bens, "", "0", false)]
    [InlineData(OndeColar.Contratos, "", "0", false)]
    public void Aliquota_zero_sem_CST_e_avisada_e_entra(OndeColar onde, string cst, string aliquota, bool diz)
    {
        var c = Conferir($"Produto | NCM | Valor | CST | ICMS\nArroz | 1006.30.21 | 100,00 | {cst} | {aliquota}", onde);

        Assert.Equal(diz ? [AliquotaZero] : Array.Empty<string>(), c[0].Problemas);
        Assert.True(c[0].Entra);
    }

    [Fact]
    public void No_estoque_a_aliquota_zero_nao_muda()
    {
        var c = Conferir("Item | Custo | PIS\nArroz | 100,00 | 0\nPanela | 10,00 | 0,65", OndeColar.Estoque);

        Assert.All(c, l => Assert.Equal(SituacaoDaLinha.Certa, l.Situacao));
        Assert.Equal([0m, 0.65m], c.Select(l => l.Linha!.Aliquota!.Value));
    }

    [Fact]
    public void Substituicao_e_o_que_nao_da_credito_contam_no_total()
    {
        var c = Conferir("Produto | NCM | Valor | CST\nArroz | 1006.30.21 | 100,00 | 060\nSalários | | 50,00 |\nSal | 2501.00.20 | 10,00 | 000\n | | 160,00 |", OndeColar.Compras);

        Assert.Equal([SituacaoDaLinha.SubstituicaoTributaria, SituacaoDaLinha.Fora, SituacaoDaLinha.Certa, SituacaoDaLinha.Total], c.Select(l => l.Situacao));
    }

    [Fact]
    public void Fracao_no_meio_de_outras_aliquotas_nao_e_usada()
    {
        const string texto = "Produto | NCM | Valor | ICMS\nA | 1006.30.21 | 10,00 | 0,18\nB | 1006.30.21 | 10,00 | 0,07\nC | 1006.30.21 | 10,00 | 12\nD | 1006.30.21 | 10,00 | 0,18%";

        var c = Conferir(texto);

        Assert.Equal(["não sei se 0,18 é 18% ou 0,18%: ficou a alíquota do estado."], c[0].Problemas);
        Assert.Equal(["não sei se 0,07 é 7% ou 0,07%: ficou a alíquota do estado."], c[1].Problemas);
        Assert.Equal([SituacaoDaLinha.Aviso, SituacaoDaLinha.Aviso, SituacaoDaLinha.Certa, SituacaoDaLinha.Certa], c.Select(l => l.Situacao));
        Assert.Equal([null, null, 12m, 0.18m], c.Select(l => l.Linha!.Aliquota));
    }

    [Theory]
    [InlineData(false, "0,18", "12")]
    [InlineData(true, "18", null)]
    public void A_escolha_da_pessoa_sobre_a_fracao_prevalece(bool fracao, string primeira, string? segunda)
    {
        var c = Conferir("Produto | Valor | ICMS\nA | 10,00 | 0,18\nB | 10,00 | 12", escolhas: new(Fracao: fracao));

        Assert.Equal([decimal.Parse(primeira.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture), segunda is null ? null : 12m], c.Select(l => l.Linha!.Aliquota));
        Assert.DoesNotContain(c.SelectMany(l => l.Problemas), p => p.StartsWith("não sei se", StringComparison.Ordinal));
    }
}
