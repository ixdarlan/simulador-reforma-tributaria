using Simulador.App.Telas;
using Simulador.Empresa;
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

    [Fact]
    public void Monofasico_na_revenda_pergunta_atacado_ou_varejo()
    {
        var f = Com("33030010");

        var antes = (f.VerRevenda, f.RevendaEscolhida, f.VerAtividade, f.VerZonaFranca);
        f.RevendaEscolhida = EscolhaDaRevenda.Varejo;
        var venda = f.Montar(new())!;

        Assert.Equal((true, EscolhaDaRevenda.NaoSei, false, false), antes);
        Assert.Equal(TipoDeRevenda.Varejo, venda.Revenda);
        Assert.Null(Comparador.MotivoSemConta(venda, new(), T));
    }

    [Fact]
    public void Bebida_para_empresa_pergunta_o_que_o_comprador_faz()
    {
        var f = Com("22021000");
        f.Papel = PapelDoVendedor.Fabrica;
        f.Comprador = TipoComprador.LucroReal;

        var (verRevenda, verAtividade) = (f.VerRevenda, f.VerAtividade);
        f.AtividadeEscolhida = EscolhaDaAtividade.Varejo;

        Assert.Equal((false, true), (verRevenda, verAtividade));
        Assert.Equal(AtividadeDoComprador.Varejo, f.Montar(new())!.AtividadeDoComprador);

        f.CompradorRevende = false;
        Assert.False(f.VerAtividade);
    }

    [Theory]
    [InlineData(EscolhaDaZonaFranca.Sim, "operacao.zonaFranca", PisCofinsHoje.Zero)]
    [InlineData(EscolhaDaZonaFranca.Nao, null, PisCofinsHoje.Normal)]
    public void CST_05_pergunta_se_a_venda_vai_para_a_Zona_Franca(EscolhaDaZonaFranca resposta, string? marca, PisCofinsHoje modo)
    {
        var f = Com("33030010", "declarado.05", PisCofinsHoje.Zero);
        f.Papel = PapelDoVendedor.Fabrica;

        var via = f.VerZonaFranca;
        f.ZonaFrancaEscolhida = resposta;
        var hoje = f.Montar(new())!.Hoje;

        Assert.True(via);
        Assert.Equal((marca, modo), (hoje.RegraDoPisCofins, hoje.PisCofins));
        Assert.False(f.VerZonaFranca);
    }

    [Fact]
    public void Revenda_de_monofasico_abre_a_pergunta_do_corte_com_zero_marcado()
    {
        const string Pergunta = "Revenda de monofásicos";
        var vm = new SimuladorVM(T);
        var antes = vm.Hipoteses.Escolhas.Any(e => e.Nome == Pergunta);
        var f = Com("33030010");
        f.RevendaEscolhida = EscolhaDaRevenda.Varejo;

        vm.Carregar(new(f.Montar(new())!, new()));
        var marcada = Assert.Single(vm.Hipoteses.Escolhas, e => e.Nome == Pergunta).Atual;
        vm.Hipoteses.ComCorte = true;
        vm.EmDia();

        Assert.False(antes);
        Assert.Equal("Alíquota zero, sem o corte (interpretação)", marcada);
        Assert.True(vm.Resultado!.Hoje.Valor(Tributo.Pis) > 0);
        vm.Hipoteses.Trocar("A41");
        vm.EmDia();
        Assert.Equal(0, vm.Resultado!.Hoje.Valor(Tributo.Pis));
    }

    [Fact]
    public void A_empresa_responde_uma_vez_por_tipo_de_monofasico()
    {
        var vm = new EmpresaVM(T, () => DateTimeOffset.UnixEpoch);
        vm.Nova();
        vm.Vendas.Colar("Nome;Valor;NCM\nPerfume;1.000,00;33030010");
        vm.EmDia();
        var caixa = Assert.Single(vm.Monofasicos);
        var (antes, fora) = (caixa.Resposta, vm.Contas!.Resultado.ForaDaConta.Count);

        caixa.Resposta = RespostaDoPapel.VendoNoVarejo;
        vm.EmDia();

        Assert.Equal(("Perfumaria", RespostaDoPapel.NaoSei, 1), (caixa.Nome, antes, fora));
        Assert.Equal(new("perfumaria", PapelDoVendedor.Revende, TipoDeRevenda.Varejo), Assert.Single(vm.Dados!.PapeisNosMonofasicos!));
        Assert.Empty(vm.Contas!.Resultado.ForaDaConta);
        Assert.Same(caixa, Assert.Single(vm.Monofasicos));
    }

    [Fact]
    public void A_empresa_responde_o_que_o_fornecedor_e_e_a_compra_entra()
    {
        var vm = new EmpresaVM(T, () => DateTimeOffset.UnixEpoch);
        vm.Nova();
        vm.Compras.Colar("Nome;Valor;NCM\nPerfume;600,00;33030010");
        vm.EmDia();
        var caixa = Assert.Single(vm.FornecedoresMonofasicos);
        var (antes, fora) = (caixa.Resposta, vm.Contas!.Resultado.ForaDaConta.Count);

        caixa.Resposta = RespostaDoFornecedor.Revende;
        vm.EmDia();

        Assert.Equal(("Perfumaria", RespostaDoFornecedor.NaoSei, 1), (caixa.Nome, antes, fora));
        Assert.Equal(new("perfumaria", PapelDoVendedor.Revende), Assert.Single(vm.Dados!.PapeisDosFornecedores!));
        Assert.Empty(vm.Contas!.Resultado.ForaDaConta);
        Assert.Same(caixa, Assert.Single(vm.FornecedoresMonofasicos));
    }

    [Fact]
    public void Produto_comum_nao_ganha_pergunta_nova()
    {
        var f = Com("39241000");
        f.Comprador = TipoComprador.LucroReal;

        Assert.Equal((false, false, false), (f.VerRevenda, f.VerAtividade, f.VerZonaFranca));
    }
}
