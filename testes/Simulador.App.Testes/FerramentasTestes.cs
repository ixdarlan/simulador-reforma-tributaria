using Simulador.App.Telas;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Testes;

/// <summary>As quatro ferramentas, sem a janela: o que dizem, o que mostram e de onde partem.</summary>
public sealed class FerramentasTestes
{
    private static readonly TabelasEmbutidas Tabelas = TabelasEmbutidas.Carregar();

    private static string Limpo(string texto) => texto.Replace("\u2060", "").Replace('\u00A0', ' ');

    private static SimuladorVM Venda(string exemplo = "mercadoria")
    {
        var vm = new SimuladorVM(Tabelas);
        Assert.True(vm.Abrir(Exemplo.Ler(exemplo)));
        return vm;
    }

    private static T Aberta<T>(T ferramenta)
        where T : FerramentaVM
    {
        ferramenta.Entrar();
        return ferramenta;
    }

    private static string[] Linha(FerramentaVM f, string titulo) => [.. f.Tabela!.Linhas.Single(l => l.Titulo == titulo).Celulas];

    // Preço para sobrar.

    [Fact]
    public void Preco_para_sobrar_parte_do_que_sobra_hoje_na_venda()
    {
        var f = Aberta(new PrecoParaSobrarVM(Venda(), Tabelas));
        Assert.Equal("744,15", f.Formulario!.Valor);
        Assert.Equal("1.000,00", Linha(f, "Preço de venda")[0]);
    }

    [Fact]
    public void Preco_para_sobrar_responde_com_o_preco_de_cada_periodo()
    {
        var f = Aberta(new PrecoParaSobrarVM(Venda(), Tabelas));
        f.Formulario!.Valor = "800";
        f.EmDia();
        Assert.Equal("Para sobrarem R$ 800,00, venda por R$ 1.078,05 em março de 2027.", Limpo(f.Resposta));
        Assert.Equal("Hoje, R$ 1.075,06. Em 2033, R$ 1.023,28 (projeção).", Limpo(f.Complemento));
        Assert.Equal(["1.075,06", "1.075,06", "1.075,06", "1.078,05", "1.078,05", "1.060,43", "1.055,61", "1.050,98", "1.046,55", "1.023,28"], Linha(f, "Preço de venda"));
        f.Periodo = "2033";
        Assert.Equal("Para sobrarem R$ 800,00, venda por R$ 1.023,28 em 2033 (projeção).", Limpo(f.Resposta));
        Assert.Equal("Hoje, R$ 1.075,06.", Limpo(f.Complemento));
        Assert.Equal((1023.28m, 1075.06m), (f.Indicador!.Valor, f.Indicador.Hoje));
    }

    [Fact]
    public void Preco_para_sobrar_mostra_os_dois_precos_do_fabricante()
    {
        var venda = Venda();
        var op = venda.Operacao! with { Papel = PapelDoVendedor.Fabrica };
        venda.Carregar(new(op with { Hoje = op.Hoje with { Ipi = 10 } }, new()));
        var f = Aberta(new PrecoParaSobrarVM(venda, Tabelas));
        f.Formulario!.Valor = "800";
        f.EmDia();
        Assert.Equal(["1.099,19", "1.209,11"], [Linha(f, "Preço de venda")[0], Linha(f, "O comprador paga")[0]]);
        Assert.StartsWith("Hoje, R$ 1.099,19, e o comprador paga R$ 1.209,11 com o que a nota cobra à parte.", Limpo(f.Complemento));
    }

    [Fact]
    public void Preco_para_sobrar_vira_venda_pelo_preco_de_hoje_repassando()
    {
        var venda = Venda();
        venda.Hipoteses.SegurarPreco = true;
        venda.EmDia();
        var f = Aberta(new PrecoParaSobrarVM(venda, Tabelas));
        f.Formulario!.Valor = "800";
        f.Agir();
        Assert.Equal((1075.06m, true), (venda.Operacao!.Valor, venda.Hipoteses.RepassarTudo));
        f.Entrar();
        Assert.Equal("800", f.Formulario.Valor);
    }

    [Fact]
    public void Ferramenta_so_recarrega_quando_a_venda_mudou()
    {
        var venda = Venda();
        var f = Aberta(new PrecoParaSobrarVM(venda, Tabelas));
        f.Formulario!.Valor = "800";
        f.Entrar();
        Assert.Equal("800", f.Formulario.Valor);
        venda.Hipoteses.EmJaneiro = true;
        venda.EmDia();
        f.Entrar();
        Assert.Equal(("800", "2027"), (f.Formulario.Valor, f.Periodo));
        venda.Formulario.Valor = "2.000,00";
        venda.EmDia();
        f.Entrar();
        Assert.Equal("1.488,30", f.Formulario.Valor);
    }

    [Fact]
    public void Campo_errado_deixa_a_ultima_conta_e_diz_o_nome_que_esta_na_tela()
    {
        var f = Aberta(new PrecoParaSobrarVM(Venda(), Tabelas));
        var antes = f.Resposta;
        f.Formulario!.Valor = "mil";
        f.EmDia();
        Assert.Equal((true, antes), (f.Desatualizado, f.Resposta));
        Assert.Equal("Mostrando a última conta certa. Corrija o campo Quero que sobrem.", f.Complemento);
    }

    [Fact]
    public void Produto_sem_conta_na_reforma_responde_so_hoje()
    {
        var f = Aberta(new PrecoParaSobrarVM(Venda("combustivel"), Tabelas));
        Assert.True(f.TemConta);
        Assert.False(f.TemGrafico);
        Assert.StartsWith("Para sobrarem", f.Resposta);
        Assert.EndsWith("hoje.", f.Resposta);
        Assert.Equal(["Hoje"], f.Tabela!.Colunas);
    }

    // Fornecedores.

    private static FornecedoresVM Fornecedores()
    {
        var f = Aberta(new FornecedoresVM(Venda(), Tabelas));
        f.Propostas[0].Preco = "10.000,00";
        f.Propostas[1].Preco = "9.000,00";
        f.EmDia();
        return f;
    }

    [Fact]
    public void Fornecedores_comecam_com_duas_propostas_pelo_preco_da_venda()
    {
        var f = Aberta(new FornecedoresVM(Venda(), Tabelas));
        Assert.Equal([("A", RegimeVendedor.LucroReal, "1.000,00", "18,00"), ("B", RegimeVendedor.SimplesNacional, "1.000,00", "18,00")],
            f.Propostas.Select(p => (p.Letra, p.Regime, p.Preco, p.Icms)));
        Assert.Equal((TipoComprador.LucroReal, true), (f.Comprador, f.Revende));
    }

    [Fact]
    public void Fornecedores_dizem_o_mais_barato_e_o_preco_que_empata()
    {
        var f = Fornecedores();
        Assert.Equal("Em março de 2027, a proposta A sai mais barata: R$ 7.420,81 depois do crédito, contra R$ 8.682,92.", Limpo(f.Resposta));
        Assert.Equal("Para empatar, a B teria de vender por R$ 7.691,80. A B está no Simples: o crédito de CBS e IBS dela é só o que ela pagou dentro do DAS, bem menos que a alíquota cheia. Em todos os períodos, a proposta A tem o menor custo.", Limpo(f.Complemento));
        Assert.Equal(["7.441,50", "7.420,81"], [Linha(f, "Custo da A")[0], Linha(f, "Custo da A")[3]]);
        f.Propostas[1].PorFora = true;
        f.EmDia();
        // Por fora do DAS, o crédito é o da alíquota cheia, e não há o que explicar.
        Assert.DoesNotContain("está no Simples", f.Complemento, StringComparison.Ordinal);
        // 9.000,00 menos o crédito de 1.051,38. Em 10.000,00, o motor dá 8.831,79.
        Assert.Equal("7.948,62", Linha(f, "Custo da B")[3]);
    }

    [Fact]
    public void Fornecedores_aceitam_de_duas_a_quatro_propostas_e_o_nome_de_cada_uma()
    {
        var f = Fornecedores();
        Assert.False(f.PodeTirar);
        f.Adicionar();
        f.Adicionar();
        Assert.Equal((false, true, 4), (f.PodeAdicionar, f.PodeTirar, f.Propostas.Count));
        f.Tirar(f.Propostas[0]);
        Assert.Equal("ABC", string.Concat(f.Propostas.Select(p => p.Letra)));
        f.Propostas[0].Nome = "Distribuidora Sul";
        f.EmDia();
        Assert.Contains(f.Tabela!.Linhas, l => l.Titulo == "Custo da Distribuidora Sul");
    }

    [Fact]
    public void Fornecedor_do_Simples_acima_do_sublimite_nao_tem_conta()
    {
        var f = Fornecedores();
        f.Propostas[1].Receita12Meses = "4.000.000,00";
        f.EmDia();
        Assert.True(f.Desatualizado);
        Assert.Equal("Acima de R$ 3.600.000,00, o ICMS sai do DAS, e esta conta não cobre.", f.Propostas[1].Erros["Receita12Meses"]);
        Assert.EndsWith("Corrija o campo Receita em 12 meses da B.", f.Complemento);
    }

    [Fact]
    public void Propostas_iguais_empatam()
    {
        var f = Fornecedores();
        (f.Propostas[1].Regime, f.Propostas[1].Preco) = (RegimeVendedor.LucroReal, "10.000,00");
        f.EmDia();
        Assert.Equal("Em março de 2027, as propostas A e B custam o mesmo: R$ 7.420,81 depois do crédito.", Limpo(f.Resposta));
        Assert.Equal("Em todos os períodos, A e B empatam no menor custo.", f.Complemento);
    }

    // Simples.

    private static SimplesVM Simples(string compras = "40.000,00")
    {
        var f = Aberta(new SimplesVM(Venda(), Tabelas));
        (f.Compras, f.Icms) = (compras, "18");
        f.EmDia();
        return f;
    }

    [Fact]
    public void Simples_compara_dentro_e_fora_do_DAS()
    {
        var f = Simples();
        Assert.Equal("Fora do DAS você pagaria R$ 962,73 a mais por mês em março de 2027, se o fornecedor mantiver o preço.", Limpo(f.Resposta));
        Assert.StartsWith("Seus clientes que são empresa ganhariam até R$ 4.079,47 de crédito por mês.", Limpo(f.Complemento));
        Assert.Equal(["557,22", "4.636,69", "3.116,74", "1.519,95", "+962,73"], new[] { "CBS e IBS no DAS", "CBS e IBS das vendas", "Crédito das compras", "A pagar por fora", "Por fora menos no DAS" }.Select(l => Linha(f, l)[0]));
        Assert.Equal("DAS", f.Indicador!.Referencia.NaLinha);
        f.ParteParaEmpresas = "50";
        f.EmDia();
        Assert.Contains("até R$ 2.039,74 de crédito", Limpo(f.Complemento));
    }

    [Fact]
    public void Simples_diz_quando_sair_do_DAS_custa_menos()
    {
        var f = Simples("45.000,00");
        f.Periodo = "2033";
        Assert.Equal("Fora do DAS você pagaria R$ 670,55 a menos por mês em 2033 (projeção), se o fornecedor mantiver o preço.", Limpo(f.Resposta));
    }

    [Fact]
    public void Simples_conclui_com_o_reajuste_que_cobre_a_diferenca()
    {
        // Arrange
        var f = Simples("30.000,00");

        // Assert
        Assert.Contains("Estimativa: subir o preço para empresas em 4,12% cobre a diferença, e elas aceitam até 9,24% sem perder.", Limpo(f.Complemento));
        Assert.Equal(("4,12%", "9,24%"), (Linha(f, "Reajuste que empata (estimativa)")[0], Linha(f, "Reajuste máximo do cliente (estimativa)")[0]));
    }

    [Fact]
    public void Simples_sem_venda_para_empresa_nao_mostra_credito_nem_reajuste()
    {
        // Arrange
        var f = Simples("30.000,00");

        // Act
        f.ParteParaEmpresas = "0";
        f.EmDia();

        // Assert
        Assert.DoesNotContain("Estimativa", f.Complemento);
        Assert.DoesNotContain("Seus clientes", f.Complemento);
        Assert.Equal("0,00", Linha(f, "Crédito a mais dos clientes")[0]);
        Assert.DoesNotContain(f.Tabela!.Linhas, l => l.Titulo.StartsWith("Reajuste", StringComparison.Ordinal));
    }

    [Fact]
    public void Simples_acima_do_sublimite_avisa_e_nao_calcula()
    {
        var f = Simples();
        f.Receita12Meses = "4.000.000,00";
        f.EmDia();
        Assert.False(f.TemConta);
        Assert.StartsWith("Acima de R$ 3.600.000,00", Limpo(f.Resposta));
    }

    // Comparar.

    private static CompararVM Comparar()
    {
        var f = Aberta(new CompararVM(Venda(), Tabelas));
        f.Formulario!.Vendedor = RegimeVendedor.LucroPresumido;
        f.EmDia();
        return f;
    }

    [Fact]
    public void Comparar_comeca_igual_e_mostra_so_o_que_mudou()
    {
        var f = Aberta(new CompararVM(Venda(), Tabelas));
        Assert.Equal("B ainda é igual a A.", f.Resposta);
        Assert.Empty(f.Mudancas);
        f = Comparar();
        Assert.Equal(["Quem vende: Lucro Real em A, Lucro Presumido em B"], f.Mudancas.Select(m => m.ToString()));
        Assert.Equal("Sobre esta venda, hoje B tem R$ 45,92 a menos de tributos que A, antes dos créditos das compras. Em março de 2027 passa a ter R$ 15,98 a mais.", Limpo(f.Resposta));
        Assert.Equal(["−45,92", "+15,98", "+12,82"], [Linha(f, "B menos A")[0], Linha(f, "B menos A")[3], Linha(f, "B menos A")[^1]]);
        Assert.Equal(["0,00", "+61,90"], [Linha(f, "Preço, B menos A")[0], Linha(f, "Preço, B menos A")[3]]);
    }

    [Fact]
    public void Comparar_com_as_compras_abate_o_credito_de_quem_tem_direito()
    {
        // Arrange
        var f = Aberta(new CompararVM(Venda(), Tabelas));
        f.Formulario!.Vendedor = RegimeVendedor.SimplesNacional;

        // Act
        f.Formulario.Compras!.Valor = "600,00";
        f.EmDia();

        // Assert
        Assert.StartsWith("Sobre esta venda, com R$ 600,00 em compras e o preço do fornecedor mantido, hoje B tem R$ 67,11 a menos de tributos a pagar que A.", Limpo(f.Resposta));
        Assert.DoesNotContain("antes dos créditos", f.Resposta);
        Assert.Equal(("102,34", "35,23"), (Linha(f, "A pagar em A")[0], Linha(f, "A pagar em B")[0]));
        Assert.Equal(("153,51", "0,00"), (Linha(f, "Crédito das compras em A")[0], Linha(f, "Crédito das compras em B")[0]));
        Assert.Contains("Crédito só das compras informadas", f.Csv());
        Assert.All(["quem está no Simples", "bebidas no atacado", "energia, aluguel e máquinas"], fica => Assert.Contains(fica, f.Limite));
    }

    [Theory]
    [InlineData(RegimeVendedor.SimplesNacional)]
    [InlineData(RegimeVendedor.LucroPresumido)]
    public void Na_planilha_de_Comparar_as_linhas_das_compras_vao_para_o_fim(RegimeVendedor regime)
    {
        // Arrange: quem lê a planilha tem de achar o que já saía no mesmo lugar, com o mesmo nome e o mesmo número.
        var f = Aberta(new CompararVM(Venda(), Tabelas));
        f.Formulario!.Vendedor = regime;
        f.EmDia();
        static string[] Linhas(FerramentaVM f) => f.Csv().Split("\r\n\r\n")[0].Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        var antes = Linhas(f);

        // Act
        f.Formulario.Compras!.Valor = "600,00";
        f.EmDia();

        // Assert
        var depois = Linhas(f);
        Assert.Equal(antes, depois.Take(antes.Length));
        var novas = depois.Skip(antes.Length).Select(l => l.Split(';')[1]).Where(i => !i.StartsWith("Saldo", StringComparison.Ordinal)).Distinct().ToList();
        Assert.Equal(["Crédito das compras em A", "Crédito das compras em B", "A pagar em A", "A pagar em B", "B menos A, a pagar"], novas.Take(5));
        Assert.Equal(2, novas.Skip(5).Count(i => i.StartsWith("Sobra em ", StringComparison.Ordinal) && i.EndsWith(", sem descontar as compras", StringComparison.Ordinal)));
    }

    [Fact]
    public void Comparar_mostra_o_saldo_credor_em_linha_separada()
    {
        // Arrange
        var f = Aberta(new CompararVM(Venda(), Tabelas));
        f.Formulario!.Vendedor = RegimeVendedor.SimplesNacional;

        // Act
        f.Formulario.Compras!.Valor = "1.100,00";
        f.EmDia();

        // Assert: a frase é do período na tela, março de 2027, e não de hoje, quando o saldo de ICMS é de R$ 18,00.
        Assert.Contains("saldo credor de R$ 17,50 de ICMS", Limpo(f.Complemento));
        Assert.NotEqual("0,00", Linha(f, "Saldo credor em A")[0]);
    }

    [Fact]
    public void Compra_que_nao_da_para_ler_fica_fora_da_conta_com_o_nome_do_campo()
    {
        // Arrange
        var f = Aberta(new CompararVM(Venda(), Tabelas));

        // Act
        f.Formulario!.Compras!.Valor = "mil";
        f.EmDia();

        // Assert
        Assert.True(f.Desatualizado);
        Assert.EndsWith("Corrija o campo Compras.", f.Complemento);
    }

    /// <summary>O relato: a tela dizia R$ 183,95, somando IRPJ, CSLL e CPP só do lado do Simples.</summary>
    [Fact]
    public void Comparar_com_o_Simples_separa_o_que_so_o_DAS_traz()
    {
        // Arrange
        var f = Aberta(new CompararVM(Venda(), Tabelas));

        // Act
        f.Formulario!.Vendedor = RegimeVendedor.SimplesNacional;
        f.EmDia();

        // Assert
        Assert.StartsWith("Sobre esta venda, hoje B tem R$ 220,62 a menos de tributos que A, antes dos créditos das compras.", Limpo(f.Resposta));
        Assert.Equal(("255,85", "35,23"), (Linha(f, "Impostos sobre a venda em A")[0], Linha(f, "Impostos sobre a venda em B")[0]));
        Assert.Equal(("não calculado", "36,67"), (Linha(f, "Só no DAS: IRPJ, CSLL e CPP em A")[0], Linha(f, "Só no DAS: IRPJ, CSLL e CPP em B")[0]));
        Assert.Contains("créditos das compras", f.Limite);
        Assert.Contains(";Só no DAS: IRPJ, CSLL e CPP em A;não calculado;;", f.Csv());
    }

    /// <summary>Quem leva os números para fora da tela leva junto o que a diferença não vê.</summary>
    [Fact]
    public void Comparar_com_outro_regime_leva_a_ressalva_na_planilha_e_nas_copias()
    {
        // Arrange
        const string Ressalva = "A diferença é só sobre a venda, antes dos créditos das compras.";
        var f = Comparar();

        // Act
        string[] saidas = [f.Csv(), f.TabelaParaColar(), f.ContaParaColar()];

        // Assert
        Assert.All(saidas, s => Assert.EndsWith($"\r\n\r\n{Ressalva}\r\n", s));
    }

    [Fact]
    public void Comparar_mostra_o_credito_e_o_custo_de_quem_compra_no_fim_da_planilha()
    {
        // Arrange
        var f = Aberta(new CompararVM(Venda(), Tabelas));
        f.Formulario!.Comprador = TipoComprador.LucroReal;

        // Act
        f.Formulario.Vendedor = RegimeVendedor.LucroPresumido;
        f.EmDia();

        // Assert
        // O comprador de A é o do exemplo, consumidor final: o custo dele é o preço. Em B, na reforma, o crédito abate.
        Assert.Equal(Linha(f, "Preço final em A"), Linha(f, "Custo de quem compra em A"));
        Assert.NotEqual(Linha(f, "Preço final em B")[^1], Linha(f, "Custo de quem compra em B")[^1]);
        var itens = f.Csv().Split("\r\n\r\n")[0].Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(l => l.Split(';')[1]).ToList();
        var primeiraDoComprador = itens.FindIndex(i => i.Contains("quem compra", StringComparison.Ordinal));
        Assert.All(itens.Skip(primeiraDoComprador), i => Assert.Contains("quem compra", i));
    }

    [Theory]
    [InlineData(RegimeVendedor.LucroReal)]
    [InlineData(RegimeVendedor.SimplesNacional)]
    public void Comparar_so_com_a_revenda_trocada_em_B_guarda_a_resposta_e_deixa_salvar(RegimeVendedor regime)
    {
        // Arrange: refrigerante, em que atacado e varejo pagam diferente.
        var caso = ArquivoDeCaso.Ler(Exemplo.Ler("mercadoria"), Tabelas)!;
        var venda = new SimuladorVM(Tabelas);
        Assert.True(venda.Abrir(ArquivoDeCaso.Escrever(caso with { Operacao = caso.Operacao with { Produto = "22021000" } })));
        venda.Formulario.Vendedor = regime;
        venda.EmDia();
        var f = Aberta(new CompararVM(venda, Tabelas));

        // Act
        f.Formulario!.RevendaEscolhida = EscolhaDaRevenda.Varejo;
        f.EmDia();
        venda.Formulario.Valor = "2.000,00";
        venda.EmDia();
        f.Entrar();

        // Assert
        Assert.Equal(EscolhaDaRevenda.Varejo, f.Formulario.RevendaEscolhida);
        Assert.Contains("Atacado ou varejo: não sei em A, varejo em B", f.Mudancas.Select(m => m.ToString()));
        Assert.NotEqual("B ainda é igual a A.", f.Resposta);
        Assert.True(f.FaltaSalvar);
    }

    [Fact]
    public void Comparar_no_mesmo_regime_sai_sem_ressalva()
    {
        // Arrange
        var f = Aberta(new CompararVM(Venda(), Tabelas));
        f.Formulario!.Valor = "2.000,00";
        f.EmDia();

        // Act
        string[] saidas = [f.Csv(), f.TabelaParaColar(), f.ContaParaColar()];

        // Assert
        Assert.All(saidas, s => Assert.DoesNotContain("créditos das compras", s));
    }

    [Fact]
    public void B_fica_quando_a_pessoa_ja_mexeu_nele_e_segue_A_quando_nao()
    {
        var venda = Venda();
        var f = Aberta(new CompararVM(venda, Tabelas));
        venda.Formulario.Valor = "2.000,00";
        venda.EmDia();
        f.Entrar();
        Assert.Equal("2.000,00", f.Formulario!.Valor);
        f.Formulario.Vendedor = RegimeVendedor.LucroPresumido;
        venda.Formulario.Valor = "3.000,00";
        venda.EmDia();
        f.Entrar();
        Assert.Equal(("2.000,00", 2), (f.Formulario.Valor, f.Mudancas.Count));
        f.Agir();
        Assert.Equal(("3.000,00", 0), (f.Formulario.Valor, f.Mudancas.Count));
    }

    [Fact]
    public void Hipotese_de_B_nao_mexe_em_A_e_o_inicio_da_cobranca_e_o_de_A()
    {
        var venda = Venda();
        var f = Aberta(new CompararVM(venda, Tabelas));
        f.Hipoteses.NovosFora = true;
        f.EmDia();
        Assert.True(venda.Hipoteses.NovosDentro);
        Assert.Single(f.Mudancas);
        Assert.False(f.Hipoteses.EscolheOInicio);
        venda.Hipoteses.EmJaneiro = true;
        venda.EmDia();
        f.Entrar();
        Assert.Equal("2027", f.Periodo);
        Assert.Single(f.Mudancas);
    }

    // Comum às quatro.

    public static TheoryData<string> Todas => ["preco", "fornecedores", "simples", "comparar"];

    private static FerramentaVM Uma(string qual)
    {
        if (qual == "preco")
        {
            return Aberta(new PrecoParaSobrarVM(Venda(), Tabelas));
        }
        return qual switch { "fornecedores" => Fornecedores(), "simples" => Simples(), _ => Comparar() };
    }

    [Theory]
    [MemberData(nameof(Todas))]
    public void Todo_numero_da_tabela_abre_a_conta_dele(string qual)
    {
        var f = Uma(qual);
        var q = f.Tabela!;
        for (var l = 0; l < q.Linhas.Count; l++)
        {
            for (var c = 0; c < q.Colunas.Count; c++)
            {
                if (q.Linhas[l].Titulo == "Situação")
                {
                    continue;
                }
                var conta = q.Conta(l, c);
                Assert.True(conta is not null, $"{q.Linhas[l].Titulo}, {q.Colunas[c]}");
                f.AbrirConta(conta);
                Assert.Contains(f.Memoria, m => m.Id == f.LinhaDaConta);
                var valor = f.Memoria.First(m => m.Id == f.LinhaDaConta).Valor;
                if (!q.Linhas[l].Titulo.Contains("menos", StringComparison.Ordinal) && q.Linhas[l].IdsDaMemoria.Count == 1)
                {
                    Assert.Equal(q.Linhas[l].Celulas[c].TrimEnd('%'), Limpo(valor).Replace("R$ ", "").TrimEnd('%'));
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Todas))]
    public void Planilha_e_copia_tem_todos_os_numeros(string qual)
    {
        var f = Uma(qual);
        // Depois da linha em branco vem a ressalva, quando há.
        var linhas = f.Csv().Split("\r\n\r\n")[0].Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("período;item;valor;unidade;situação", linhas[0]);
        Assert.All(linhas.Skip(1), l =>
        {
            Assert.Equal(5, l.Split(';').Length);
            Assert.Matches(@"^-?\d+,\d+$", l.Split(';')[2]);
        });
        Assert.Contains(f.Tabela!.Linhas[0].Titulo, f.TabelaParaColar());
        Assert.Contains(" = ", f.ContaParaColar());
    }

    [Theory]
    [MemberData(nameof(Todas))]
    public void Toda_ferramenta_diz_o_que_nao_ve(string qual) => Assert.True(Uma(qual).Limite.Length > 20);

    [Theory]
    [InlineData("Tigela", "Tigela")]
    [InlineData("=1+1", "'=1+1")]
    [InlineData(" @soma", "'@soma")]
    [InlineData("\"=1+1\"", "\"\"\"=1+1\"\"\"")]
    [InlineData("Tubo 2\" ; curto", "\"Tubo 2\"\" , curto\"")]
    [InlineData("Um\r\n=2", "Um  =2")]
    public void O_nome_nao_vira_formula_nem_muda_de_coluna(string nome, string celula) =>
        Assert.Equal(celula, FerramentaVM.ParaCelula(nome));
}
