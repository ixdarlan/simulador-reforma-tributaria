using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Simulador.App.Telas;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Testes;

public sealed partial class TelasTestes
{
    private static readonly TabelasEmbutidas Tabelas = TabelasEmbutidas.Carregar();

    private static SimuladorVM Nova() => new(Tabelas);

    private static string Raiz([CallerFilePath] string aqui = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(aqui)!, "..", ".."));

    public static TheoryData<string> Exemplos => [.. Directory.GetFiles(Path.Combine(Raiz(), "exemplos"), "*.json").Select(Path.GetFileNameWithoutExtension).OfType<string>()];

    [Fact]
    public void Abre_com_um_exemplo_calculado()
    {
        var vm = Nova();
        Assert.True(vm.TemConta);
        Assert.Contains("1.002,78", vm.Frase);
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
        Assert.Equal(ArquivoDeCaso.NaoAbriu, vm.Recado);
        Assert.Equal(antes, vm.ParaSalvar());
    }

    [Fact]
    public void O_icms_sugerido_segue_o_destino()
    {
        var f = Nova().Formulario;
        f.Destino = "BA";
        Assert.Equal("20,50", f.Icms);
        Assert.Equal("padrão do estado", f.OrigemDoIcms);
        Assert.True(f.VerImportado);
    }

    [Fact]
    public void O_icms_digitado_nao_e_trocado_ate_a_pessoa_pedir()
    {
        var f = Nova().Formulario;
        f.Icms = "12";
        f.Destino = "BA";
        Assert.Equal("12", f.Icms);
        Assert.Equal("informado por você", f.OrigemDoIcms);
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
        f.CompradorParaUso = true;
        f.CompradorRevende = false;
        Assert.True(f.CompradorParaUso);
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
        Assert.Equal(esperado, vm.Formulario.ErroValor);
        Assert.Equal("", vm.Formulario.ErroIcms);
        Assert.True(vm.Desatualizado);
        Assert.Contains("1.002,78", vm.Frase);

        vm.Formulario.Valor = "2.000,00";
        vm.Calcular();
        Assert.Equal("", vm.Formulario.ErroValor);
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
        Assert.Equal("Sem CBS e IBS", f.ResumoDaTributacao);
        Assert.False(f.TemAchados);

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
        Assert.Equal("sugestão: o estado pode ter alíquota própria", f.OrigemDoIcms);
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

        Assert.All(new[] { internet, peixe }, vm => Assert.Equal(new Hipoteses(), vm.Hipoteses.Atual));
    }

    [Fact]
    public void Aluguel_de_imovel_nao_pede_ISS_nem_ICMS()
    {
        var vm = Vendendo("aluguel de imóvel");
        var f = vm.Formulario;
        Assert.Equal((true, true, false, false, false), (f.VerImpostoDoServico, f.PagaNenhum, f.VerIss, f.VerIcms, f.VerEstados));
        Assert.Equal(ServicoSemIss.Nenhum, vm.Operacao!.SemIss);
        Assert.Contains("4.969,25", Com("5.000,00").Frase);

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
        Assert.Contains(vm.Avisos, a => a.Contains("a parte do ISS, que este serviço não paga"));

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
        Assert.Equal("Absorvente higiênico · 9619.00.00", outra.Formulario.NomeDoProduto);
        Assert.Equal("Sem CBS e IBS", outra.Formulario.ResumoDaTributacao);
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
        Assert.StartsWith("Livro, jornal e revista são imunes", vm.Frase);
    }

    [Fact]
    public void Trocar_uma_hipotese_muda_a_conta_e_da_para_voltar()
    {
        var vm = Nova();
        var antes = vm.Resultado!.Periodos[^1].PrecoFinal;
        vm.Trocar("A4");
        vm.Calcular();
        Assert.NotEqual(antes, vm.Resultado!.Periodos[^1].PrecoFinal);
        Assert.Contains("29,2%", vm.Observacao);
        Assert.Equal("Hipóteses (1 fora do padrão)", vm.Hipoteses.Rotulo);

        vm.Hipoteses.VoltarAoPadrao();
        vm.Calcular();
        Assert.Equal(antes, vm.Resultado!.Periodos[^1].PrecoFinal);
        Assert.False(vm.TemObservacao);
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
        Assert.Equal("Tabelas de 23/12/2026", SimuladorVM.Rotulo(versao, versao.AddDays(90)));
        Assert.Equal("Tabelas de 23/12/2026: procure versão nova", SimuladorVM.Rotulo(versao, versao.AddDays(91)));
    }

    [Fact]
    public void Toda_linha_das_tabelas_tem_nome_e_fonte()
    {
        var vm = Nova();
        Assert.All(vm.ParametrosDasTabelas, p =>
        {
            Assert.True(char.IsUpper(p.Nome[0]), p.Id);
            Assert.NotEmpty(p.Fontes);
        });
        vm.BuscaNasTabelas = "icms sp";
        Assert.Contains(vm.ParametrosDasTabelas, p => p.Id == "icms.SP.2026");
        Assert.DoesNotContain(vm.ParametrosDasTabelas, p => p.Id == "icms.RJ.2026");
        vm.BuscaNasTabelas = "frete";
        Assert.Equal(["ICMS entre estados, frete aéreo"], vm.ParametrosDasTabelas.Select(p => p.Nome));
    }

    [Theory]
    [InlineData("Claro")]
    [InlineData("Escuro")]
    public void Contraste_dos_temas(string tema)
    {
        var cores = Cor().Matches(File.ReadAllText(Path.Combine(Raiz(), "src", "Simulador.App", "Temas", tema + ".xaml")))
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        foreach (var fundo in new[] { "Fundo", "Painel", "Realce" })
        {
            foreach (var texto in new[] { "Texto", "Apoio", "Erro" })
            {
                Assert.True(Contraste(cores[texto], cores[fundo]) >= 4.5, $"{texto} sobre {fundo}");
            }
        }
        foreach (var fundo in new[] { "Fundo", "Painel" })
        {
            foreach (var marca in new[] { "Borda", "ImpostosDeHoje", "Cbs", "Ibs", "Seletivo" })
            {
                Assert.True(Contraste(cores[marca], cores[fundo]) >= 3, $"{marca} sobre {fundo}");
            }
        }
    }

    [GeneratedRegex("x:Key=\"(\\w+)\" Color=\"#(\\w{6})\"")]
    private static partial Regex Cor();

    private static double Contraste(string a, string b)
    {
        static double Luz(string hex)
        {
            double Canal(int i)
            {
                var v = int.Parse(hex.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
                return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Canal(0) + 0.7152 * Canal(2) + 0.0722 * Canal(4);
        }
        var (x, y) = (Luz(a), Luz(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }
}
