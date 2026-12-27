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
        Assert.All(com.Periodos, p => Assert.Equal((("", 0)), (p.Titulo, p.Conclusoes.Count)));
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
        Assert.All(r.Periodos, p => Assert.Empty(p.Conclusoes));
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

    [Fact]
    public void A_loja_do_desenho_conclui_ate_2029_e_depois_nao()
    {
        var r = Comparar(SemEstoque());

        string Dentro(string periodo) => r.Periodos.Single(p => p.Periodo == periodo).Conclusoes.Single(c => c.StartsWith("Simples dentro", StringComparison.Ordinal));
        Assert.All([CalculoHoje.Id, "2027-03", "2029"], p => Assert.EndsWith(RegimesDaEmpresa.SimplesPagaMenos, Dentro(p)));
        Assert.All(["2031", "2033"], p => Assert.EndsWith(RegimesDaEmpresa.NaoDaParaConcluir, Dentro(p)));
    }

    [Theory]
    [InlineData("IV", "No Anexo IV")]
    [InlineData("maquina", "Há máquina")]
    [InlineData("outroEstado", "Há compra de outro estado")]
    public void O_que_a_tabela_nao_conta_impede_concluir(string caso, string motivo)
    {
        // Arrange
        var e = SemEstoque();
        e = caso switch
        {
            "IV" => e with { SimplesParaComparar = AnexoI with { Anexo = AnexoSimples.IV } },
            "maquina" => e with { Grupos = [.. e.Grupos, new("m", "Máquina", Area.Bens, Casos.Mercadoria())] },
            _ => e with { Grupos = [.. e.Grupos.Select(g => g.Area == Area.Compras ? g with { Operacao = g.Operacao with { Origem = "SC" } } : g)] },
        };

        // Act
        var r = Comparar(e);

        // Assert
        Assert.Contains(r.Bloqueios, b => b.StartsWith(motivo, StringComparison.Ordinal));
        Assert.All(r.Periodos, p => Assert.Empty(p.Conclusoes));
    }

    [Fact]
    public void Estoque_de_abertura_impede_concluir_so_nos_periodos_com_parcela()
    {
        var r = Comparar(Exemplo() with { SimplesParaComparar = AnexoI });

        Assert.Empty(r.Periodos.Single(p => p.Periodo == "2027-03").Conclusoes);
        Assert.NotEmpty(r.Periodos.Single(p => p.Periodo == "2029").Conclusoes);
        Assert.NotEmpty(r.Periodos.Single(p => p.Periodo == CalculoHoje.Id).Conclusoes);
    }
}
