using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Testes;

/// <summary>Na revenda de monofásico, o PIS e a Cofins saem do DAS enquanto o monofásico existe (LC 123, art. 18, § 4º-A, I).</summary>
public class DasDoMonofasicoTestes
{
    private const string Perfume = "33030010", Refrigerante = "22021000", Arroz = "10063021";

    private static readonly Hipoteses H = new();

    private static Operacao NoSimples(string ncm = Perfume, PapelDoVendedor papel = PapelDoVendedor.Revende, TipoDeRevenda? revenda = null) =>
        Casos.Mercadoria() with
        {
            Produto = ncm,
            Vendedor = RegimeVendedor.SimplesNacional,
            Papel = papel,
            Revenda = revenda,
            // Quem fabrica está no Anexo II; quem revende, no I.
            Simples = new(papel == PapelDoVendedor.Revende ? AnexoSimples.I : AnexoSimples.II, 600_000, 50_000),
        };

    private static Resultado Comparar(Operacao op, Hipoteses? h = null) => Comparador.Comparar(op, h ?? H, Casos.Tabelas);

    private static Apuracao Em(Resultado r, string periodo) => r.Periodos.Single(p => p.Periodo == periodo);

    [Fact]
    public void O_perfume_revendido_paga_60_76_de_DAS_enquanto_o_monofasico_existe()
    {
        var r = Comparar(NoSimples());

        Assert.Equal([60.76m, 60.76m, 60.76m], new[] { r.Hoje, Em(r, "2026"), Em(r, "2027-01") }.Select(a => a.TotalTributos));
        Assert.Equal((0m, 0m, 939.24m), (r.Hoje.Valor(Tributo.Pis), r.Hoje.Valor(Tributo.Cofins), r.Hoje.PrecoLiquido));
        Assert.Contains(r.MemoriaDe("hoje"), l => l.Id == "cofins" && Textos.Conta(l).Contains("fora do DAS", StringComparison.Ordinal));
    }

    // Em março de 2027 as leis monofásicas acabam e o DAS volta inteiro: para sobrar o mesmo, o preço sobe.
    [Fact]
    public void Em_marco_o_DAS_volta_inteiro_e_o_preco_sobe_para_sobrar_o_mesmo()
    {
        var depois = Em(Comparar(NoSimples()), "2027-03");

        Assert.Equal((1012.01m, 939.25m), (depois.PrecoFinal, depois.PrecoLiquido));
        Assert.Equal(72.76m, depois.TotalTributos);
    }

    [Theory]
    [InlineData(Arroz, PapelDoVendedor.Revende, null, 71.90)]
    [InlineData(Refrigerante, PapelDoVendedor.Revende, TipoDeRevenda.Atacado, 71.90)]
    [InlineData(Refrigerante, PapelDoVendedor.Revende, null, 71.90)]
    [InlineData(Refrigerante, PapelDoVendedor.Revende, TipoDeRevenda.Varejo, 60.76)]
    [InlineData(Perfume, PapelDoVendedor.Revende, TipoDeRevenda.Atacado, 60.76)]
    public void So_sai_do_DAS_o_que_a_revenda_nao_deve(string ncm, PapelDoVendedor papel, TipoDeRevenda? revenda, double das) =>
        Assert.Equal((decimal)das, Comparar(NoSimples(ncm, papel, revenda)).Hoje.TotalTributos);

    [Fact]
    public void O_aviso_explica_a_saida_e_nao_diz_mais_que_o_DAS_esta_a_mais()
    {
        var aviso = Assert.Single(Comparar(NoSimples()).Avisos, a => a.Codigo == "simples-monofasico").Texto;

        Assert.StartsWith("Até fevereiro de 2027, o DAS sai sem o PIS e a Cofins", aviso, StringComparison.Ordinal);
        Assert.DoesNotContain("a mais", aviso, StringComparison.Ordinal);
    }

    // Seção 3-A da regra: DAS sem PIS e Cofins (66,14) mais a alíquota do produto sobre o preço inteiro.
    [Theory]
    [InlineData(Perfume, PapelDoVendedor.Fabrica, 125.00, 191.14)]
    [InlineData(Perfume, PapelDoVendedor.Importa, 125.00, 191.14)]
    [InlineData("30049099", PapelDoVendedor.Fabrica, 120.00, 186.14)]
    [InlineData("40111000", PapelDoVendedor.Fabrica, 115.00, 181.14)]
    [InlineData("70071100", PapelDoVendedor.Fabrica, 131.00, 197.14)]
    public void Fabricante_e_importador_pagam_o_PIS_e_a_Cofins_a_parte(string ncm, PapelDoVendedor papel, double aParte, double total)
    {
        var hoje = Comparar(NoSimples(ncm, papel)).Hoje;

        Assert.Equal((decimal)aParte, hoje.Valor(Tributo.Pis) + hoje.Valor(Tributo.Cofins));
        Assert.Equal((decimal)total, hoje.TotalTributos);
        Assert.Equal(Situacao.Interpretacao, hoje.Situacao);
    }

    [Fact]
    public void A_memoria_diz_que_o_PIS_e_a_Cofins_vao_a_parte()
    {
        var memoria = Comparar(NoSimples(papel: PapelDoVendedor.Fabrica)).MemoriaDe("hoje");

        Assert.Contains("à parte, fora do DAS", Textos.Conta(memoria.Single(l => l.Id == "cofins")), StringComparison.Ordinal);
    }

    private static Operacao Autopeca(AtividadeDoComprador? atividade) => NoSimples("70071100", PapelDoVendedor.Fabrica) with
    {
        Comprador = TipoComprador.LucroReal,
        CompradorRevende = true,
        AtividadeDoComprador = atividade,
    };

    [Fact]
    public void Na_autopeca_vendida_a_fabricante_a_aliquota_a_parte_e_a_menor() =>
        Assert.Equal(158.64m, Comparar(Autopeca(AtividadeDoComprador.Fabricante)).Hoje.TotalTributos);

    [Fact]
    public void Sem_saber_o_que_o_comprador_faz_o_DAS_vai_inteiro_com_aviso()
    {
        var r = Comparar(Autopeca(null));

        Assert.Equal(76.90m, r.Hoje.TotalTributos);
        var aviso = Assert.Single(r.Avisos, a => a.Codigo == "simples-monofasico-fabrica").Texto;
        Assert.Contains("o que o comprador faz", aviso, StringComparison.Ordinal);
        Assert.Contains("a menos", aviso, StringComparison.Ordinal);
    }

    // Em março de 2027 o monofásico acaba: o DAS volta inteiro e o preço que deixa sobrar o mesmo cai.
    [Fact]
    public void Em_marco_o_fabricante_pode_cobrar_menos_para_sobrar_o_mesmo()
    {
        var r = Comparar(NoSimples(papel: PapelDoVendedor.Fabrica));
        var depois = Em(r, "2027-03");

        Assert.Equal(808.86m, r.Hoje.PrecoLiquido);
        // A regra fiscal dá 876,24, com tolerância de 2 centavos: cada imposto arredonda sozinho.
        Assert.InRange(depois.PrecoFinal, 876.22m, 876.26m);
        Assert.InRange(depois.PrecoLiquido, 808.84m, 808.88m);
    }

    [Fact]
    public void O_preco_para_sobrar_do_fabricante_conta_o_que_vai_a_parte() =>
        Assert.Equal(1_000m, PrecoParaSobrar.Calcular(808.86m, NoSimples(papel: PapelDoVendedor.Fabrica), H, Casos.Tabelas)[0].Valor);

    [Fact]
    public void O_aviso_do_fabricante_diz_que_vai_a_parte_e_que_o_ICMS_na_base_e_interpretacao()
    {
        var aviso = Assert.Single(Comparar(NoSimples(papel: PapelDoVendedor.Fabrica)).Avisos, a => a.Codigo == "simples-monofasico").Texto;

        Assert.StartsWith("Até fevereiro de 2027, o PIS e a Cofins saem do DAS e são pagos à parte", aviso, StringComparison.Ordinal);
        Assert.Contains("interpretação", aviso, StringComparison.Ordinal);
    }

    // Na bebida a alíquota do fabricante do Simples está em aberto: sem número.
    [Fact]
    public void Na_bebida_o_fabricante_segue_com_o_DAS_inteiro_e_um_aviso()
    {
        var r = Comparar(NoSimples(Refrigerante, PapelDoVendedor.Fabrica));

        Assert.Equal(76.90m, r.Hoje.TotalTributos);
        var aviso = Assert.Single(r.Avisos, a => a.Codigo == "simples-monofasico-fabrica").Texto;
        Assert.Contains("a alíquota está em aberto", aviso, StringComparison.Ordinal);
        Assert.DoesNotContain("a menos", aviso, StringComparison.Ordinal);
    }

    private static Operacao Confirmada(Operacao op) => op with { Hoje = op.Hoje with { RegraDoPisCofins = "autopecasOutras" } };

    private static Operacao Negada(Operacao op) => op with { Hoje = op.Hoje with { RegraDoPisCofins = "manual" } };

    [Fact]
    public void A_regra_que_pede_confirmacao_pergunta_e_nao_muda_o_DAS_sem_resposta()
    {
        var r = Comparar(NoSimples("40169990"));

        var aviso = Assert.Single(r.Avisos, a => a.Codigo == "simples-monofasico-confirmar").Texto;
        Assert.Contains("Lei 10.485", aviso, StringComparison.Ordinal);
        Assert.Contains("É da lista?", aviso, StringComparison.Ordinal);
        Assert.Equal(71.90m, r.Hoje.TotalTributos);
    }

    [Theory]
    [InlineData(PapelDoVendedor.Revende, 60.76)]
    [InlineData(PapelDoVendedor.Fabrica, 197.14)]
    public void Confirmada_a_regra_a_conta_e_feita(PapelDoVendedor papel, double total) =>
        Assert.Equal((decimal)total, Comparar(Confirmada(NoSimples("40169990", papel))).Hoje.TotalTributos);

    [Theory]
    [InlineData(PapelDoVendedor.Revende, 71.90)]
    [InlineData(PapelDoVendedor.Fabrica, 76.90)]
    public void Negada_a_regra_o_DAS_vai_inteiro_sem_aviso(PapelDoVendedor papel, double total)
    {
        var r = Comparar(Negada(NoSimples("40169990", papel)));

        Assert.Equal((decimal)total, r.Hoje.TotalTributos);
        Assert.DoesNotContain(r.Avisos, a => a.Codigo.StartsWith("simples-monofasico", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(Refrigerante, PapelDoVendedor.Fabrica)]
    [InlineData("40169990", PapelDoVendedor.Revende)]
    public void Na_empresa_o_aviso_aparece_e_o_PDF_do_contrato_sai_como_conta_incompleta(string ncm, PapelDoVendedor papel)
    {
        var contrato = new Grupo("c", "Contrato", Area.ContratosDeVenda, NoSimples(ncm, papel)) { Vigencia = new(new(2027, 1, 1), new(2028, 12, 31), true) };

        var contas = new ContasDaEmpresa(Loja(contrato, Venda("v", ncm) with { Operacao = NoSimples(ncm, papel) }), H, Casos.Tabelas);

        var doMotor = Comparar(NoSimples(ncm, papel)).Avisos.Single(a => a.Codigo.StartsWith("simples-monofasico", StringComparison.Ordinal)).Texto;
        Assert.Single(PaginasDaEmpresa.Avisos(contas), a => a == doMotor);
        Assert.Equal("Esta conta está incompleta: o imposto de hoje pode ser diferente do mostrado.", Assert.Single(PaginasDaEmpresa.AvisosDoContrato(contas, contrato)));
    }

    // Na empresa, o PIS e a Cofins à parte são um imposto a recolher, além do DAS.
    [Fact]
    public void Na_empresa_fabricante_o_que_vai_a_parte_soma_ao_DAS()
    {
        var e = Loja(new Grupo("p", "Perfume", Area.Vendas, NoSimples(papel: PapelDoVendedor.Fabrica))) with { Simples = new(AnexoSimples.II, 600_000, 0) };

        var periodos = new ContasDaEmpresa(e, H, Casos.Tabelas).Resultado.Periodos;
        var (antes, depois) = (periodos.Single(p => p.Periodo == "2026"), periodos.Single(p => p.Periodo == "2027-03"));

        Assert.Equal(125m, antes.Impostos[Imposto.PisCofins].ARecolher);
        Assert.Equal(66.14m, antes.Impostos[Imposto.Das].Debito);
        Assert.False(depois.Impostos.TryGetValue(Imposto.PisCofins, out var sobra) && sobra.ARecolher != 0);
    }

    [Fact]
    public void Na_empresa_do_Simples_o_papel_e_perguntado_para_todo_monofasico()
    {
        var e = Loja(Venda("p", Perfume));
        var fabrica = e with { PapeisNosMonofasicos = [new("perfumaria", PapelDoVendedor.Fabrica)] };

        Assert.Equal(["Perfumaria"], PapeisDaEmpresa.Perguntas(e, Casos.Tabelas).Select(p => p.Nome));
        Assert.Equal(125m, new ContasDaEmpresa(fabrica, H, Casos.Tabelas).Resultado.Periodos.Single(p => p.Periodo == "2026").Impostos[Imposto.PisCofins].ARecolher);
    }

    // Na bebida, o atacado paga dentro do DAS: o aviso não afirma que o PIS e a Cofins saem.
    [Fact]
    public void Na_bebida_a_confirmacao_diz_que_o_PIS_e_a_Cofins_podem_sair()
    {
        var aviso = Assert.Single(Comparar(NoSimples("22011000")).Avisos, a => a.Codigo == "simples-monofasico-confirmar").Texto;

        Assert.Contains("o PIS e a Cofins podem sair do DAS", aviso, StringComparison.Ordinal);
    }

    [Fact]
    public void O_preco_para_sobrar_o_de_hoje_e_o_de_hoje()
    {
        var precos = PrecoParaSobrar.Calcular(939.24m, NoSimples(), H, Casos.Tabelas);

        Assert.Equal(1_000m, precos[0].Valor);
    }

    private static DadosDaEmpresa Loja(params Grupo[] grupos) => new()
    {
        Nome = "Loja",
        Uf = "SP",
        Regime = RegimeVendedor.SimplesNacional,
        Simples = new(AnexoSimples.I, 600_000, 0),
        Grupos = grupos,
    };

    private static Grupo Venda(string id, string ncm) => new(id, id, Area.Vendas, NoSimples(ncm));

    private static decimal DasDoMes(DadosDaEmpresa e, string periodo) =>
        new ContasDaEmpresa(e, H, Casos.Tabelas).Resultado.Periodos.Single(p => p.Periodo == periodo).Impostos[Imposto.Das].Debito;

    // O DAS do mês é um só: dos 143,80 sobre R$ 2.000,00 saem o PIS e a Cofins dos R$ 1.000,00 de perfume.
    [Fact]
    public void Na_empresa_so_a_receita_monofasica_sai_sem_PIS_e_Cofins()
    {
        var e = Loja(Venda("p", Perfume), Venda("a", Arroz));

        var depois = new ContasDaEmpresa(e, H, Casos.Tabelas).Resultado.Periodos.Single(p => p.Periodo == "2027-03");

        Assert.Equal((132.66m, 132.66m), (DasDoMes(e, "2026"), DasDoMes(e, "2027-01")));
        Assert.Equal(7.19m, Math.Round(depois.Impostos[Imposto.Das].Debito * 100 / depois.Vendas, 2));
    }

    [Fact]
    public void Na_empresa_de_bebidas_o_varejo_e_perguntado_e_tira_do_DAS()
    {
        var sem = Loja(Venda("r", Refrigerante));
        var varejo = sem with { PapeisNosMonofasicos = [new("bebidasFrias", PapelDoVendedor.Revende, TipoDeRevenda.Varejo)] };

        Assert.Equal(["Bebidas frias"], PapeisDaEmpresa.Perguntas(sem, Casos.Tabelas).Select(p => p.Nome));
        Assert.Equal((71.90m, 60.76m), (DasDoMes(sem, "2026"), DasDoMes(varejo, "2026")));
    }

    [Fact]
    public void O_PDF_do_contrato_so_diz_incompleta_quando_falta_saber_atacado_ou_varejo()
    {
        IReadOnlyList<string> Avisos(string ncm)
        {
            var contrato = new Grupo("c", "Contrato", Area.ContratosDeVenda, NoSimples(ncm)) { Vigencia = new(new(2027, 1, 1), new(2028, 12, 31)) };
            return PaginasDaEmpresa.AvisosDoContrato(new ContasDaEmpresa(Loja(contrato), H, Casos.Tabelas), contrato);
        }

        Assert.Empty(Avisos(Perfume));
        Assert.Equal("Esta conta está incompleta: o imposto de hoje pode ser diferente do mostrado.", Assert.Single(Avisos(Refrigerante)));
    }

    private const string Incompleta = "Esta conta está incompleta: o imposto de hoje pode ser diferente do mostrado.";

    // O mesmo texto que a tela já mostra: fala do comprador e do produto, e nada da empresa.
    private const string SemOCreditoDoAtacado = "Se quem compra é atacadista de bebidas, ele tem um crédito de PIS e Cofins (Lei 13.097, art. 30) que o programa ainda não calcula na compra de quem é do Simples: o custo pode estar a mais até fevereiro de 2027.";

    // O Anexo que vale na conta é o da empresa, e não o da operação.
    private static IReadOnlyList<string> NoPdfDoContrato(Operacao op, int ano = 2027, int mes = 1, AnexoSimples anexo = AnexoSimples.I)
    {
        var contrato = new Grupo("c", "Contrato", Area.ContratosDeVenda, op) { Vigencia = new(new(ano, mes, 1), new(2028, 12, 31)) };
        return PaginasDaEmpresa.AvisosDoContrato(new ContasDaEmpresa(Loja(contrato) with { Simples = new(anexo, 600_000, 0) }, H, Casos.Tabelas), contrato);
    }

    private static Operacao AoAtacadista(string ncm = Refrigerante, AtividadeDoComprador? atividade = AtividadeDoComprador.Atacado, TipoComprador comprador = TipoComprador.LucroReal) =>
        NoSimples(ncm, revenda: TipoDeRevenda.Atacado) with { Comprador = comprador, CompradorRevende = true, AtividadeDoComprador = atividade };

    // Achado do Contador na 2.7.0: a venda avisava, e o PDF do contrato não.
    [Theory]
    [InlineData(AtividadeDoComprador.Atacado)]
    [InlineData(null)]
    public void O_PDF_do_contrato_diz_que_o_credito_do_atacadista_de_bebidas_nao_entra(AtividadeDoComprador? atividade) =>
        Assert.Equal([SemOCreditoDoAtacado], NoPdfDoContrato(AoAtacadista(atividade: atividade)));

    [Fact]
    public void Sem_credito_de_atacadista_o_PDF_do_contrato_nao_fala_dele()
    {
        Assert.DoesNotContain(SemOCreditoDoAtacado, NoPdfDoContrato(AoAtacadista(atividade: AtividadeDoComprador.Varejo)));
        Assert.DoesNotContain(SemOCreditoDoAtacado, NoPdfDoContrato(AoAtacadista(comprador: TipoComprador.LucroPresumido)));
        Assert.DoesNotContain(SemOCreditoDoAtacado, NoPdfDoContrato(AoAtacadista(Perfume)));
        // Contrato que começa depois do monofásico.
        Assert.DoesNotContain(SemOCreditoDoAtacado, NoPdfDoContrato(AoAtacadista(), 2027, 3));
    }

    [Fact]
    public void Acima_do_sublimite_o_PDF_do_contrato_tambem_diz_do_atacadista()
    {
        var contrato = new Grupo("c", "Contrato", Area.ContratosDeVenda, AoAtacadista()) { Vigencia = new(new(2027, 1, 1), new(2028, 12, 31)) };
        var contas = new ContasDaEmpresa(Loja(contrato) with { Simples = new(AnexoSimples.I, 4_000_000, 0) }, H, Casos.Tabelas);

        Assert.Equal(["Esta conta está incompleta: não inclui parte do ICMS, do ISS e do IBS.", SemOCreditoDoAtacado], PaginasDaEmpresa.AvisosDoContrato(contas, contrato));
    }

    // Sem a resposta, o contrato mostra ao comprador um crédito que ele pode não ter.
    [Fact]
    public void O_PDF_do_contrato_diz_que_o_credito_do_comprador_pode_nao_existir_sem_a_confirmacao()
    {
        const string autopeca = "40169990";
        var op = NoSimples(autopeca) with { Comprador = TipoComprador.LucroReal, CompradorRevende = true };

        Assert.Equal([Incompleta, "Se o produto é mesmo monofásico, quem compra para revender não toma os 9,25% de PIS e Cofins até fevereiro de 2027: o custo mostrado está a menos."], NoPdfDoContrato(op));
    }

    // O Anexo é assunto da empresa: quem recebe o PDF só sabe que a conta pode mudar.
    [Theory]
    [InlineData(AnexoSimples.I, true)]
    [InlineData(AnexoSimples.II, false)]
    public void O_PDF_do_contrato_de_quem_fabrica_no_Anexo_I_sai_como_conta_incompleta(AnexoSimples anexo, bool avisa) =>
        Assert.Equal(avisa ? [Incompleta] : [], NoPdfDoContrato(NoSimples(papel: PapelDoVendedor.Fabrica), anexo: anexo));
}
