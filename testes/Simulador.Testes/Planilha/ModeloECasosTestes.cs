using Simulador.Empresa;
using Simulador.Empresa.Planilha;

namespace Simulador.Testes.Planilha;

public class ModeloECasosTestes
{
    private static IReadOnlyList<LinhaConferida> Conferir(string csv, OndeColar onde = OndeColar.Vendas)
    {
        var linhas = TextoEmLinhas.Ler(csv.Replace(';', '\t'));
        return Conferidor.Conferir(linhas, Palpite.De(linhas, onde), onde);
    }

    [Theory]
    [InlineData(OndeColar.Vendas)]
    [InlineData(OndeColar.Compras)]
    [InlineData(OndeColar.Estoque)]
    [InlineData(OndeColar.Bens)]
    [InlineData(OndeColar.Contratos)]
    [InlineData(OndeColar.Cadastros)]
    public void O_modelo_entra_inteiro_sem_pergunta_nem_aviso(OndeColar onde)
    {
        var modelo = ModeloDePlanilha.Texto(onde);

        var linhas = Conferir(modelo, onde);

        Assert.Equal(modelo.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length - 1, linhas.Count);
        Assert.All(linhas, l => Assert.Equal((SituacaoDaLinha.Certa, ""), (l.Situacao, string.Join(' ', l.Problemas))));
    }

    [Theory]
    [InlineData("12.500", 12_500)]
    [InlineData("12.500,00", 12_500)]
    [InlineData("12.5", 12.5)]
    public void Ponto_de_milhar_nao_vira_virgula(string escrito, double valor)
    {
        var c = Conferir($"Produto;NCM;Valor\nArroz;1006.30.21;{escrito}");

        Assert.Equal((decimal)valor, c[0].Linha!.Valor);
    }

    [Theory]
    [InlineData("Bebidas Total", OndeColar.Vendas)]
    [InlineData("Folha de alumínio", OndeColar.Compras)]
    [InlineData("Folha A4", OndeColar.Compras)]
    [InlineData("Material de limpeza das lojas", OndeColar.Compras)]
    public void Nome_parecido_com_total_ou_folha_continua_produto(string nome, OndeColar onde)
    {
        var c = Conferir($"Produto;NCM;Valor\n{nome};7607.11.90;100,00", onde);

        Assert.Equal(SituacaoDaLinha.Certa, c[0].Situacao);
    }

    [Theory]
    [InlineData("Folha")]
    [InlineData("Folha de pagamento")]
    [InlineData("Folha salarial")]
    [InlineData("DAS")]
    [InlineData("DAS de novembro")]
    [InlineData("Guia do DAS")]
    public void Folha_e_DAS_de_verdade_continuam_fora_das_compras(string nome)
    {
        var c = Conferir($"Produto;NCM;Valor\n{nome};;100,00", OndeColar.Compras);

        Assert.Equal(SituacaoDaLinha.Fora, c[0].Situacao);
    }

    [Theory]
    [InlineData("CST", "500", SituacaoDaLinha.Aviso)]
    [InlineData("CSOSN", "500", SituacaoDaLinha.SubstituicaoTributaria)]
    [InlineData("CST", "012", SituacaoDaLinha.SubstituicaoTributaria)]
    [InlineData("CST", "13", SituacaoDaLinha.SubstituicaoTributaria)]
    [InlineData("CST", "052", SituacaoDaLinha.SubstituicaoTributaria)]
    [InlineData("CST", "72", SituacaoDaLinha.SubstituicaoTributaria)]
    [InlineData("CST", "074", SituacaoDaLinha.SubstituicaoTributaria)]
    [InlineData("CST", "090", SituacaoDaLinha.Aviso)]
    [InlineData("CST", "61", SituacaoDaLinha.Combustivel)]
    [InlineData("CST", "2", SituacaoDaLinha.Combustivel)]
    [InlineData("CST", "102", SituacaoDaLinha.Certa)]
    public void O_CST_decide_o_que_entra(string titulo, string cst, SituacaoDaLinha situacao)
    {
        var c = Conferir($"Produto;NCM;Valor;{titulo}\nCopo;3924.10.00;100,00;{cst}");

        Assert.Equal(situacao, c[0].Situacao);
    }

    [Fact]
    public void Combustivel_com_origem_na_frente_e_reconhecido_pelo_NCM()
    {
        var (linhas, avisos) = Colagem.Ler("Produto\tNCM\tValor\tCST\nDiesel\t2710.19.21\t900,00\t061");

        Assert.Empty(linhas);
        Assert.Equal(["Ficou de fora o combustível com ICMS cobrado uma vez só, R$ 900,00. O programa ainda não faz essa conta."], avisos);
    }

    [Fact]
    public void Despesa_com_aliquota_zero_nao_fala_de_substituicao()
    {
        var c = Conferir("Produto;NCM;Valor;ICMS\nAluguel;;100,00;0", OndeColar.Compras);

        Assert.Equal(SituacaoDaLinha.Certa, c[0].Situacao);
    }
}
