using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Testes;

/// <summary>A mesma empresa nos quatro regimes, com o mesmo preço. Os números da loja de exemplo são os do desenho.</summary>
public class RegimesDaEmpresaTestes
{
    private static readonly Simulador.Parametros.TabelasEmbutidas T = Casos.Tabelas;
    private static readonly DadosDoSimples AnexoI = new(AnexoSimples.I, 1_200_000, 100_000);

    private static DadosDaEmpresa Exemplo() =>
        ArquivoDaEmpresa.Ler(File.ReadAllText(Path.Combine(Repositorio.Raiz, "exemplos", "empresa", "loja.json")), T)!.Empresa;

    private static DadosDaEmpresa SemEstoque() => Exemplo() with { Estoque = 0, Inventario = [], SimplesParaComparar = AnexoI };

    private static RegimesNoPeriodo No(RegimesComparados r, string periodo) => r.Periodos.Single(p => p.Periodo == periodo);

    private static Veredito Contra(RegimesComparados r, string periodo, RegimeComparado outro) =>
        No(r, periodo).Comparacoes.Single(c => c.Simples == RegimeComparado.SimplesDentro && c.Outro == outro).Veredito;

    private static RegimesComparados Comparar(DadosDaEmpresa e, Hipoteses? h = null) => RegimesDaEmpresa.Comparar(e, h ?? new(), T);

    private static ValorDoRegime De(RegimesComparados r, string periodo, RegimeComparado regime) => r.Periodos.Single(p => p.Periodo == periodo).Valores[regime];

    [Fact]
    public void Sem_o_Anexo_as_colunas_do_Simples_pedem_resposta()
    {
        // Arrange
        var e = Exemplo();

        // Act
        var r = Comparar(e);

        // Assert
        Assert.All(r.Colunas.Take(2), c => Assert.StartsWith("Falta responder", c.SemConta));
        Assert.All(r.Colunas.Skip(2), c => Assert.Null(c.SemConta));
        Assert.All(r.Periodos, p => Assert.Equal([RegimeComparado.Presumido, RegimeComparado.Real], p.Valores.Keys.Order()));
    }

    /// <summary>Fabricante de monofásico: o PIS e a Cofins à parte contam no Simples, e o Anexo I, que a Receita não aceita, não conclui.</summary>
    [Theory]
    [InlineData(AnexoSimples.I, true)]
    [InlineData(AnexoSimples.II, false)]
    public void Fabricante_de_monofasico_conta_o_que_vai_a_parte_e_so_trava_no_Anexo_I(AnexoSimples anexo, bool trava)
    {
        // Arrange
        var venda = Casos.Mercadoria() with { Produto = "33030010", Papel = PapelDoVendedor.Fabrica };
        var e = SemEstoque() with { Grupos = [new Grupo("v", "Perfume", Area.Vendas, venda)], SimplesParaComparar = new(anexo, 600_000, 0) };

        // Act
        var r = Comparar(e);
        var (hoje, marco) = (No(r, CalculoHoje.Id), No(r, "2027-03"));

        // Assert
        Assert.True(hoje.Valores[RegimeComparado.SimplesDentro].Principal > 125);
        Assert.Equal(trava, hoje.Motivos.Any(m => m.Contains("Anexo II", StringComparison.Ordinal)));
        // Para quem fabrica, a venda é do Anexo II com ou sem monofásico: trava também depois.
        Assert.Equal(trava, marco.Motivos.Any(m => m.Contains("Anexo II", StringComparison.Ordinal)));
    }

    [Fact]
    public void Importador_de_monofasico_no_Anexo_I_so_trava_ate_fevereiro_de_2027()
    {
        var venda = Casos.Mercadoria() with { Produto = "33030010", Papel = PapelDoVendedor.Importa };
        var e = SemEstoque() with { Grupos = [new Grupo("v", "Perfume", Area.Vendas, venda)], SimplesParaComparar = new(AnexoSimples.I, 600_000, 0) };

        var r = Comparar(e);

        Assert.Contains(No(r, CalculoHoje.Id).Motivos, m => m.Contains("Anexo II", StringComparison.Ordinal));
        Assert.DoesNotContain(No(r, "2027-03").Motivos, m => m.Contains("Anexo II", StringComparison.Ordinal));
    }

    [Fact]
    public void Presumido_e_Real_empatam_a_partir_de_marco_de_2027()
    {
        var r = Comparar(Exemplo() with { Estoque = 0, Inventario = [] });

        Assert.All(r.Periodos.Where(p => p.Periodo is "2027-03" or "2029" or "2031" or "2033"), p =>
        {
            Assert.InRange(p.Valores[RegimeComparado.Presumido].Principal - p.Valores[RegimeComparado.Real].Principal, -0.02m, 0.02m);
            Assert.Contains(RegimesDaEmpresa.Empate, p.Conclusoes);
        });
    }

    [Fact]
    public void Mudar_a_hipotese_de_preco_nao_muda_esta_conta()
    {
        var e = Exemplo() with { SimplesParaComparar = AnexoI };

        var repassando = Comparar(e, new() { Preco = HipoteseDePreco.RepassarTudo });
        var segurando = Comparar(e, new() { Preco = HipoteseDePreco.SegurarPreco });

        Assert.Equal(repassando.Periodos.SelectMany(p => p.Valores.Values), segurando.Periodos.SelectMany(p => p.Valores.Values));
    }

    [Fact]
    public void As_partes_do_DAS_somam_o_DAS_da_empresa()
    {
        var e = Exemplo() with { SimplesParaComparar = AnexoI };

        var r = Comparar(e);

        var vendas = e.Grupos.Where(g => g.Area == Area.Vendas).Sum(g => g.Operacao.ValorDaOperacao);
        var das = SimplesNacional.Calcular(AnexoI with { ReceitaDoMes = vendas }, T.Periodos(new Hipoteses().InicioDaCobranca)[0], T).Total;
        Assert.Equal(das, De(r, CalculoHoje.Id, RegimeComparado.SimplesDentro).Inteiro);
    }

    [Fact]
    public void Simples_por_fora_nao_se_aplica_antes_da_cobranca()
    {
        var r = Comparar(Exemplo() with { SimplesParaComparar = AnexoI });

        foreach (var periodo in new[] { CalculoHoje.Id, "2026" })
        {
            Assert.False(r.Periodos.Single(p => p.Periodo == periodo).Valores.ContainsKey(RegimeComparado.SimplesPorFora));
        }
        Assert.True(r.Periodos.Single(p => p.Periodo == "2033").Valores.ContainsKey(RegimeComparado.SimplesPorFora));
        Assert.NotEmpty(r.Periodos.Single(p => p.Periodo == "2027-03").Avisos);
    }

    [Fact]
    public void Item_sem_conta_em_um_regime_sai_dos_quatro_e_a_pagina_nao_conclui()
    {
        var sem = Loja.Venda(1_000, "avulso") with { Operacao = Casos.Mercadoria() with { Valor = 1_000, Classificacao = "410008", Produto = "49019900" } };
        var e = Exemplo() with { SimplesParaComparar = AnexoI };

        var com = Comparar(e with { Grupos = [.. e.Grupos, sem] });

        Assert.Equal(["avulso"], com.Fora.Select(g => g.Id));
        Assert.All(com.Periodos, p => Assert.Equal("", p.Titulo));
        Assert.All(com.Periodos.SelectMany(p => p.Comparacoes), c => Assert.Equal(Veredito.SemConclusao, c.Veredito));
        Assert.StartsWith("1 item ficou fora", com.Bloqueios[0]);
        var semEle = Comparar(e);
        Assert.Equal(semEle.Periodos.SelectMany(p => p.Valores.Values.Select(v => v.Principal)), com.Periodos.SelectMany(p => p.Valores.Values.Select(v => v.Principal)));
    }

    [Fact]
    public void Loja_no_Simples_sem_ICMS_supoe_avisa_e_nao_conclui()
    {
        var e = Exemplo();
        var noSimples = e with
        {
            Regime = RegimeVendedor.SimplesNacional,
            Simples = AnexoI,
            Grupos = [.. e.Grupos.Select(g => g with { Operacao = g.Operacao with { Hoje = new() } })],
        };

        var r = Comparar(noSimples);

        Assert.Contains(r.Bloqueios, b => b.Contains("é suposto", StringComparison.Ordinal));
        Assert.All(r.Periodos.SelectMany(p => p.Comparacoes), c => Assert.Equal(Veredito.SemConclusao, c.Veredito));
        Assert.All(noSimples.Grupos, g => Assert.Equal(0, g.Operacao.Hoje.Icms));
        Assert.True(De(r, CalculoHoje.Id, RegimeComparado.Real).Principal > 5_000);
    }

    [Theory]
    [InlineData(3_700_000, null)]
    [InlineData(4_900_000, "Não pode optar")]
    public void Acima_do_sublimite_bloqueia_e_acima_do_limite_nao_tem_Simples(int receita, string? semConta)
    {
        var r = Comparar(Exemplo() with { SimplesParaComparar = AnexoI with { Receita12Meses = receita } });

        if (semConta is null)
        {
            Assert.Contains(r.Bloqueios, b => b.StartsWith("Acima de R$ 3.600.000,00", StringComparison.Ordinal));
        }
        else
        {
            Assert.StartsWith(semConta, r.Colunas[0].SemConta);
            Assert.DoesNotContain(RegimeComparado.SimplesDentro, r.Periodos[0].Valores.Keys);
        }
    }

    [Fact]
    public void No_Anexo_IV_a_CPP_nao_esta_no_DAS()
    {
        var anexoI = Comparar(Exemplo() with { SimplesParaComparar = AnexoI });
        var anexoIv = Comparar(Exemplo() with { SimplesParaComparar = AnexoI with { Anexo = AnexoSimples.IV } });

        var valores = SimplesNacional.Calcular(AnexoI with { Anexo = AnexoSimples.IV, ReceitaDoMes = 100_000 }, T.Periodos(new Hipoteses().InicioDaCobranca)[0], T).Valores;
        Assert.False(valores.ContainsKey(Tributo.Cpp));
        Assert.NotEqual(De(anexoI, CalculoHoje.Id, RegimeComparado.SimplesDentro).SoDoDas, De(anexoIv, CalculoHoje.Id, RegimeComparado.SimplesDentro).SoDoDas);
    }

    [Fact]
    public void O_campo_novo_volta_do_arquivo_e_o_arquivo_sem_ele_nao_muda()
    {
        var e = Exemplo();
        var semCampo = ArquivoDaEmpresa.Escrever(new(e, new()));

        var comCampo = ArquivoDaEmpresa.Escrever(new(e with { SimplesParaComparar = AnexoI }, new()));

        Assert.DoesNotContain("simplesParaComparar", semCampo);
        Assert.Equal(AnexoI, ArquivoDaEmpresa.Ler(comCampo, T)!.Empresa.SimplesParaComparar);
        Assert.NotEqual(e, e with { SimplesParaComparar = AnexoI });
    }

    [Fact]
    public void Numeros_da_loja_do_desenho()
    {
        var r = Comparar(Exemplo() with { SimplesParaComparar = AnexoI });

        (string, decimal, decimal?, decimal, decimal)[] esperado =
        [
            (CalculoHoje.Id, 4324.25m, null, 10192.99m, 10082.28m),
            ("2027-03", 4324.25m, 6895.44m, 9709.60m, 9709.60m),
            ("2029", 4324.26m, 6711.30m, 9180.04m, 9180.04m),
            ("2031", 4324.25m, 7092.61m, 8703.95m, 8703.95m),
            ("2033", 4324.26m, 7200.64m, 7200.64m, 7200.64m),
        ];
        foreach (var (periodo, dentro, fora, presumido, real) in esperado)
        {
            void Perto(decimal valor, RegimeComparado regime) => Assert.InRange(De(r, periodo, regime).Principal, valor - 0.02m, valor + 0.02m);
            Perto(dentro, RegimeComparado.SimplesDentro);
            if (fora is { } f)
            {
                Perto(f, RegimeComparado.SimplesPorFora);
            }
            Perto(presumido, RegimeComparado.Presumido);
            Perto(real, RegimeComparado.Real);
            Assert.InRange(De(r, periodo, RegimeComparado.SimplesDentro).SoDoDas!.Value, 4500.74m, 4500.78m);
        }
    }

    /// <summary>A tabela do desenho, com a loja como ela é: estoque de 120.000,00 e duas despesas sem resposta sobre PIS e Cofins.</summary>
    [Theory]
    [InlineData("hoje", Veredito.PagaMenos, Veredito.SemConclusao)]
    [InlineData("2027-01", Veredito.PagaMenos, Veredito.SemConclusao)]
    [InlineData("2027-03", Veredito.SemConclusao, Veredito.SemConclusao)]
    [InlineData("2028", Veredito.SemConclusao, Veredito.SemConclusao)]
    [InlineData("2029", Veredito.PagaMenos, Veredito.PagaMenos)]
    [InlineData("2030", Veredito.PagaMenos, Veredito.PagaMenos)]
    [InlineData("2031", Veredito.PagaMenos, Veredito.NaoDaParaConcluir)]
    [InlineData("2033", Veredito.PagaMenos, Veredito.NaoDaParaConcluir)]
    public void A_loja_do_desenho_conclui_por_periodo_e_por_par(string periodo, Veredito contraPresumido, Veredito contraReal)
    {
        var r = Comparar(Exemplo() with { SimplesParaComparar = AnexoI });

        Assert.Equal((contraPresumido, contraReal), (Contra(r, periodo, RegimeComparado.Presumido), Contra(r, periodo, RegimeComparado.Real)));
        // Contra o Real, sem o lucro, o piso dele não tem IRPJ nem CSLL.
        Assert.All(No(r, periodo).Comparacoes.Where(c => c.Simples == RegimeComparado.SimplesPorFora && c.Outro == RegimeComparado.Real),
            c => Assert.NotEqual(Veredito.PagaMenos, c.Veredito));
    }

    [Fact]
    public void Sem_estoque_2027_e_2028_passam_a_concluir()
    {
        var r = Comparar(SemEstoque());

        Assert.All(["2027-03", "2028"], p => Assert.Equal((Veredito.PagaMenos, Veredito.PagaMenos), (Contra(r, p, RegimeComparado.Presumido), Contra(r, p, RegimeComparado.Real))));
    }

    [Fact]
    public void Respondido_o_credito_das_despesas_o_Real_de_hoje_cai_e_conclui()
    {
        var e = Exemplo() with { SimplesParaComparar = AnexoI };
        e = e with { Grupos = [.. e.Grupos.Select(g => g.Area == Area.Despesas ? g with { Operacao = g.Operacao with { Creditos = new(g.Operacao.Creditos?.Icms, true, null) } } : g)] };

        var r = Comparar(e);

        Assert.InRange(De(r, CalculoHoje.Id, RegimeComparado.Real).Principal, 9619.76m, 9619.80m);
        Assert.Equal(Veredito.PagaMenos, Contra(r, CalculoHoje.Id, RegimeComparado.Real));
    }

    [Fact]
    public void Aviso_de_fabricante_no_Simples_so_impede_concluir_enquanto_vale()
    {
        var e = SemEstoque() with { SimplesParaComparar = AnexoI with { Anexo = AnexoSimples.II } };
        e = e with { Grupos = [.. e.Grupos.Select(g => g.Id == "v1" ? g with { Operacao = g.Operacao with { Produto = "22021000", Papel = PapelDoVendedor.Fabrica } } : g)] };

        var r = Comparar(e);

        static bool Fabricante(string m) => m.Contains("quem fabrica ou importa", StringComparison.Ordinal);
        static bool Seletivo(string m) => m.StartsWith("O Seletivo é pago fora do DAS", StringComparison.Ordinal);
        Assert.Contains(No(r, CalculoHoje.Id).Motivos, Fabricante);
        Assert.DoesNotContain(No(r, CalculoHoje.Id).Motivos, Seletivo);
        Assert.Contains(No(r, "2029").Motivos, Seletivo);
        Assert.All(r.Periodos.Where(p => p.Periodo is "2027-03" or "2029" or "2033"), p => Assert.DoesNotContain(p.Motivos, Fabricante));
    }

    private static bool PresumidoComReal(string frase) => frase == RegimesDaEmpresa.Empate || frase.Contains("a menos que o Lucro", StringComparison.Ordinal);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Com_estoque_Presumido_e_Real_nao_empatam_nos_meses_da_parcela(bool comAnexo)
    {
        var e = comAnexo ? Exemplo() with { SimplesParaComparar = AnexoI } : Exemplo();

        var r = Comparar(e);

        Assert.DoesNotContain(No(r, "2027-03").Conclusoes, PresumidoComReal);
        Assert.Equal("", No(r, "2027-03").Titulo);
    }

    [Fact]
    public void Loja_no_Simples_com_estoque_trava_nos_meses_da_parcela()
    {
        var e = Exemplo();
        e = e with
        {
            Regime = RegimeVendedor.SimplesNacional,
            Simples = AnexoI,
            Grupos = [.. e.Grupos.Select(g => g.Area == Area.Vendas ? g with { Operacao = g.Operacao with { Vendedor = RegimeVendedor.SimplesNacional } } : g)],
        };

        var r = Comparar(e);

        Assert.Contains(No(r, "2027-03").Motivos, m => m.StartsWith("A parcela do estoque", StringComparison.Ordinal));
        Assert.DoesNotContain(No(r, "2027-03").Conclusoes, PresumidoComReal);
    }

    [Fact]
    public void Com_maquina_nao_se_compara_Presumido_com_Real_enquanto_ha_PIS_e_Cofins()
    {
        var e = SemEstoque();
        var maquina = e.Grupos.First(g => g.Area == Area.Compras) with { Id = "m1", Area = Area.Bens };

        var r = Comparar(e with { Grupos = [.. e.Grupos, maquina] });

        Assert.DoesNotContain(No(r, CalculoHoje.Id).Conclusoes, PresumidoComReal);
        Assert.Contains(No(r, "2029").Conclusoes, PresumidoComReal);
    }

    [Fact]
    public void Fabricante_no_Anexo_I_nao_conclui_nem_depois_do_PIS_e_da_Cofins()
    {
        var e = SemEstoque();
        e = e with { Grupos = [.. e.Grupos.Select(g => g.Id == "v1" ? g with { Operacao = g.Operacao with { Papel = PapelDoVendedor.Fabrica } } : g)] };

        var r = Comparar(e);

        Assert.All(No(r, "2029").Comparacoes, c => Assert.Equal(Veredito.SemConclusao, c.Veredito));
    }

    private static DadosDaEmpresa FabricaNoSimples(params string[] fabricados)
    {
        var e = Exemplo();
        return e with
        {
            Regime = RegimeVendedor.SimplesNacional,
            Simples = AnexoI with { Anexo = AnexoSimples.II },
            Grupos = [.. e.Grupos.Select(g => g.Area == Area.Vendas
                ? g with { Operacao = g.Operacao with { Vendedor = RegimeVendedor.SimplesNacional, Papel = fabricados.Contains(g.Id) ? PapelDoVendedor.Fabrica : g.Operacao.Papel } }
                : g)],
        };
    }

    [Fact]
    public void Item_fabricado_no_Simples_fica_fora_e_a_pagina_diz_por_que()
    {
        var r = Comparar(FabricaNoSimples("v1"));

        Assert.Contains(r.Bloqueios, b => b.StartsWith("1 item ficou fora da conta", StringComparison.Ordinal) && b.Contains("IPI", StringComparison.Ordinal));
        Assert.Null(r.PorQueSemVenda);
        Assert.NotEmpty(r.Periodos);
    }

    [Fact]
    public void Sem_venda_na_conta_nao_ha_valores_e_o_motivo_e_dito()
    {
        var todas = Exemplo().Grupos.Where(g => g.Area == Area.Vendas).Select(g => g.Id).ToArray();

        var r = Comparar(FabricaNoSimples(todas));

        Assert.Empty(r.Periodos);
        Assert.StartsWith("Nenhuma venda entrou na conta.", r.PorQueSemVenda, StringComparison.Ordinal);
        Assert.Contains("IPI", r.PorQueSemVenda, StringComparison.Ordinal);
    }

    private static readonly EncargosParaComparar Folha = new() { FolhaAnual = 130_000, ProLaboreAnual = 24_000, RatFap = 2, Terceiros = 5.8m };

    private static DadosDaEmpresa Respondida(EncargosParaComparar? respostas, AnexoSimples anexo = AnexoSimples.I) =>
        SemEstoque() with { SimplesParaComparar = AnexoI with { Anexo = anexo }, Encargos = respostas };

    private static EncargosParaComparar Tudo(RegimeVendedor regime = RegimeVendedor.LucroPresumido) =>
        Folha with { LucroAnual = 600_000, RegimeDoLucro = regime };

    [Fact]
    public void Sem_resposta_o_Presumido_ja_tem_IRPJ_e_CSLL_e_o_resto_diz_o_que_falta()
    {
        var r = Comparar(Respondida(null));

        var presumido = De(r, CalculoHoje.Id, RegimeComparado.Presumido);
        var real = De(r, CalculoHoje.Id, RegimeComparado.Real);
        Assert.Equal((2_280.00m, null), (presumido.IrpjCsll, presumido.Encargos));
        Assert.Equal((null, null), (real.IrpjCsll, real.Encargos));
        Assert.True(real.Falta.HasFlag(Falta.Lucro));
        Assert.Contains(r.Avisos, a => a.StartsWith("Para completar estas contas, falta o lucro anual", StringComparison.Ordinal));
    }

    // A coluna "hoje" é a lei de 01/01/2027: o acréscimo da presunção do IRPJ já é de 20% (LC 224), como em jan–fev/2027.
    [Fact]
    public void Em_hoje_o_acrescimo_do_IRPJ_e_o_de_2027()
    {
        // Arrange
        var e = Respondida(null);
        e = e with { Grupos = [.. e.Grupos.Select(g => g.Area == Area.Vendas ? g with { Operacao = g.Operacao with { Valor = g.Operacao.Valor * 1_000 } } : g)] };

        // Act
        var r = Comparar(e);

        // Assert
        var hoje = De(r, CalculoHoje.Id, RegimeComparado.Presumido).IrpjCsll;
        Assert.Equal(De(r, "2027-01", RegimeComparado.Presumido).IrpjCsll, hoje);
        Assert.True(hoje > De(r, "2026", RegimeComparado.Presumido).IrpjCsll);
    }

    [Fact]
    public void Sem_os_terceiros_conclui_so_a_favor_do_Simples()
    {
        var r = Comparar(Respondida(Tudo() with { Terceiros = null }));

        Assert.All(r.Periodos.SelectMany(p => p.Comparacoes), c => Assert.NotEqual(Veredito.OutroPagaMenos, c.Veredito));
        Assert.Equal(Veredito.PagaMenos, Contra(r, "2033", RegimeComparado.Presumido));
    }

    [Fact]
    public void Com_tudo_respondido_conclui_nos_dois_sentidos()
    {
        var e = Respondida(Tudo());
        e = e with { Grupos = [.. e.Grupos.Select(g => g.Area == Area.Despesas ? g with { Operacao = g.Operacao with { Creditos = new(g.Operacao.Creditos?.Icms, true, null) } } : g)] };

        var r = Comparar(e);

        var hoje = No(r, CalculoHoje.Id);
        Assert.All(hoje.Valores.Values, v => Assert.Equal(Falta.Nada, v.Falta));
        Assert.All(r.Periodos.SelectMany(p => p.Comparacoes), c => Assert.NotEqual(Veredito.NaoDaParaConcluir, c.Veredito));
        Assert.Contains(hoje.Conclusoes, c => c.StartsWith("Nestas contas, o Lucro", StringComparison.Ordinal));
    }

    [Fact]
    public void Em_hoje_o_lucro_do_Real_de_hoje_e_o_informado()
    {
        var r = Comparar(Respondida(new() { LucroAnual = 600_000, RegimeDoLucro = RegimeVendedor.LucroReal }) with { Regime = RegimeVendedor.LucroReal });

        Assert.Equal(15_000.00m, De(r, CalculoHoje.Id, RegimeComparado.Real).IrpjCsll);
    }

    [Fact]
    public void Lucro_respondido_em_outro_regime_nao_vale()
    {
        var r = Comparar(Respondida(Tudo(RegimeVendedor.LucroReal)));

        Assert.Null(De(r, CalculoHoje.Id, RegimeComparado.Real).IrpjCsll);
        Assert.Contains(r.Avisos, a => a.Contains("em outro regime", StringComparison.Ordinal));
    }

    [Fact]
    public void No_Anexo_IV_a_folha_respondida_soma_CPP_e_RAT_e_tira_o_bloqueio()
    {
        var sem = Comparar(Respondida(null, AnexoSimples.IV));

        var com = Comparar(Respondida(Tudo(), AnexoSimples.IV));

        static bool Anexo(string m) => m.StartsWith("No Anexo IV", StringComparison.Ordinal);
        Assert.Contains(sem.Bloqueios, Anexo);
        Assert.DoesNotContain(com.Bloqueios, Anexo);
        Assert.Equal(2_783.34m, De(com, CalculoHoje.Id, RegimeComparado.SimplesDentro).Encargos);
    }

    [Fact]
    public void Com_folha_desonerada_nada_conclui_contra_o_Simples()
    {
        var r = Comparar(Respondida(Tudo() with { Desonerada = true }));

        var presumido = De(r, CalculoHoje.Id, RegimeComparado.Presumido);
        Assert.True(presumido.Falta.HasFlag(Falta.Desoneracao));
        Assert.All(r.Periodos.SelectMany(p => p.Comparacoes), c => Assert.NotEqual(Veredito.OutroPagaMenos, c.Veredito));
    }

    [Theory]
    [InlineData("27101259", true)]
    [InlineData("27111910", true)]
    [InlineData("39241000", false)]
    public void Combustivel_ao_consumidor_nao_conclui_contra_o_Presumido(string ncm, bool trava)
    {
        var venda = Casos.Mercadoria() with { Produto = ncm, Papel = PapelDoVendedor.Revende, Comprador = TipoComprador.ConsumidorFinal, CompradorRevende = false };

        var r = Comparar(Respondida(Tudo()) with { Grupos = [new Grupo("v", "Venda", Area.Vendas, venda)] });

        Assert.Equal(trava, r.Bloqueios.Any(m => m.Contains("combustível", StringComparison.Ordinal)));
    }

    [Fact]
    public void As_respostas_dos_encargos_voltam_do_arquivo_e_sem_elas_o_arquivo_nao_muda()
    {
        var e = Exemplo();
        var sem = ArquivoDaEmpresa.Escrever(new(e, new()));

        var com = ArquivoDaEmpresa.Escrever(new(e with { Encargos = Tudo() }, new()));

        Assert.DoesNotContain("encargos", sem);
        Assert.Equal(Tudo(), ArquivoDaEmpresa.Ler(com, T)!.Empresa.Encargos);
        Assert.NotEqual(e, e with { Encargos = Tudo() });
    }

    [Fact]
    public void A_copia_sem_nomes_nao_leva_lucro_nem_folha() =>
        Assert.DoesNotContain("encargos", ArquivoDaEmpresa.Escrever(new(Exemplo() with { Encargos = Tudo() }, new()), semNomes: true));

    [Theory]
    [InlineData("\"folhaAnual\": \"-1\"", false)]
    [InlineData("\"ratFap\": \"101\"", false)]
    [InlineData("\"terceiros\": \"-1\"", false)]
    [InlineData("\"atividadeDoServico\": \"outra\"", false)]
    [InlineData("\"lucroAnual\": \"-5000\"", true)]
    public void Arquivo_com_resposta_fora_da_faixa_e_recusado(string campo, bool aceita)
    {
        var json = ArquivoDaEmpresa.Escrever(new(Exemplo() with { Encargos = new() { ProLaboreAnual = 1 } }, new()))
            .Replace("\"proLaboreAnual\": \"1\"", campo, StringComparison.Ordinal);

        Assert.Contains(campo, json);
        Assert.Equal(aceita, ArquivoDaEmpresa.Ler(json, T) is not null);
    }

    private static DadosDaEmpresa Posto(Presuncao? resposta, string ncm = "27101259")
    {
        var venda = Casos.Mercadoria() with { Valor = 100_000, Produto = ncm, Papel = PapelDoVendedor.Revende, Comprador = TipoComprador.ConsumidorFinal, CompradorRevende = false };
        return Respondida(Tudo()) with { Grupos = [new Grupo("v", "Venda", Area.Vendas, venda) { Presuncao = resposta }] };
    }

    [Fact]
    public void Grupo_respondido_como_combustivel_usa_1_6_por_cento_e_conclui()
    {
        var sem = Comparar(Posto(null));

        var com = Comparar(Posto(Presuncao.Combustivel));

        Assert.Contains(sem.Bloqueios, m => m.Contains("combustível", StringComparison.Ordinal));
        Assert.DoesNotContain(com.Bloqueios, m => m.Contains("combustível", StringComparison.Ordinal));
        Assert.True(De(com, CalculoHoje.Id, RegimeComparado.Presumido).IrpjCsll < De(sem, CalculoHoje.Id, RegimeComparado.Presumido).IrpjCsll);
    }

    [Fact]
    public void Grupo_respondido_como_outra_mercadoria_fica_nos_8_por_cento_e_conclui()
    {
        var r = Comparar(Posto(Presuncao.Mercadoria));

        Assert.DoesNotContain(r.Bloqueios, m => m.Contains("combustível", StringComparison.Ordinal));
        Assert.Equal(De(Comparar(Posto(null)), CalculoHoje.Id, RegimeComparado.Presumido).IrpjCsll, De(r, CalculoHoje.Id, RegimeComparado.Presumido).IrpjCsll);
    }

    [Fact]
    public void Presuncao_de_servico_em_mercadoria_nao_vale() =>
        Assert.Equal(
            De(Comparar(Posto(null, "39241000")), CalculoHoje.Id, RegimeComparado.Presumido).IrpjCsll,
            De(Comparar(Posto(Presuncao.Hospitalar, "39241000")), CalculoHoje.Id, RegimeComparado.Presumido).IrpjCsll);

    [Fact]
    public void A_resposta_do_grupo_volta_do_arquivo_e_muda_a_empresa()
    {
        var e = Posto(Presuncao.Combustivel);

        var lida = ArquivoDaEmpresa.Ler(ArquivoDaEmpresa.Escrever(new(e, new())), T)!.Empresa;

        Assert.Equal(Presuncao.Combustivel, lida.Grupos[0].Presuncao);
        Assert.NotEqual(e, Posto(null));
    }

    [Theory]
    [InlineData(10_000, null, true)]
    [InlineData(10_001, null, false)]
    [InlineData(10_000, Presuncao.Hospitalar, false)]
    public void Servico_pequeno_nao_conclui_contra_o_Presumido(int valor, Presuncao? resposta, bool trava)
    {
        var servico = Casos.Servico() with { Valor = valor };

        var pequena = Respondida(Tudo()) with { SimplesParaComparar = AnexoI with { Receita12Meses = 120_000 } };

        var r = Comparar(pequena with { Grupos = [new Grupo("s", "Serviço", Area.Vendas, servico) { Presuncao = resposta }] });

        Assert.Equal(trava, r.Bloqueios.Any(m => m.Contains("16%", StringComparison.Ordinal)));
    }
}
