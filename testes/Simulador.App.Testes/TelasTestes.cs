using System.IO;
using System.Runtime.CompilerServices;
using Simulador.App.Telas;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Testes;

public sealed class TelasTestes
{
    internal static readonly TabelasEmbutidas Tabelas = TabelasEmbutidas.Carregar();

    private static SimuladorVM Nova() => new(Tabelas);

    internal static string Raiz([CallerFilePath] string aqui = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(aqui)!, "..", ".."));

    public static TheoryData<string> Exemplos => [.. Directory.GetFiles(Path.Combine(Raiz(), "exemplos"), "*.json").Select(Path.GetFileNameWithoutExtension).OfType<string>()];

    [Fact]
    public void Abre_com_um_exemplo_calculado()
    {
        var vm = Nova();
        Assert.True(vm.TemConta);
        Assert.Contains("1.002,78", vm.Resposta);
        Assert.Equal(3, vm.Abertos.Count);
    }

    [Theory]
    [MemberData(nameof(Exemplos))]
    public void Cada_exemplo_abre_e_salva_igual(string nome)
    {
        var json = File.ReadAllText(Path.Combine(Raiz(), "exemplos", nome + ".json"));
        var vm = Nova();
        Assert.True(vm.Abrir(json));
        Assert.False(vm.Desatualizado);
        Assert.Equal(ArquivoDeCaso.Escrever(ArquivoDeCaso.Ler(json, Tabelas)!), vm.ParaSalvar());
    }

    [Fact]
    public void Arquivo_estragado_mantem_a_simulacao()
    {
        var vm = Nova();
        var antes = vm.ParaSalvar();
        Assert.False(vm.Abrir("{ isto não é uma simulação"));
        Assert.Equal(antes, vm.ParaSalvar());
    }

    [Fact]
    public void O_icms_sugerido_segue_o_destino()
    {
        var f = Nova().Formulario;
        f.Destino = "BA";
        Assert.Equal("20,50", f.Icms);
        Assert.Equal("20,5% é o ICMS padrão de BA. Troque se o produto tiver outra alíquota.", f.NotaDoIcms);
        Assert.True(f.VerImportado);
    }

    [Fact]
    public void O_icms_digitado_nao_e_trocado_ate_a_pessoa_pedir()
    {
        var f = Nova().Formulario;
        f.Icms = "12";
        f.Destino = "BA";
        Assert.Equal("12", f.Icms);
        Assert.Equal("ICMS informado por você.", f.NotaDoIcms);
        f.VoltarAoPadraoDoEstado();
        Assert.Equal("20,50", f.Icms);
        Assert.False(f.IcmsInformado);
    }

    [Fact]
    public void Servico_mostra_iss_e_esconde_icms()
    {
        var f = Nova().Formulario;
        f.Servico = true;
        Assert.True(f.VerIss);
        Assert.False(f.VerIcms);
        Assert.False(f.Mercadoria);
        Assert.Equal(AnexoSimples.III, f.Anexo);
    }

    [Fact]
    public void Botao_que_se_apaga_nao_muda_a_venda()
    {
        // O WPF avisa os dois botões de um par: o que acendeu e o que apagou.
        var f = Nova().Formulario;
        f.Servico = true;
        f.Mercadoria = false;
        Assert.True(f.Servico);
        f.PagaIcms = true;
        f.PagaIss = false;
        Assert.True(f.PagaIcms);
    }

    [Theory]
    [InlineData("mil", FormularioVM.NaoEntendi)]
    [InlineData("", "Informe um valor maior que zero.")]
    [InlineData("0", "Informe um valor maior que zero.")]
    public void O_erro_aparece_no_campo_e_a_ultima_conta_fica(string valor, string esperado)
    {
        var vm = Nova();
        vm.Formulario.Valor = valor;
        vm.Calcular();
        Assert.Equal(esperado, vm.Formulario.Erros["Valor"]);
        Assert.Equal("", vm.Formulario.Erros["Icms"]);
        Assert.True(vm.Desatualizado);
        Assert.Contains("1.002,78", vm.Resposta);

        vm.Formulario.Valor = "2.000,00";
        vm.Calcular();
        Assert.Equal("", vm.Formulario.Erros["Valor"]);
        Assert.False(vm.Desatualizado);
    }

    [Fact]
    public void Erro_em_campo_escondido_nao_trava_a_conta()
    {
        var vm = Nova();
        vm.Formulario.Icms = "abc";
        vm.Formulario.Vendedor = RegimeVendedor.SimplesNacional;
        vm.Calcular();
        Assert.False(vm.Desatualizado);
        Assert.Contains("não compensa só pelas compras", vm.Empate);
    }

    /// <summary>O WPF perde a leitura de um item que foi trocado por outro igual.</summary>
    [Fact]
    public void Achado_que_continua_na_lista_e_o_mesmo_objeto()
    {
        var f = Nova().Formulario;
        f.TextoDaBusca = "arro";
        var antes = f.Achados;
        f.TextoDaBusca = "arroz";
        var ficaram = f.Achados.Where(antes.Contains).ToList();
        Assert.NotEmpty(ficaram);
        Assert.All(ficaram, p => Assert.Contains(antes, a => ReferenceEquals(a, p)));
    }

    [Fact]
    public void Empate_diz_que_e_pelo_valor_da_nota()
    {
        var vm = Nova();
        vm.Formulario.Vendedor = RegimeVendedor.SimplesNacional;
        vm.Formulario.Receita12Meses = "600.000,00";
        vm.Calcular();
        vm.Periodo = "2031";
        Assert.Contains("passarem de 96,2% da receita, pelo valor da nota e com ICMS de 18% nas compras.", vm.Empate);
        vm.Periodo = "2033";
        Assert.Contains("passarem de 83,9% da receita, pelo valor da nota.", vm.Empate);
    }

    [Fact]
    public void Escolher_um_produto_traz_a_tributacao_e_o_tipo()
    {
        var f = Nova().Formulario;
        f.TextoDaBusca = "arroz";
        f.Produto = f.Achados.First(p => p.Codigo == "100630");
        Assert.Equal("200003", f.Tributacao.Codigo);
        Assert.Equal((100m, "NCM 1006.30"), (f.Tributacao.ReducaoCbs, f.CodigoDoProduto));
        Assert.False(f.MostrarAchados);

        f.TextoDaBusca = "escola";
        f.Produto = f.Achados.First(p => p.Servico);
        Assert.True(f.Servico);
        f.Produto = null;
        Assert.Equal("000001", f.Tributacao.Codigo);
    }

    private static SimuladorVM Vendendo(string servico)
    {
        var vm = Nova();
        vm.Formulario.TextoDaBusca = servico;
        vm.Formulario.Produto = vm.Formulario.Achados.First(p => p.Servico);
        vm.Calcular();
        return vm;
    }

    [Fact]
    public void Frete_troca_para_ICMS_e_deixa_corrigir()
    {
        var vm = Vendendo("frete");
        var f = vm.Formulario;
        Assert.Equal((true, true, true, false), (f.PagaIcms, f.VerIcms, f.VerEstados, f.VerIss));
        Assert.Equal((false, false), (f.VerIpi, f.VerImportado));
        Assert.Equal("Frete entre cidades paga ICMS. Dentro da cidade, ISS.", f.ExplicacaoDoServico);
        Assert.Equal((ServicoSemIss.Icms, 18m), (vm.Operacao!.SemIss, vm.Operacao.Hoje.Icms));

        f.PagaIss = true;
        vm.Calcular();
        Assert.Equal((true, false, false), (f.VerIss, f.VerIcms, f.VerEstados));
        Assert.Equal((null, 5m, 0m), (vm.Operacao!.SemIss, vm.Operacao.Hoje.Iss, vm.Operacao.Hoje.Icms));
    }

    [Theory]
    [InlineData("frete", "SP", "BA", "7,00")]
    [InlineData("frete", "BA", "SP", "12,00")]
    [InlineData("transporte aéreo de cargas", "SP", "BA", "4,00")]
    [InlineData("passagem de ônibus", "BA", "SP", "20,50")]
    [InlineData("internet", "SP", "BA", "20,50")]
    public void O_icms_sugerido_segue_o_servico_e_os_dois_estados(string servico, string origem, string destino, string icms)
    {
        var f = Vendendo(servico).Formulario;
        f.Destino = destino;
        f.Origem = origem;
        Assert.Equal(icms, f.Icms);
        Assert.Equal($"{icms.Replace(",00", "").TrimEnd('0')}% é a sugestão para {destino}. O estado pode ter alíquota própria.", f.NotaDoIcms);
        f.Icms = "15";
        f.Origem = "RJ";
        Assert.Equal("15", f.Icms);
    }

    [Fact]
    public void Trocar_de_mercadoria_para_servico_esquece_o_icms_digitado()
    {
        var f = Nova().Formulario;
        f.Icms = "25";
        f.TextoDaBusca = "frete";
        f.Produto = f.Achados.First(p => p.Servico);
        Assert.Equal(("18,00", false), (f.Icms, f.IcmsInformado));
    }

    [Fact]
    public void Internet_vai_para_o_cumulativo_e_volta()
    {
        var vm = Vendendo("internet");
        Assert.Equal(PisCofinsHoje.Cumulativo, vm.Operacao!.Hoje.PisCofins);
        Assert.Contains(FormularioVM.OpcoesDePisCofins, o => o.Valor == PisCofinsHoje.Cumulativo);
        vm.Formulario.Produto = null;
        Assert.Equal((PisCofinsHoje.Normal, true), (vm.Formulario.PisCofins, vm.Formulario.PagaIss));
    }

    /// <summary>"Trocar", na aba Em aberto: o que é do produto muda no formulário, e não nas hipóteses.</summary>
    [Fact]
    public void Trocar_o_ponto_do_produto_muda_o_formulario()
    {
        var internet = Vendendo("internet");
        Assert.Contains(internet.Abertos, p => p.Codigo == "A32");
        internet.Trocar("A32");
        Assert.Equal((true, PisCofinsHoje.Normal), (internet.Formulario.PagaNenhum, internet.Formulario.PisCofins));
        internet.Trocar("A32");
        Assert.Equal((true, PisCofinsHoje.Cumulativo), (internet.Formulario.PagaIcms, internet.Formulario.PisCofins));

        var peixe = Nova();
        peixe.Formulario.TextoDaBusca = "03047400";
        peixe.Formulario.Produto = peixe.Formulario.Achados[0];
        peixe.Calcular();
        Assert.Contains(peixe.Abertos, p => p.Codigo == "A31");
        peixe.Trocar("A31");
        Assert.Equal("000001", peixe.Formulario.Tributacao.Codigo);
        Assert.Contains(peixe.Formulario.Tributacao, peixe.Formulario.Tributacoes);
        peixe.Trocar("A31");
        Assert.Equal("200003", peixe.Formulario.Tributacao.Codigo);

        var salmao = Nova();
        salmao.Formulario.TextoDaBusca = "03021400";
        salmao.Formulario.Produto = salmao.Formulario.Achados[0];
        salmao.Calcular();
        Assert.Contains(salmao.Abertos, p => p.Codigo == "A33");
        salmao.Trocar("A33");
        Assert.Equal("200036", salmao.Formulario.Tributacao.Codigo);
        salmao.Trocar("A33");
        Assert.Equal("000001", salmao.Formulario.Tributacao.Codigo);

        Assert.All(new[] { internet, peixe, salmao }, vm => Assert.Equal(new Hipoteses(), vm.Hipoteses.Atual));
    }

    [Fact]
    public void Aluguel_de_imovel_nao_pede_ISS_nem_ICMS()
    {
        var vm = Vendendo("aluguel de imóvel");
        var f = vm.Formulario;
        Assert.Equal((true, true, false, false, false), (f.VerImpostoDoServico, f.PagaNenhum, f.VerIss, f.VerIcms, f.VerEstados));
        Assert.Equal(ServicoSemIss.Nenhum, vm.Operacao!.SemIss);
        Assert.Contains("4.969,25", Com("5.000,00").Resposta);

        SimuladorVM Com(string valor)
        {
            f.Valor = valor;
            f.Vendedor = RegimeVendedor.LucroPresumido;
            vm.Calcular();
            return vm;
        }
    }

    [Fact]
    public void Servico_sem_regra_nao_explica_nada()
    {
        var f = Vendendo("advogado").Formulario;
        Assert.Equal((true, true, false), (f.VerImpostoDoServico, f.PagaIss, f.TemExplicacaoDoServico));
        Assert.False(Nova().Formulario.VerImpostoDoServico);
    }

    /// <summary>O DAS já traz o imposto. A escolha volta quando a pessoa sai do Simples, mesmo num arquivo salvo.</summary>
    [Fact]
    public void No_Simples_a_escolha_some_e_volta_com_o_regime()
    {
        var vm = Vendendo("internet");
        vm.Formulario.Vendedor = RegimeVendedor.SimplesNacional;
        vm.Calcular();
        Assert.False(vm.Formulario.VerImpostoDoServico || vm.Formulario.VerIcms || vm.Formulario.VerEstados);
        Assert.Null(vm.Operacao!.SemIss);
        Assert.Contains("a parte do ISS, que este serviço não paga", vm.Complemento);

        var outra = Nova();
        Assert.True(outra.Abrir(vm.ParaSalvar()));
        outra.Formulario.Vendedor = RegimeVendedor.LucroReal;
        Assert.Equal((true, PisCofinsHoje.Cumulativo), (outra.Formulario.PagaIcms, outra.Formulario.PisCofins));
    }

    /// <summary>A 1.0.0 gravava todo serviço com ISS: o arquivo abre como foi salvo, com a explicação ao lado.</summary>
    [Fact]
    public void Frete_salvo_com_ISS_continua_com_ISS()
    {
        var vm = Vendendo("frete");
        vm.Formulario.PagaIss = true;
        vm.Calcular();
        var outra = Nova();
        Assert.True(outra.Abrir(vm.ParaSalvar()));
        Assert.Equal((true, true), (outra.Formulario.PagaIss, outra.Formulario.TemExplicacaoDoServico));
        Assert.Equal(vm.ParaSalvar(), outra.ParaSalvar());
    }

    [Fact]
    public void Absorvente_salvo_volta_como_absorvente()
    {
        var vm = Nova();
        vm.Formulario.TextoDaBusca = "absorvente";
        vm.Formulario.Produto = vm.Formulario.Achados[0];
        vm.Calcular();

        var outra = Nova();
        Assert.True(outra.Abrir(vm.ParaSalvar()));
        Assert.Equal(("Absorvente higiênico", "NCM 9619.00.00"), (outra.Formulario.Produto?.Nome, outra.Formulario.CodigoDoProduto));
        Assert.Equal(100, outra.Formulario.Tributacao.ReducaoCbs);
    }

    /// <summary>O bolo e o pão francês têm o mesmo código: quem muda a regra muda de produto.</summary>
    [Fact]
    public void O_nome_acompanha_a_tributacao_escolhida()
    {
        var vm = Nova();
        var f = vm.Formulario;
        f.Produto = Tabelas.Busca.PorCodigo("19059090", null);
        var resto = f.Produto!.Nome;
        Assert.Equal("000001", f.Tributacao.Codigo);

        f.Tributacao = Tabelas.Classificacao("200003");
        Assert.Equal("Pão francês", f.Produto.Nome);
        vm.Calcular();
        var outra = Nova();
        Assert.True(outra.Abrir(vm.ParaSalvar()));
        Assert.Equal(("Pão francês", "200003"), (outra.Formulario.Produto!.Nome, outra.Formulario.Tributacao.Codigo));

        f.Tributacao = Tabelas.Classificacao("000001");
        Assert.Equal(resto, f.Produto.Nome);
    }

    [Theory]
    [InlineData("livro")]
    [InlineData("jornal")]
    [InlineData("revista")]
    public void Livro_diz_que_e_imune_em_vez_de_calcular(string texto)
    {
        var vm = Nova();
        vm.Formulario.TextoDaBusca = texto;
        vm.Formulario.Produto = vm.Formulario.Achados.First(p => p.Codigo.StartsWith("490", StringComparison.Ordinal));
        vm.Calcular();
        Assert.False(vm.TemConta);
        Assert.StartsWith("Livro, jornal e revista são imunes", vm.Resposta);
    }

    [Fact]
    public void Trocar_uma_hipotese_muda_a_conta_e_da_para_voltar()
    {
        var vm = Nova();
        var antes = vm.Resultado!.Periodos[^1].PrecoFinal;
        vm.Trocar("A4");
        vm.Calcular();
        Assert.NotEqual(antes, vm.Resultado!.Periodos[^1].PrecoFinal);
        Assert.EndsWith("Hipóteses trocadas: alíquota de 2029 a 2033: 29,2%.", vm.Complemento);
        Assert.Equal(1, vm.Hipoteses.Trocadas);

        vm.Hipoteses.VoltarAoPadrao();
        vm.Calcular();
        Assert.Equal(antes, vm.Resultado!.Periodos[^1].PrecoFinal);
        Assert.DoesNotContain("trocadas", vm.Complemento);
    }

    [Fact]
    public void Mudar_o_inicio_da_cobranca_nao_perde_o_periodo_escolhido()
    {
        var vm = Nova();
        vm.Hipoteses.EmJaneiro = true;
        vm.Calcular();
        Assert.Equal("2027", vm.Periodo);
        vm.Hipoteses.EmMarco = true;
        vm.Calcular();
        Assert.Equal("2027-03", vm.Periodo);
    }

    [Theory]
    [InlineData("8,8", "", "Informe a CBS e o IBS, de 0% a 50%.")]
    [InlineData("oito", "17,7", FormularioVM.NaoEntendi)]
    [InlineData("60", "17,7", "Informe a CBS e o IBS, de 0% a 50%.")]
    [InlineData("8,8", "17,7", "")]
    public void A_aliquota_propria_e_conferida(string cbs, string ibs, string erro)
    {
        var vm = Nova();
        vm.Hipoteses.Outra = true;
        vm.Hipoteses.Cbs = cbs;
        vm.Hipoteses.Ibs = ibs;
        vm.Calcular();
        Assert.Equal(erro, vm.Hipoteses.Erro);
        Assert.Equal(erro.Length > 0, vm.Desatualizado);
        Assert.Equal(cbs, vm.Hipoteses.Cbs);
    }

    [Fact]
    public void Rotulo_das_tabelas_avisa_depois_de_90_dias()
    {
        var versao = new DateOnly(2026, 12, 23);
        Assert.Equal("Tabelas de 23/12/2026", TabelasVM.Rotular(versao, versao.AddDays(90)));
        Assert.Equal("Tabelas de 23/12/2026: procure versão nova", TabelasVM.Rotular(versao, versao.AddDays(91)));
    }

    [Fact]
    public void Toda_linha_das_tabelas_tem_nome_e_fonte()
    {
        var vm = new TabelasVM(Tabelas);
        Assert.All(vm.Parametros, p =>
        {
            Assert.True(char.IsUpper(p.Nome[0]), p.Id);
            Assert.NotEmpty(p.Fontes);
        });
        vm.Busca = "icms sp";
        Assert.Contains(vm.Parametros, p => p.Id == "icms.SP.2026");
        Assert.DoesNotContain(vm.Parametros, p => p.Id == "icms.RJ.2026");
        vm.Busca = "frete";
        Assert.Equal(["ICMS entre estados, frete aéreo"], vm.Parametros.Select(p => p.Nome));
    }
}
