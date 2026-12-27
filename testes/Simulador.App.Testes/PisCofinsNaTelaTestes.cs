using Simulador.App.Telas;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.App.Testes;

/// <summary>A lista de PIS e Cofins: a regra do produto, o que veio da EFD e a escolha da pessoa.</summary>
public sealed class PisCofinsNaTelaTestes
{
    private static readonly TabelasEmbutidas T = TabelasEmbutidas.Carregar();

    private static FormularioVM Com(string ncm, string? marca = null, PisCofinsHoje modo = PisCofinsHoje.Normal)
    {
        var f = new FormularioVM(T);
        var venda = f.Montar(new())! with { Produto = ncm, Vendedor = RegimeVendedor.LucroReal };
        f.Carregar(venda with { Hoje = venda.Hoje with { PisCofins = modo, RegraDoPisCofins = marca } });
        return f;
    }

    private static string? Marca(FormularioVM f) => f.Montar(new())!.Hoje.RegraDoPisCofins;

    [Fact]
    public void Sem_escolha_vale_a_regra_e_o_arquivo_nao_muda()
    {
        var f = Com("10063021");

        Assert.Equal(EscolhaDoPisCofins.PelaRegra, f.PisCofinsEscolhido);
        Assert.Null(Marca(f));
        Assert.Contains("Lei 10.925", f.EscolhasDoPisCofins[0].Detalhe);
    }

    [Fact]
    public void Qualquer_outra_opcao_grava_que_foi_a_pessoa()
    {
        var f = Com("10063021");

        f.PisCofinsEscolhido = EscolhaDoPisCofins.Normal;

        Assert.Equal(("manual", EscolhaDoPisCofins.Normal), (Marca(f), f.PisCofinsEscolhido));
    }

    [Fact]
    public void Codigo_coberto_em_parte_oferece_confirmar()
    {
        var f = Com("04069090");

        f.PisCofinsEscolhido = EscolhaDoPisCofins.DaLei;

        Assert.Equal("queijosComCorte", Marca(f));
        Assert.Null(Comparador.MotivoSemConta(f.Montar(new())!, new(), T));
    }

    [Fact]
    public void O_que_veio_da_EFD_continua_ate_a_pessoa_mudar()
    {
        var f = Com("48181000", "operacao.07", PisCofinsHoje.Zero);
        Assert.Equal(("operacao.07", EscolhaDoPisCofins.ComoNaEfd), (Marca(f), f.PisCofinsEscolhido));

        f.PisCofinsEscolhido = EscolhaDoPisCofins.Zero;
        Assert.Equal("manual", Marca(f));
        f.PisCofinsEscolhido = EscolhaDoPisCofins.ComoNaEfd;

        Assert.Equal("operacao.07", Marca(f));
    }

    [Fact]
    public void Outro_produto_apaga_o_que_a_EFD_declarou()
    {
        var f = Com("48181000", "declarado", PisCofinsHoje.Zero);

        f.Produto = new BuscaDeProdutos(T).PorCodigo("39241000", null);

        Assert.Null(Marca(f));
        Assert.Equal(EscolhaDoPisCofins.PelaRegra, f.PisCofinsEscolhido);
    }

    [Fact]
    public void A_marca_deduzida_de_empresa_antiga_nao_e_gravada()
    {
        var f = Com("48181000", "declarado.antigo", PisCofinsHoje.Zero);

        Assert.Equal(EscolhaDoPisCofins.ComoNaEfd, f.PisCofinsEscolhido);
        Assert.Null(Marca(f));
    }
}
