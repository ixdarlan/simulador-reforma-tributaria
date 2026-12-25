using System.Globalization;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.Testes;

/// <summary>Serviço que hoje não paga ISS: frete entre cidades e internet pagam ICMS; aluguel, nenhum dos dois.</summary>
public class ServicosSemIssTestes
{
    private static readonly Operacao[] OsTres = [Casos.Frete(), Casos.Internet(), Casos.Aluguel()];

    private static Apuracao Hoje(Operacao op) => CalculoHoje.Calcular(op, new(), Casos.Tabelas);

    private static LinhaDeMemoria Linha(Apuracao a, string id) => a.Memoria.Single(l => l.Id == id);

    // icms, pis, cofins, líquido
    private static void ConferirHoje(Operacao op, params decimal[] esperado)
    {
        var a = Hoje(op);
        Assert.Equal((IEnumerable<decimal>)esperado, [a.Valor(Tributo.Icms), a.Valor(Tributo.Pis), a.Valor(Tributo.Cofins), a.PrecoLiquido]);
        Assert.Equal(op.Valor, a.PrecoFinal);
        Assert.Equal(a.PrecoFinal, a.PrecoLiquido + a.Tributos.Values.Sum());
    }

    // cbs, ibs estado, ibs município, icms, final
    private static void Conferir(Operacao op, string periodo, params decimal[] esperado)
    {
        var a = CalculoReforma.Calcular(Hoje(op).PrecoLiquido, op, Casos.Periodo(periodo), new(), Casos.Tabelas);
        Assert.Equal((IEnumerable<decimal>)esperado,
            [a.Valor(Tributo.Cbs), a.Valor(Tributo.IbsEstado), a.Valor(Tributo.IbsMunicipio), a.Valor(Tributo.Icms), a.PrecoFinal]);
        Assert.Equal(a.PrecoFinal, a.PrecoLiquido + a.Tributos.Values.Sum());
    }

    [Fact]
    public void Frete_entre_cidades_paga_ICMS()
    {
        ConferirHoje(Casos.Frete(), 120, 14.52m, 66.88m, 798.60m);
        Conferir(Casos.Frete(), "2027-03", 83.05m, 0.40m, 0.40m, 120.33m, 1002.78m);
        Conferir(Casos.Frete(), "2029", 73.55m, 12.66m, 2.28m, 107.41m, 994.50m);
        Conferir(Casos.Frete(), "2033", 73.55m, 126.58m, 22.76m, 0, 1021.49m);
    }

    [Fact]
    public void Internet_paga_ICMS_e_e_cumulativa()
    {
        ConferirHoje(Casos.Internet(), 90, 2.66m, 12.30m, 395.04m);
        Conferir(Casos.Internet(), "2027-03", 41.08m, 0.20m, 0.20m, 95.82m, 532.34m);
        Conferir(Casos.Internet(), "2033", 36.38m, 62.61m, 11.26m, 0, 505.29m);
    }

    [Fact]
    public void Aluguel_de_imovel_nao_paga_ISS()
    {
        ConferirHoje(Casos.Aluguel(), 0, 32.50m, 150, 4817.50m);
        Conferir(Casos.Aluguel(), "2027-03", 150.31m, 0.72m, 0.72m, 0, 4969.25m);
        Conferir(Casos.Aluguel(), "2029", 133.11m, 22.91m, 4.12m, 0, 4977.64m);
        Conferir(Casos.Aluguel(), "2033", 133.11m, 229.07m, 41.19m, 0, 5220.87m);
    }

    [Fact]
    public void Servico_sem_ISS_tem_zero_no_ISS_e_nenhuma_linha_dele()
    {
        foreach (var op in OsTres)
        {
            var r = Comparador.Comparar(op, new(), Casos.Tabelas);
            Assert.All(r.Periodos.Append(r.Hoje), a =>
            {
                Assert.False(a.Tributos.ContainsKey(Tributo.Iss));
                Assert.DoesNotContain(a.Memoria, l => l.Id == "iss" || l.Titulo.EndsWith("do ISS", StringComparison.Ordinal));
            });
            Assert.DoesNotContain(TabelaDoResultado.Montar(r).Linhas, l => l.Titulo == "ISS");
        }
    }

    [Fact]
    public void Base_do_PIS_e_da_Cofins_so_tira_o_ICMS()
    {
        var frete = Linha(Hoje(Casos.Frete()), "basePisCofins");
        Assert.Equal(("1.000,00 − 120,00", 880m, Situacao.Oficial), (Textos.Conta(frete), frete.Valor, frete.Situacao));
        var aluguel = Linha(Hoje(Casos.Aluguel()), "basePisCofins");
        Assert.Equal(("5.000,00", 5000m, Situacao.Oficial), (Textos.Conta(aluguel), aluguel.Valor, aluguel.Situacao));
    }

    [Fact]
    public void Nenhum_dos_dois_aparece_na_memoria_com_a_lei()
    {
        var r = Comparador.Comparar(Casos.Aluguel(), new(), Casos.Tabelas);
        foreach (var a in new[] { r.Hoje, r.Periodos.Single(p => p.Periodo == "2027-03") })
        {
            var linha = Linha(a, "semImposto");
            Assert.Equal(("ISS e ICMS", "este serviço não paga nenhum dos dois", 0m, Situacao.Oficial), (linha.Titulo, Textos.Conta(linha), linha.Valor, linha.Situacao));
            Assert.Contains(linha.Fontes, f => f.Norma.StartsWith("LC 116", StringComparison.Ordinal));
            Assert.Equal(Situacao.Oficial, a.Situacao);
        }
        Assert.DoesNotContain(r.Periodos[^1].Memoria, l => l.Id == "semImposto");
    }

    /// <summary>A lei só assina a linha quando a pessoa deixou o que a tabela sugere.</summary>
    [Theory]
    [InlineData("105011210", ServicoSemIss.Icms, Situacao.Informado, "LC 87/1996")]
    [InlineData("105011210", ServicoSemIss.Nenhum, Situacao.Informado, "Informado por você")]
    [InlineData("110022000", ServicoSemIss.Icms, Situacao.Informado, "LC 87/1996")]
    [InlineData("117022200", ServicoSemIss.Icms, Situacao.EmDisputa, "STJ, Súmula 334")]
    [InlineData("117022200", ServicoSemIss.Nenhum, Situacao.EmDisputa, "STJ, Súmula 334")]
    [InlineData("117021000", ServicoSemIss.Icms, Situacao.Informado, "LC 87/1996")] // a rede que liga os provedores: a súmula não trata dela
    [InlineData(null, ServicoSemIss.Nenhum, Situacao.Informado, "Informado por você")]
    public void Situacao_do_imposto_de_hoje(string? produto, ServicoSemIss paga, Situacao situacao, string norma)
    {
        var a = Hoje(Casos.Servico() with { Produto = produto, SemIss = paga, Hoje = new() { Icms = 18 } });
        var linha = Linha(a, paga == ServicoSemIss.Icms ? "icms" : "semImposto");
        Assert.Equal(situacao, linha.Situacao);
        Assert.Contains(linha.Fontes, f => f.Norma.StartsWith(norma, StringComparison.Ordinal));
    }

    [Fact]
    public void Servico_nao_paga_IPI_nem_que_o_arquivo_traga()
    {
        var op = Casos.Frete() with { Papel = PapelDoVendedor.Fabrica, Hoje = new() { Icms = 12, Ipi = 10 } };
        var r = Comparador.Comparar(op, new(), Casos.Tabelas);
        Assert.Equal((0m, 1000m), (r.Hoje.Valor(Tributo.Ipi), r.Hoje.PrecoFinal));
        Assert.DoesNotContain(r.Avisos, a => a.Codigo == "ipi");
    }

    // O crédito de hoje, o de março de 2027 e o de 2033.
    private static void Creditos(Operacao op, params decimal[] esperado)
    {
        var r = Comparador.Comparar(op with { Comprador = TipoComprador.LucroReal, CompradorRevende = true }, new(), Casos.Tabelas);
        Assert.Equal((IEnumerable<decimal>)esperado, new[] { "hoje", "2027-03", "2033" }.Select(p => r.Custos.Single(c => c.Periodo == p).Creditos));
    }

    [Fact]
    public void Frete_usado_como_insumo_da_credito_de_ICMS_PIS_e_Cofins() => Creditos(Casos.Frete(), 201.40m, 204.18m, 222.89m);

    [Fact]
    public void Internet_nao_da_credito_de_ICMS() => Creditos(Casos.Internet(), 37.92m, 41.48m, 110.25m);

    [Fact]
    public void Aluguel_da_credito_de_PIS_e_Cofins() => Creditos(Casos.Aluguel(), 462.50m, 151.75m, 403.37m);

    private static bool Avisa(Operacao op, string codigo) => Comparador.Comparar(op, new(), Casos.Tabelas).Avisos.Any(a => a.Codigo == codigo);

    [Fact]
    public void Frete_para_outro_estado_avisa_que_o_DIFAL_fica_de_fora()
    {
        Assert.True(Avisa(Casos.Frete() with { Destino = "BA" }, "servico-entre-estados"));
        Assert.False(Avisa(Casos.Frete(), "servico-entre-estados"));
        Assert.False(Avisa(Casos.Servico() with { Destino = "BA" }, "servico-entre-estados"));
        Assert.False(Avisa(Casos.ParaBahia(), "servico-entre-estados"));
    }

    [Fact]
    public void No_Simples_avisa_que_o_DAS_traz_o_ISS()
    {
        var op = Casos.DoSimples(AnexoSimples.III, 600_000, 0);
        Assert.True(Avisa(op with { Produto = "105011210" }, "simples-sem-iss"));
        Assert.False(Avisa(op, "simples-sem-iss"));
        Assert.False(Avisa(Casos.Frete(), "simples-sem-iss"));
    }

    [Fact]
    public void Descricao_da_venda_diz_os_estados_quando_ha_ICMS()
    {
        Assert.EndsWith(", de SP para BA", Textos.DescreverVenda(Casos.Frete() with { Destino = "BA" }));
        Assert.EndsWith(", para consumidor final", Textos.DescreverVenda(Casos.Servico() with { Destino = "BA" }));
    }
}

/// <summary>O que a tabela servicos.json diz de cada serviço.</summary>
public class RegrasDosServicosTestes
{
    [Theory]
    [InlineData("105011210", ServicoSemIss.Icms)] // frete por estrada
    [InlineData("105022110", ServicoSemIss.Icms)] // cabotagem
    [InlineData("105031100", ServicoSemIss.Icms)] // carga aérea
    [InlineData("105041100", ServicoSemIss.Icms)] // frete multimodal
    [InlineData("104021110", ServicoSemIss.Icms)] // ônibus entre cidades
    [InlineData("104022110", ServicoSemIss.Icms)] // balsa
    [InlineData("104029000", ServicoSemIss.Icms)] // outro transporte entre cidades
    [InlineData("117013100", ServicoSemIss.Icms)] // celular
    [InlineData("117022200", ServicoSemIss.Icms)] // internet
    [InlineData("117021000", ServicoSemIss.Icms)] // a rede que liga os provedores
    [InlineData("117029000", ServicoSemIss.Icms)] // telefonia pela internet
    [InlineData("117062200", ServicoSemIss.Icms)] // TV por assinatura
    [InlineData("104023100", ServicoSemIss.Nenhum)] // passagem aérea
    [InlineData("110022000", ServicoSemIss.Nenhum)] // aluguel de sala
    [InlineData("111011100", ServicoSemIss.Nenhum)] // aluguel de carro
    [InlineData("111021000", ServicoSemIss.Nenhum)] // aluguel de televisão
    [InlineData("105023210", null)] // navio para o exterior
    [InlineData("105051000", null)] // caminhão com motorista
    [InlineData("1040111", null)] // ônibus da cidade
    [InlineData("104031200", null)] // ônibus internacional
    [InlineData("110011100", null)] // imobiliária
    [InlineData("111032200", null)] // licença de programa
    [InlineData("117033200", null)] // filme por streaming
    [InlineData("117062100", null)] // TV aberta e por assinatura no mesmo código
    [InlineData("122011100", null)] // escola
    [InlineData(null, null)]
    public void O_que_cada_servico_paga_hoje(string? nbs, ServicoSemIss? esperado) => Assert.Equal(esperado, Casos.Tabelas.RegraDoServico(nbs)?.SemIss);

    [Theory]
    [InlineData("105011210", false, false)]
    [InlineData("104021110", true, false)]
    [InlineData("104023100", true, false)]
    [InlineData("117013100", true, true)]
    [InlineData("117022200", true, true)]
    [InlineData("117062300", true, true)]
    [InlineData("110021000", false, false)]
    [InlineData("111021000", false, false)]
    public void Cumulativo_e_telecomunicacao(string nbs, bool cumulativo, bool telecomunicacao)
    {
        var regra = Casos.Tabelas.RegraDoServico(nbs)!;
        Assert.Equal((cumulativo, telecomunicacao), (regra.Cumulativo, regra.Telecomunicacao));
    }

    /// <summary>Para a Receita, telecomunicação é cumulativa, e a conexão à internet não é (SC Cosit 2/2021).</summary>
    [Theory]
    [InlineData("117022200", ServicoSemIss.Icms, PisCofinsHoje.Normal, PisCofinsHoje.Cumulativo)]
    [InlineData("117022200", ServicoSemIss.Nenhum, PisCofinsHoje.Cumulativo, PisCofinsHoje.Normal)]
    [InlineData("117022200", null, PisCofinsHoje.Cumulativo, PisCofinsHoje.Normal)]
    [InlineData("117022200", ServicoSemIss.Nenhum, PisCofinsHoje.Zero, PisCofinsHoje.Zero)] // escolha da pessoa
    [InlineData("104021110", null, PisCofinsHoje.Cumulativo, PisCofinsHoje.Cumulativo)] // ônibus: é cumulativo também com ISS
    [InlineData("105011210", ServicoSemIss.Icms, PisCofinsHoje.Normal, PisCofinsHoje.Normal)]
    public void PIS_e_Cofins_da_telecomunicacao_acompanham_o_ICMS(string nbs, ServicoSemIss? imposto, PisCofinsHoje atual, PisCofinsHoje esperado) =>
        Assert.Equal(esperado, Casos.Tabelas.RegraDoServico(nbs)!.PisCofins(imposto, atual));

    [Theory]
    [InlineData("105011210", "SP", "SP", "18", "0")]
    [InlineData("105011210", "SP", "BA", "7", "0")]
    [InlineData("105011210", "BA", "RJ", "12", "0")]
    [InlineData("105031100", "SP", "BA", "4", "0")] // carga aérea
    [InlineData("105031100", "RJ", "RJ", "20", "2")]
    [InlineData("104021110", "RJ", "SP", "20", "2")] // passageiro: vale o estado onde a viagem começa
    [InlineData("117022200", "SP", "RJ", "20", "2")] // comunicação: vale o estado de quem usa
    [InlineData(null, "SP", "BA", "20.5", "0")]
    public void Icms_sugerido(string? nbs, string origem, string destino, string icms, string fcp)
    {
        static decimal D(string texto) => decimal.Parse(texto, CultureInfo.InvariantCulture);
        var sugerido = Casos.Tabelas.IcmsDoServico(nbs, origem, destino);
        Assert.Equal((D(icms), D(fcp)), (sugerido.Icms, sugerido.Fcp));
    }

    [Theory]
    [InlineData(RegimeVendedor.LucroReal)]
    [InlineData(RegimeVendedor.LucroPresumido)]
    public void Cumulativo_vale_nos_dois_regimes(RegimeVendedor regime)
    {
        var (pis, cofins) = (Casos.Tabelas.Pis(regime, PisCofinsHoje.Cumulativo), Casos.Tabelas.Cofins(regime, PisCofinsHoje.Cumulativo));
        Assert.Equal((0.65m, 3m, Situacao.Oficial), (pis.Valor, cofins.Valor, cofins.Situacao));
        Assert.Contains(cofins.Fontes, f => f.Norma.StartsWith("Lei 10.833/2003, art", StringComparison.Ordinal));
    }
}

/// <summary>A busca não pode mostrar um grupo que esconde duas regras.</summary>
public class BuscaDeServicosTestes
{
    private static readonly BuscaDeProdutos Busca = Casos.Tabelas.Busca;

    [Fact]
    public void Cada_servico_da_busca_tem_uma_regra_so()
    {
        var folhas = Casos.Tabelas.Nbs.Keys.Where(c => c.Length == 9).ToList();
        var grupos = Casos.Tabelas.Nbs.Keys.Where(c => c.Length is >= 4 and < 9 && Busca.Buscar(c, 1).Any(p => p.Codigo == c)).ToList();
        Assert.Contains("10501", grupos);
        Assert.All(grupos, g => Assert.Single(folhas.Where(f => f.StartsWith(g, StringComparison.Ordinal)).Prepend(g).Select(Casos.Tabelas.RegraDoServico).Distinct()));
    }

    [Theory]
    [InlineData("frete", ServicoSemIss.Icms)]
    [InlineData("internet", ServicoSemIss.Icms)]
    [InlineData("telefonia", ServicoSemIss.Icms)]
    [InlineData("tv por assinatura", ServicoSemIss.Icms)]
    [InlineData("passagem", ServicoSemIss.Icms)]
    [InlineData("passagem de ônibus", ServicoSemIss.Icms)]
    [InlineData("passagem aérea", ServicoSemIss.Nenhum)]
    [InlineData("aluguel de imóvel", ServicoSemIss.Nenhum)]
    [InlineData("aluguel de carro", ServicoSemIss.Nenhum)]
    [InlineData("advogado", null)]
    public void Nome_do_dia_a_dia_acha_o_servico_certo(string texto, ServicoSemIss? esperado)
    {
        var achado = Busca.Buscar(texto).First(p => p.Servico);
        Assert.Equal(esperado, Casos.Tabelas.RegraDoServico(achado.Codigo)?.SemIss);
    }

    [Fact]
    public void Todo_codigo_da_tabela_de_servicos_existe() => Assert.All(
        new[] { "10501", "10502", "105023", "10503", "10504", "104021", "104022", "104023", "104029", "11701", "117021", "117022", "117029", "1170622", "1170623", "1170624", "11002", "11101", "11102" },
        c => Assert.Contains(Casos.Tabelas.Nbs.Keys, n => n.StartsWith(c, StringComparison.Ordinal)));
}
