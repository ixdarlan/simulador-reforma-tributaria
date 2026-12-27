using System.Globalization;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Testes;

/// <summary>Os monofásicos de hoje: a alíquota depende do produto, do papel de quem vende e, às vezes, de quem compra.</summary>
public class MonofasicoTestes
{
    private const string Perfume = "33030010", Remedio = "30049099", Autopeca = "87089990", Pneu = "40111000", Refrigerante = "22021000";

    private static readonly Hipoteses H = new();

    private static decimal D(string texto) => decimal.Parse(texto, CultureInfo.InvariantCulture);

    private static Operacao Venda(string ncm, PapelDoVendedor papel = PapelDoVendedor.Revende, TipoDeRevenda? revenda = null,
        TipoComprador comprador = TipoComprador.ConsumidorFinal, AtividadeDoComprador? atividade = null, RegimeVendedor regime = RegimeVendedor.LucroReal) =>
        Casos.Mercadoria() with
        {
            Produto = ncm,
            Papel = papel,
            Revenda = revenda,
            Comprador = comprador,
            CompradorRevende = comprador != TipoComprador.ConsumidorFinal,
            AtividadeDoComprador = atividade,
            Vendedor = regime,
        };

    private static decimal PisECofins(Operacao op, Hipoteses? h = null)
    {
        var hoje = Comparador.Comparar(op, h ?? H, Casos.Tabelas).Hoje;
        return hoje.Valor(Tributo.Pis) + hoje.Valor(Tributo.Cofins);
    }

    private static string? Falta(Operacao op) => Comparador.MotivoSemConta(op, H, Casos.Tabelas);

    [Theory]
    [InlineData(Perfume, "102.50")]
    [InlineData(Remedio, "98.40")]
    [InlineData(Autopeca, "107.42")]
    [InlineData(Pneu, "94.30")]
    [InlineData(Refrigerante, "85.28")]
    public void Industria_vendendo_ao_consumidor_paga_a_aliquota_propria(string ncm, string esperado)
    {
        foreach (var papel in new[] { PapelDoVendedor.Fabrica, PapelDoVendedor.Importa })
        {
            Assert.Equal(D(esperado), PisECofins(Venda(ncm, papel)));
        }
    }

    [Theory]
    [InlineData(Perfume, TipoDeRevenda.Varejo)]
    [InlineData(Perfume, TipoDeRevenda.Atacado)]
    [InlineData(Remedio, TipoDeRevenda.Varejo)]
    [InlineData(Autopeca, TipoDeRevenda.Atacado)]
    [InlineData(Pneu, TipoDeRevenda.Varejo)]
    [InlineData(Refrigerante, TipoDeRevenda.Varejo)]
    public void Revenda_nao_paga(string ncm, TipoDeRevenda revenda) => Assert.Equal(0, PisECofins(Venda(ncm, revenda: revenda)));

    [Theory]
    [InlineData(AtividadeDoComprador.Varejo, "85.28")]
    [InlineData(AtividadeDoComprador.Atacado, "106.60")]
    [InlineData(AtividadeDoComprador.Fabricante, "106.60")]
    public void Bebida_no_atacado_paga_como_a_industria(AtividadeDoComprador atividade, string esperado) =>
        Assert.Equal(D(esperado), PisECofins(Venda(Refrigerante, revenda: TipoDeRevenda.Atacado, comprador: TipoComprador.LucroReal, atividade: atividade)));

    [Theory]
    [InlineData(AtividadeDoComprador.Fabricante, "75.85")]
    [InlineData(AtividadeDoComprador.Varejo, "107.42")]
    public void Autopeca_para_fabricante_tem_outra_aliquota(AtividadeDoComprador atividade, string esperado) =>
        Assert.Equal(D(esperado), PisECofins(Venda(Autopeca, PapelDoVendedor.Fabrica, comprador: TipoComprador.LucroReal, atividade: atividade)));

    [Theory]
    [InlineData(Perfume, PapelDoVendedor.Revende, TipoComprador.ConsumidorFinal, "vende no atacado ou vende no varejo")]
    [InlineData(Refrigerante, PapelDoVendedor.Fabrica, TipoComprador.LucroReal, "o que o comprador faz")]
    [InlineData(Autopeca, PapelDoVendedor.Importa, TipoComprador.SimplesNacional, "o que o comprador faz")]
    public void Sem_resposta_fica_sem_conta(string ncm, PapelDoVendedor papel, TipoComprador comprador, string pergunta)
    {
        var resultado = Comparador.Comparar(Venda(ncm, papel, comprador: comprador), H, Casos.Tabelas);

        Assert.Empty(resultado.Periodos);
        Assert.Contains(pergunta, Assert.Single(resultado.Avisos, a => a.Codigo == "sem-conta").Texto);
    }

    [Fact]
    public void No_Simples_o_monofasico_nao_pergunta_nada() =>
        Assert.Null(Falta(Venda(Perfume, regime: RegimeVendedor.SimplesNacional) with { Simples = new(AnexoSimples.I, 600_000, 50_000) }));

    [Theory]
    [InlineData(RegimeVendedor.LucroReal, "7.58")]
    [InlineData(RegimeVendedor.LucroPresumido, "2.99")]
    public void Com_o_corte_a_revenda_paga_10_por_cento_da_normal(RegimeVendedor regime, string esperado)
    {
        var corte = H with { CorteNaRevendaDeMonofasicos = true };
        var varejo = Venda(Perfume, revenda: TipoDeRevenda.Varejo, regime: regime);

        Assert.Equal(D(esperado), PisECofins(varejo, corte));
        Assert.Equal(D(esperado), PisECofins(varejo with { Produto = Refrigerante }, corte));
        Assert.Equal(0, PisECofins(varejo));
    }

    [Fact]
    public void O_corte_nao_muda_quem_paga_a_aliquota_propria() =>
        Assert.Equal(D("85.28"), PisECofins(Venda(Refrigerante, revenda: TipoDeRevenda.Atacado, comprador: TipoComprador.LucroReal, atividade: AtividadeDoComprador.Varejo), H with { CorteNaRevendaDeMonofasicos = true }));

    [Fact]
    public void O_corte_aparece_como_ponto_em_aberto_com_o_efeito()
    {
        var op = Venda(Perfume, revenda: TipoDeRevenda.Varejo);

        var abertos = Comparador.Comparar(op, H, Casos.Tabelas).Abertos;

        Assert.Contains(abertos, e => e.Ponto == "A41");
        Assert.Contains(Parametros.PontoDaLei.Todos, p => p.Codigo == "A41");
        Assert.DoesNotContain(Comparador.Comparar(Casos.Mercadoria(), H, Casos.Tabelas).Abertos, e => e.Ponto == "A41");
    }

    [Theory]
    [InlineData(TipoDeRevenda.Atacado, AtividadeDoComprador.Varejo, true)]
    [InlineData(TipoDeRevenda.Varejo, AtividadeDoComprador.Varejo, false)]
    public void Quem_compra_bebida_no_atacado_para_revender_no_atacado_toma_o_credito_destacado(TipoDeRevenda revendaDoFornecedor, AtividadeDoComprador atividade, bool temImposto)
    {
        var op = Venda(Refrigerante, PapelDoVendedor.Fabrica, comprador: TipoComprador.LucroReal, atividade: AtividadeDoComprador.Atacado);
        var aoVarejo = Venda(Refrigerante, revenda: revendaDoFornecedor, comprador: TipoComprador.LucroReal, atividade: atividade);

        var doAtacadista = Comparador.Comparar(op, H, Casos.Tabelas).Custos[0];
        var doVarejista = Comparador.Comparar(aoVarejo, H, Casos.Tabelas);

        Assert.Equal(D("106.60"), doAtacadista.PorTributo[Tributo.Pis] + doAtacadista.PorTributo[Tributo.Cofins]);
        Assert.Equal(temImposto, doVarejista.Hoje.Valor(Tributo.Pis) > 0);
        Assert.False(doVarejista.Custos[0].PorTributo.ContainsKey(Tributo.Pis));
    }

    [Theory]
    [InlineData("1.86", "8.54", "85.28")]
    [InlineData("2", "9.2", "91.84")]
    public void EFD_com_aliquota_propria_dispensa_perguntar_o_comprador(string pis, string cofins, string esperado)
    {
        var op = Venda(Refrigerante, PapelDoVendedor.Fabrica, comprador: TipoComprador.LucroReal) with
        {
            Hoje = new() { Icms = 18, PisCofins = PisCofinsHoje.Informado, PisInformado = D(pis), CofinsInformado = D(cofins), RegraDoPisCofins = "declarado" },
        };

        Assert.Null(Falta(op));
        Assert.Equal(D(esperado), PisECofins(op));
        Assert.NotNull(Falta(op with { Hoje = op.Hoje with { RegraDoPisCofins = "declarado.antigo" } }));
    }

    [Fact]
    public void CST_05_de_industria_pergunta_pela_Zona_Franca()
    {
        var op = Venda(Perfume, PapelDoVendedor.Fabrica) with { Hoje = new() { Icms = 18, PisCofins = PisCofinsHoje.Zero, RegraDoPisCofins = "declarado.05" } };

        Assert.Contains("Zona Franca", Falta(op));
        Assert.Equal(D("102.50"), PisECofins(op with { Hoje = op.Hoje with { RegraDoPisCofins = null, PisCofins = PisCofinsHoje.Normal } }));
    }

    [Fact]
    public void Revendedor_com_CST_01_nao_paga_e_recebe_o_aviso()
    {
        var op = Venda(Perfume, revenda: TipoDeRevenda.Varejo) with { Hoje = new() { Icms = 18, RegraDoPisCofins = "declarado" } };

        Assert.Equal(0, PisECofins(op));
        Assert.Contains("imposto pago a mais", Assert.Single(Comparador.Comparar(op, H, Casos.Tabelas).Avisos, a => a.Codigo == "pis-cofins-efd").Texto);
    }

    [Theory]
    [InlineData(PapelDoVendedor.Revende, true)]
    [InlineData(PapelDoVendedor.Fabrica, false)]
    public void Na_revenda_o_aviso_diz_que_falta_o_novo_preco_do_fornecedor(PapelDoVendedor papel, bool avisa)
    {
        var op = Venda(Perfume, papel, papel == PapelDoVendedor.Revende ? TipoDeRevenda.Varejo : null);

        var avisos = Comparador.Comparar(op, H, Casos.Tabelas).Avisos;

        Assert.Equal(avisa, avisos.Any(a => a.Codigo == "monofasico-revenda" && a.Texto.Contains("fornecedor", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(null, "Revenda de monofásicos: alíquota zero, sem o corte de 10% da LC 224 (interpretação).")]
    [InlineData(true, "Fora do padrão: revenda de monofásicos com 10% da alíquota normal, pelo corte da LC 224. efeito")]
    public void As_hipoteses_do_PDF_dizem_a_leitura_do_corte(bool? corte, string esperado)
    {
        var usadas = Textos.HipotesesUsadas(H with { CorteNaRevendaDeMonofasicos = corte }, _ => "efeito", revendeMonofasicos: true);

        Assert.Single(usadas, x => x.Texto.Contains("monofásicos", StringComparison.Ordinal));
        Assert.Contains(usadas, x => x.Texto == esperado && x.ForaDoPadrao == (corte == true));
    }

    [Fact]
    public void Sem_revenda_de_monofasico_as_hipoteses_nao_falam_do_corte() =>
        Assert.DoesNotContain(Textos.HipotesesUsadas(H, _ => ""), x => x.Texto.Contains("monofásicos", StringComparison.Ordinal));

    [Theory]
    [InlineData(null, "alíquota zero", "Se o corte alcançar a revenda")]
    [InlineData(true, "10% da alíquota normal", "Se a revenda ficar em zero")]
    public void O_ponto_em_aberto_do_corte_diz_a_leitura_em_uso_e_a_outra(bool? corte, string uso, string seTrocar)
    {
        var (op, h) = (Venda(Perfume, revenda: TipoDeRevenda.Varejo), H with { CorteNaRevendaDeMonofasicos = corte });

        var ponto = Assert.Single(Textos.Abertos(Comparador.Comparar(op, h, Casos.Tabelas), op, h), p => p.Codigo == "A41");

        Assert.Contains("LC 224", ponto.Titulo);
        Assert.EndsWith($"Você está usando: {uso}.", ponto.Explicacao);
        Assert.StartsWith($"{seTrocar}, ", ponto.Efeito);
    }

    [Theory]
    [InlineData(TipoDeRevenda.Varejo, true)]
    [InlineData(TipoDeRevenda.Atacado, true)]
    [InlineData(null, false)]
    public void O_contrato_diz_a_leitura_do_corte_no_PDF_so_quando_revende_monofasico(TipoDeRevenda? revenda, bool diz)
    {
        var contrato = new Grupo("c", "Perfume", Area.ContratosDeVenda, revenda is null ? Casos.Mercadoria() : Venda(Perfume, revenda: revenda))
        {
            Vigencia = new(new(2027, 1, 1), new(2028, 12, 31)),
        };
        var contas = new ContasDaEmpresa(new() { Nome = "Loja", Uf = "SP", Regime = RegimeVendedor.LucroReal, Grupos = [contrato] }, H, Casos.Tabelas);

        var folha = RelatorioDoContrato.Folha(contas.Contrato("c")!, PaginasDaEmpresa.Contrato(contas, "c", "2027-03"), "2027-03", H, [], _ => null);

        Assert.Equal(diz, folha.Notas.SelectMany(n => n.Textos).Any(t => t.Contains("monofásicos", StringComparison.Ordinal)));
    }

    [Fact]
    public void O_que_muda_entre_duas_vendas_diz_a_leitura_do_corte()
    {
        var op = Venda(Perfume, revenda: TipoDeRevenda.Varejo);

        var mudancas = OQueMuda.Entre(new(op, H), new(op, H with { CorteNaRevendaDeMonofasicos = true }), o => o.Produto ?? "");

        Assert.Equal("Revenda de monofásicos: alíquota zero em A, 10% da alíquota normal em B", Assert.Single(mudancas).ToString());
    }

    // A lei zera os códigos antigos; a tabela NCM do programa só tem os que entraram no lugar.
    [Theory]
    [InlineData("30024910", "remedios")]
    [InlineData("30024992", "remedios")]
    [InlineData("85071010", "autopecas")]
    [InlineData("85071090", "autopecas")]
    [InlineData("90303321", "autopecas")]
    public void Codigo_novo_da_tabela_NCM_segue_a_regra_do_antigo(string ncm, string tipo) =>
        Assert.Equal((tipo, false), (Casos.Tabelas.RegraDoPisCofins(ncm)?.Tipo, Casos.Tabelas.RegraDoPisCofins(ncm)!.Confirmar));

    [Theory]
    [InlineData("30024999", "remédios", "inoculante")]
    [InlineData("84139190", "autopeças", "Lei 10.485")]
    public void Codigo_em_que_cabe_o_monofasico_e_outra_coisa_pergunta_pelos_dois(string ncm, string um, string outro)
    {
        var falta = Falta(Venda(ncm, PapelDoVendedor.Fabrica));

        Assert.Contains(um, falta, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(outro, falta, StringComparison.OrdinalIgnoreCase);
    }

    // Quem compra para uso próprio é consumidor: não há o que perguntar sobre o que ele faz.
    [Theory]
    [InlineData(Refrigerante, "85.28")]
    [InlineData(Autopeca, "107.42")]
    public void Compra_para_uso_proprio_paga_como_a_do_consumidor(string ncm, string esperado)
    {
        var venda = Venda(ncm, PapelDoVendedor.Fabrica, comprador: TipoComprador.LucroReal) with { CompradorRevende = false };

        Assert.Null(Falta(venda));
        Assert.Equal(D(esperado), PisECofins(venda));
    }

    // O fabricante que usa a autopeça na produção compra para produzir; no uso próprio ele é consumidor.
    [Fact]
    public void Autopeca_para_uso_proprio_do_fabricante_paga_a_cheia() =>
        Assert.Equal(D("107.42"), PisECofins(Venda(Autopeca, PapelDoVendedor.Fabrica, comprador: TipoComprador.LucroReal, atividade: AtividadeDoComprador.Fabricante) with { CompradorRevende = false }));

    [Fact]
    public void Bebida_para_uso_proprio_nao_segue_a_atividade_que_ficou_na_venda() =>
        Assert.Equal(D("85.28"), PisECofins(Venda(Refrigerante, PapelDoVendedor.Fabrica, comprador: TipoComprador.LucroReal, atividade: AtividadeDoComprador.Atacado) with { CompradorRevende = false }));

    // Sem a resposta, nem a conta de hoje existe: as ferramentas não mostram número nem afirmam diferença.
    [Fact]
    public void Comparar_sem_a_resposta_de_um_lado_nao_calcula_nem_o_hoje()
    {
        var (sem, com) = (Venda(Perfume), Venda(Perfume, revenda: TipoDeRevenda.Varejo));

        Assert.Empty(CompararVendas.Calcular(sem, com, H, H, Casos.Tabelas));
        Assert.Empty(CompararVendas.Calcular(com, sem, H, H, Casos.Tabelas));
        Assert.NotEmpty(CompararVendas.Calcular(com, com, H, H, Casos.Tabelas));
        Assert.Contains("atacado", Comparador.FaltaDoPisCofins(sem, H, Casos.Tabelas), StringComparison.Ordinal);
        Assert.Null(Comparador.FaltaDoPisCofins(com, H, Casos.Tabelas));
    }

    [Fact]
    public void Preco_para_sobrar_sem_a_resposta_nao_calcula() =>
        Assert.Empty(PrecoParaSobrar.Calcular(500, Venda(Perfume), H, Casos.Tabelas));

    private static IReadOnlyList<CustoDaProposta> Fornecedores(Operacao modelo) =>
        CompararFornecedores.Calcular(modelo, [new("A", RegimeVendedor.LucroReal, 1000, 18), new("B", RegimeVendedor.LucroReal, 1100, 18)], H, Casos.Tabelas);

    // O inoculante e o remédio dividem o 3002.49.99: sem a resposta, o "hoje" do fornecedor não existe.
    [Theory]
    [InlineData("30024999")]
    [InlineData(Refrigerante)]
    public void Comparar_fornecedores_sem_a_resposta_do_monofasico_nao_calcula_nem_o_hoje(string ncm)
    {
        var modelo = Venda(ncm, comprador: TipoComprador.LucroReal);

        Assert.Empty(Fornecedores(modelo));
        Assert.NotNull(CompararFornecedores.Falta(modelo, [new("A", RegimeVendedor.LucroReal, 1000, 18), new("B", RegimeVendedor.LucroReal, 1100, 18)], H, Casos.Tabelas));
    }

    // Fora das bebidas, o fornecedor que revende é zero no atacado e no varejo: não há o que perguntar.
    [Theory]
    [InlineData(Perfume)]
    [InlineData(Autopeca)]
    public void Comparar_fornecedores_de_monofasico_que_nao_e_bebida_nao_depende_do_atacado_ou_varejo(string ncm)
    {
        var modelo = Venda(ncm, PapelDoVendedor.Fabrica, comprador: TipoComprador.LucroReal);

        var semResposta = Fornecedores(modelo);

        Assert.NotEmpty(semResposta);
        Assert.Equal(Fornecedores(modelo with { Revenda = TipoDeRevenda.Varejo }).Select(c => c.Custo), semResposta.Select(c => c.Custo));
    }

    private static Operacao NoSimples(PapelDoVendedor papel = PapelDoVendedor.Revende, string ncm = Perfume) =>
        Venda(ncm, papel, regime: RegimeVendedor.SimplesNacional) with { Simples = new(AnexoSimples.I, 600_000, 50_000) };

    private static bool AvisaDoDas(IEnumerable<Aviso> avisos) => avisos.Any(a => a.Codigo == "simples-monofasico" && a.Texto.Contains("DAS mostrado está a mais", StringComparison.Ordinal));

    [Theory]
    [InlineData(PapelDoVendedor.Revende, Perfume, true)]
    [InlineData(PapelDoVendedor.Fabrica, Perfume, false)]
    [InlineData(PapelDoVendedor.Revende, "39241000", false)]
    public void Simples_que_revende_monofasico_avisa_que_o_DAS_esta_a_mais(PapelDoVendedor papel, string ncm, bool avisa) =>
        Assert.Equal(avisa, AvisaDoDas(Comparador.Comparar(NoSimples(papel, ncm), H, Casos.Tabelas).Avisos));

    // Em bebidas, o zero é só do varejista: o atacadista do Simples paga dentro do DAS, e o valor está certo (Lei 13.097, arts. 25, § 2º, e 28).
    [Theory]
    [InlineData(Refrigerante, TipoDeRevenda.Varejo, "Até fevereiro de 2027, o DAS mostrado está a mais")]
    [InlineData(Refrigerante, TipoDeRevenda.Atacado, "")]
    [InlineData(Refrigerante, null, "Se a venda de bebidas é no varejo, o DAS mostrado está a mais até fevereiro de 2027.")]
    [InlineData(Perfume, TipoDeRevenda.Atacado, "Até fevereiro de 2027, o DAS mostrado está a mais")]
    public void No_Simples_o_aviso_do_DAS_em_bebidas_depende_do_varejo(string ncm, TipoDeRevenda? revenda, string comeco)
    {
        var avisos = Comparador.Comparar(NoSimples(ncm: ncm) with { Revenda = revenda }, H, Casos.Tabelas).Avisos
            .Where(a => a.Codigo.StartsWith("simples-monofasico", StringComparison.Ordinal)).ToList();

        if (comeco.Length == 0)
        {
            Assert.Empty(avisos);
            return;
        }
        Assert.StartsWith(comeco, Assert.Single(avisos).Texto, StringComparison.Ordinal);
    }

    [Fact]
    public void Na_empresa_o_aviso_de_bebidas_vai_junto_do_aviso_dos_outros_monofasicos()
    {
        // Arrange
        var bebida = new Grupo("b", "Refrigerante por contrato", Area.ContratosDeVenda, NoSimples(ncm: Refrigerante)) { Vigencia = new(new(2027, 1, 1), new(2028, 12, 31)) };
        var e = new DadosDaEmpresa
        {
            Nome = "Loja",
            Uf = "SP",
            Regime = RegimeVendedor.SimplesNacional,
            Simples = new(AnexoSimples.I, 600_000, 0),
            Grupos = [new("a", "Perfume", Area.Vendas, NoSimples()), new("r", "Refrigerante", Area.Vendas, NoSimples(ncm: Refrigerante)), bebida],
        };

        // Act
        var contas = new ContasDaEmpresa(e, H, Casos.Tabelas);

        // Assert
        var naEmpresa = PaginasDaEmpresa.Avisos(contas).Where(t => t.Contains("DAS mostrado está a mais", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, naEmpresa.Count);
        Assert.Equal("Esta conta está incompleta: o imposto de hoje pode ser diferente do mostrado.", Assert.Single(PaginasDaEmpresa.AvisosDoContrato(contas, bebida)));
    }

    // O monofásico do PIS e da Cofins acaba quando a CBS começa: o aviso diz até quando.
    [Fact]
    public void O_aviso_do_DAS_diz_ate_quando_vale()
    {
        string Aviso(Hipoteses h) => Assert.Single(Comparador.Comparar(NoSimples(), h, Casos.Tabelas).Avisos, a => a.Codigo == "simples-monofasico").Texto;

        Assert.StartsWith("Até fevereiro de 2027, o DAS", Aviso(H), StringComparison.Ordinal);
        Assert.StartsWith("Até dezembro de 2026, o DAS", Aviso(H with { InicioDaCobranca = Hipoteses.Janeiro }), StringComparison.Ordinal);
    }

    [Fact]
    public void Na_empresa_do_Simples_o_aviso_do_DAS_vem_uma_vez_e_o_PDF_do_contrato_so_diz_que_a_conta_esta_incompleta()
    {
        // Arrange
        var contrato = new Grupo("c", "Perfume por contrato", Area.ContratosDeVenda, NoSimples()) { Vigencia = new(new(2027, 1, 1), new(2028, 12, 31)) };
        var e = new DadosDaEmpresa
        {
            Nome = "Loja",
            Uf = "SP",
            Regime = RegimeVendedor.SimplesNacional,
            Simples = new(AnexoSimples.I, 600_000, 0),
            Grupos = [new("a", "Perfume", Area.Vendas, NoSimples()), new("b", "Creme", Area.Vendas, NoSimples()), contrato],
        };

        // Act
        var contas = new ContasDaEmpresa(e, H, Casos.Tabelas);

        // Assert
        Assert.Single(PaginasDaEmpresa.Avisos(contas), t => t.Contains("DAS mostrado está a mais", StringComparison.Ordinal));
        Assert.Equal("Esta conta está incompleta: o imposto de hoje pode ser diferente do mostrado.", Assert.Single(PaginasDaEmpresa.AvisosDoContrato(contas, contrato)));
        var depois = contrato with { Vigencia = new(new(2027, 3, 1), new(2028, 12, 31)) };
        Assert.Empty(PaginasDaEmpresa.AvisosDoContrato(new ContasDaEmpresa(e with { Grupos = [depois] }, H, Casos.Tabelas), depois));
    }

    private static DadosDaEmpresa Loja(Area area, params PapelNoMonofasico[] papeis) => new()
    {
        Nome = "Loja",
        Uf = "SP",
        Regime = RegimeVendedor.LucroReal,
        PapeisNosMonofasicos = papeis,
        Grupos = [new("g", "Perfume", area, Venda(Perfume))],
    };

    [Fact]
    public void Na_empresa_a_resposta_por_tipo_vale_para_as_vendas()
    {
        var sem = Loja(Area.Vendas);
        var com = Loja(Area.Vendas, new PapelNoMonofasico("perfumaria", PapelDoVendedor.Revende, TipoDeRevenda.Varejo));

        Assert.Single(CalculoDaEmpresa.Calcular(sem, H, Casos.Tabelas).ForaDaConta);
        Assert.Empty(CalculoDaEmpresa.Calcular(com, H, Casos.Tabelas).ForaDaConta);
    }

    [Fact]
    public void Na_compra_o_papel_da_empresa_nao_vira_o_do_fornecedor()
    {
        var com = Loja(Area.Compras, new PapelNoMonofasico("perfumaria", PapelDoVendedor.Revende, TipoDeRevenda.Varejo));

        Assert.Single(CalculoDaEmpresa.Calcular(com, H, Casos.Tabelas).ForaDaConta);
    }

    [Theory]
    [InlineData(TipoDeRevenda.Atacado, "106.60", true)]
    [InlineData(TipoDeRevenda.Varejo, "85.28", false)]
    public void Na_compra_de_bebida_o_papel_da_empresa_diz_o_que_ela_e_como_compradora(TipoDeRevenda daEmpresa, string esperado, bool daCredito)
    {
        var e = Loja(Area.Compras, new PapelNoMonofasico("bebidasFrias", PapelDoVendedor.Revende, daEmpresa)) with
        {
            Grupos = [new("g", "Refrigerante", Area.Compras, Venda(Refrigerante, PapelDoVendedor.Fabrica) with { CompradorRevende = true })],
        };

        var compra = CalculoDaEmpresa.ParaAConta(e.Grupos[0], e, Casos.Tabelas).Operacao;
        var custo = Comparador.Comparar(compra, H, Casos.Tabelas).Custos[0];

        Assert.Equal(D(esperado), PisECofins(compra));
        Assert.Equal(daCredito, custo.PorTributo.ContainsKey(Tributo.Pis));
    }

    [Fact]
    public void Empresa_salva_e_aberta_guarda_as_respostas()
    {
        var e = Loja(Area.Vendas, new PapelNoMonofasico("perfumaria", PapelDoVendedor.Revende, TipoDeRevenda.Atacado));
        var h = H with { CorteNaRevendaDeMonofasicos = true };

        var lida = ArquivoDaEmpresa.Ler(ArquivoDaEmpresa.Escrever(new(e, h)), Casos.Tabelas)!;

        Assert.Equal(e, lida.Empresa);
        Assert.Equal(h, lida.Hipoteses);
    }

    [Fact]
    public void Sem_respostas_o_arquivo_nao_ganha_campo_novo()
    {
        var texto = ArquivoDaEmpresa.Escrever(new(Loja(Area.Vendas) with { PapeisNosMonofasicos = null }, H));

        Assert.DoesNotContain("revenda", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("papeisNosMonofasicos", texto);
        Assert.DoesNotContain("atividadeDoComprador", texto);
    }

    [Theory]
    [InlineData(PapelDoVendedor.Fabrica)]
    [InlineData(PapelDoVendedor.Importa)]
    public void Revenda_marcada_em_quem_nao_revende_e_erro(PapelDoVendedor papel) =>
        Assert.Contains(Validador.Validar(Venda(Perfume, papel, TipoDeRevenda.Varejo), H), e => e.Campo == "Revenda");
}
