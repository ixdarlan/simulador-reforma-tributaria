using Simulador.Empresa;

namespace Simulador.Testes;

public class ColagemTestes
{
    private static readonly LinhaColada Potes = new("Potes", "39241000", 18_000m, 18m);

    [Theory]
    [InlineData("Produto\tNCM\tValor\tICMS\nPotes\t39241000\t18.000,00\t18%")]
    [InlineData("Valor da venda;Código;Alíquota;Descrição\r\nR$ 18.000,00;3924.10.00;18;Potes\r\n")]
    [InlineData("Potes\t3924.10.00\t18.000,00\t18")]
    [InlineData("18;18000;Potes;39241000")]
    [InlineData("\n\nR$\u00a018.000,00\t18,00%\t39241000\tPotes\n\n")]
    public void Le_em_qualquer_ordem(string texto)
    {
        var (linhas, problemas) = Colagem.Ler(texto);
        Assert.Equal(Potes, Assert.Single(linhas));
        Assert.Empty(problemas);
    }

    [Fact]
    public void Linha_vazia_no_meio_nao_atrapalha()
    {
        var (linhas, problemas) = Colagem.Ler("Potes\t18000\n\n\t\nCopos\t10500,5");
        Assert.Equal([new("Potes", null, 18_000m, null), new("Copos", null, 10_500.50m, null)], linhas);
        Assert.Empty(problemas);
    }

    [Fact]
    public void Devolve_o_zero_que_o_Excel_apagou_e_conta()
    {
        var (linhas, problemas) = Colagem.Ler("Produto\tNCM\tValor\nCenoura\t7129090\t500");
        Assert.Equal("07129090", Assert.Single(linhas).Codigo);
        Assert.Equal("Linha 2: li o código 7129090 como 07129090. O Excel apaga o zero da frente.", Assert.Single(problemas));
    }

    [Fact]
    public void Um_numero_sozinho_de_sete_casas_e_o_valor() =>
        Assert.Equal([new("Vendas", null, 1_250_000m, null)], Colagem.Ler("Vendas\t1250000").Linhas);

    [Fact]
    public void O_que_nao_da_para_ler_fica_de_fora_com_o_numero_da_linha()
    {
        var (linhas, problemas) = Colagem.Ler("Nome;Valor;NCM;ICMS\nA;10;;\nB;mil;;\nC;;;\nD;-5;;\nE;7;123;99\nTotal;17;;\nF;0;;");
        Assert.Equal(["A", "E"], linhas.Select(l => l.Nome));
        Assert.Equal((null, null), (linhas[1].Codigo, linhas[1].Aliquota));
        Assert.Equal(
        [
            "Linha 3: não entendi o valor \"mil\".",
            "Linha 4: está sem valor.",
            "Linha 5: o valor precisa ser maior que zero.",
            "Linha 6: não usei a alíquota \"99\".",
            "Linha 6: não entendi o código \"123\". O NCM tem 8 números, e a NBS, 9.",
            "Linha 7: é o total, e ficou de fora.",
            "Linha 8: o valor precisa ser maior que zero.",
        ], problemas);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \n\t\n")]
    public void Nada_colado_nada_lido(string texto)
    {
        var (linhas, problemas) = Colagem.Ler(texto);
        Assert.Empty(linhas);
        Assert.Empty(problemas);
    }

    [Theory]
    [InlineData("Potes\nCopos")]
    [InlineData("Produto\tNCM\nPotes\t39241000")]
    public void Sem_coluna_de_valor_explica(string texto)
    {
        var (linhas, problemas) = Colagem.Ler(texto);
        Assert.Empty(linhas);
        Assert.StartsWith("Não achei a coluna do valor.", Assert.Single(problemas), StringComparison.Ordinal);
    }
}
