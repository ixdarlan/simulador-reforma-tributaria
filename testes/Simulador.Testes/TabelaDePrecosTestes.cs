using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Testes;

public class TabelaDePrecosTestes
{
    private const string Lista = "Produto;NCM;Preço unitário;ICMS\nPanela;7323.93.00;59,90;18\nArroz;1006.30.21;29,90;7";

    private static Operacao Loja() => Casos.Mercadoria() with { Vendedor = RegimeVendedor.LucroPresumido };

    private static TabelaDePrecos Calcular(string lista, Operacao? modelo = null, bool em90 = false, IReadOnlyDictionary<int, string>? escolhas = null) =>
        TabelaDePrecos.Calcular(ListaDePrecos.Ler(lista).Produtos, modelo ?? Loja(), new Hipoteses(), em90, Casos.Tabelas, Casos.Tabelas.Busca, escolhas);

    private static decimal Preco(LinhaDePreco linha, string periodo) => linha.Precos.Single(p => p.Periodo == periodo).Preco;

    [Fact]
    public void Le_nome_codigo_preco_unitario_e_icms()
    {
        var (produtos, avisos) = ListaDePrecos.Ler(Lista);

        Assert.Equal(
            [new ProdutoDaLista("Panela", "73239300", 59.90m, 18), new ProdutoDaLista("Arroz", "10063021", 29.90m, 7)],
            produtos);
        Assert.Empty(avisos);
    }

    [Fact]
    public void Entre_preco_de_custo_e_de_venda_vale_o_de_venda()
    {
        var (produtos, avisos) = ListaDePrecos.Ler("Produto;NCM;Preço de custo;Preço de venda\nPanela;73239300;30,00;59,90");

        Assert.Equal(59.90m, Assert.Single(produtos).Preco);
        Assert.Contains("Preço de venda", Assert.Single(avisos), StringComparison.Ordinal);
    }

    [Fact]
    public void Icms_em_fracao_como_o_excel_guarda_e_lido_como_por_cento()
    {
        var (produtos, avisos) = ListaDePrecos.Ler("Produto;NCM;Preço;ICMS\nPanela;73239300;59,90;0,18");

        Assert.Equal(18m, Assert.Single(produtos).Icms);
        Assert.Contains("fração", Assert.Single(avisos), StringComparison.Ordinal);
    }

    [Fact]
    public void Icms_absurdo_junto_de_uma_fracao_nao_derruba_a_leitura()
    {
        var (produtos, _) = ListaDePrecos.Ler("Produto;NCM;Preço;ICMS\nPanela;73239300;59,90;0,18\nArroz;10063021;29,90;-79.228.162.514.264.337.593.543.950.335");

        Assert.Equal(18m, produtos[0].Icms);
        Assert.True(produtos[1].IcmsIlegivel);
    }

    [Theory]
    [InlineData("1.000.000.000,00")]
    [InlineData("79.228.162.514.264.337.593.543.950.335")]
    public void Preco_acima_do_que_o_programa_calcula_fica_sem_preco_novo(string preco)
    {
        var linha = Assert.Single(Calcular($"Produto;NCM;Preço\nPanela;73239300;{preco}", em90: true).Linhas);

        Assert.Equal("O programa calcula preços de até R$ 999.999.999,99.", linha.Motivo);
        Assert.Empty(linha.Precos);
    }

    [Fact]
    public void O_maior_preco_aceito_e_calculado()
    {
        var linha = Assert.Single(Calcular("Produto;NCM;Preço\nPanela;73239300;999.999.999,99", em90: true).Linhas);

        Assert.Equal("", linha.Motivo);
    }

    [Theory]
    [InlineData("Produto;NCM;Qtd;Valor\nPanela;73239300;100;5.990,00")]
    [InlineData("Produto;NCM;Quantidade;Valor de venda\nPanela;73239300;100;5.990,00")]
    [InlineData("Produto;NCM;Estoque;Valor\nPanela;73239300;100;5.990,00")]
    [InlineData("Produto;NCM;Valor vendido\nPanela;73239300;5.990,00")]
    [InlineData("Panela;73239300;100;5.990,00")]
    public void Coluna_que_pode_ser_o_total_da_linha_nao_vira_preco_de_etiqueta(string lista)
    {
        var (produtos, avisos) = ListaDePrecos.Ler(lista);

        Assert.Empty(produtos);
        Assert.Single(avisos);
    }

    [Theory]
    [InlineData("Produto;NCM;Qtd;Valor unitário\nPanela;73239300;100;59,90")]
    [InlineData("Produto;NCM;Qtd;Preço\nPanela;73239300;100;59,90")]
    [InlineData("Produto;NCM;Qtd;Valor;Preço unitário\nPanela;73239300;100;5.990,00;59,90")]
    [InlineData("Produto;NCM;Valor de venda;Preço\nPanela;73239300;5.990,00;59,90")]
    public void O_preco_de_uma_unidade_vence_as_outras_colunas_de_dinheiro(string lista) =>
        Assert.Equal(59.90m, Assert.Single(ListaDePrecos.Ler(lista).Produtos).Preco);

    [Theory]
    [InlineData("2027-03")]
    [InlineData("")]
    public void Periodo_que_a_tabela_nao_tem_imprime_o_primeiro(string periodo)
    {
        // Com a cobrança desde janeiro, os períodos começam em "2027".
        var tabela = TabelaDePrecos.Calcular(ListaDePrecos.Ler(Lista).Produtos, Loja(), new Hipoteses { InicioDaCobranca = Hipoteses.Janeiro }, false,
            Casos.Tabelas, Casos.Tabelas.Busca);

        Assert.Equal(["Hoje", "2027"], tabela.Folha(periodo).Colunas);
    }

    [Fact]
    public void Lista_so_com_preco_de_custo_nao_vira_preco_de_venda()
    {
        var (produtos, avisos) = ListaDePrecos.Ler("Produto;NCM;Preço de custo\nPanela;73239300;30,00");

        Assert.Empty(produtos);
        Assert.Contains("preço de venda", Assert.Single(avisos), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("73239300", 59.90, 18, 63.77, 60.54)]
    [InlineData("10063021", 29.90, 7, 29.90, 27.81)]
    public void Repassando_o_imposto_da_o_preco_de_cada_periodo(string ncm, decimal hoje, decimal icms, decimal em2027, decimal em2033)
    {
        var tabela = Calcular($"Produto;NCM;Preço;ICMS\nItem;{ncm};{hoje:0.00};{icms}".Replace('.', ','));

        var linha = Assert.Single(tabela.Linhas);
        Assert.Equal(em2027, Preco(linha, "2027-03"));
        Assert.Equal(em2033, Preco(linha, "2033"));
        Assert.Equal("", linha.Motivo);
    }

    [Fact]
    public void Cada_preco_abre_a_conta_dele()
    {
        var linha = Calcular(Lista).Linhas[0];

        Assert.All(linha.Precos, p =>
        {
            Assert.Equal(p.Preco, p.Conta.PrecoFinal);
            Assert.NotEmpty(p.Conta.Memoria);
        });
        Assert.Equal(59.90m, linha.Hoje!.PrecoFinal);
    }

    [Fact]
    public void Periodo_de_teste_nao_vira_coluna()
    {
        var tabela = Calcular(Lista);

        Assert.DoesNotContain("2026", tabela.Periodos);
        Assert.Equal(tabela.Periodos, tabela.Linhas[0].Precos.Select(p => p.Periodo));
    }

    [Fact]
    public void Sem_icms_na_lista_vale_o_da_venda_aberta()
    {
        var sem = Calcular("Produto;NCM;Preço\nPanela;73239300;59,90").Linhas[0];

        Assert.Equal(60.54m, Preco(sem, "2033"));
    }

    [Theory]
    [InlineData("Panela;;59,90", "Sem NCM.")]
    [InlineData("Panela;00000000;59,90", "Esse NCM não existe.")]
    [InlineData("Panela;73239300;", "Sem preço na lista.")]
    [InlineData("Panela;73239300;zero", "Sem preço na lista.")]
    [InlineData("Conserto;1.1002.20.00;59,90", "É um serviço: esta tabela é só de mercadorias. Use Uma venda.")]
    public void O_que_fica_fora_da_conta_aparece_com_o_motivo(string linha, string motivo)
    {
        var resultado = Assert.Single(Calcular("Produto;NCM;Preço\n" + linha).Linhas);

        Assert.Equal(motivo, resultado.Motivo);
        Assert.Empty(resultado.Precos);
    }

    [Fact]
    public void Ncm_com_mais_de_uma_regra_pede_a_escolha_e_calcula_depois_dela()
    {
        const string lista = "Produto;NCM;Preço\nAbsorvente;9619.00.00;50,00";
        var sem = Calcular(lista).Linhas[0];
        var chave = ClassificacaoEmLote.Chave(sem.Classificado.Opcoes[0]);

        var com = Calcular(lista, escolhas: new Dictionary<int, string> { [0] = chave }).Linhas[0];

        Assert.Equal($"Este NCM tem {sem.Classificado.Opcoes.Count} regras: escolha qual é.", sem.Motivo);
        Assert.Equal("", com.Motivo);
        Assert.NotEmpty(com.Precos);
    }

    [Fact]
    public void Monofasico_na_loja_e_venda_no_varejo_e_nao_pergunta()
    {
        var linha = Calcular("Produto;NCM;Preço\nCreme dental;3306.10.00;8,00").Linhas[0];

        Assert.Equal("", linha.Motivo);
    }

    [Fact]
    public void Terminar_em_90_sobe_o_preco_e_diz_quanto_muda_na_sobra()
    {
        var linha = Calcular(Lista, em90: true).Linhas[0];

        var marco = linha.Precos.Single(p => p.Periodo == "2027-03");
        Assert.Equal(63.90m, marco.Preco);
        Assert.Equal(63.90m, marco.Conta.PrecoFinal);
        Assert.Equal(marco.Conta.PrecoLiquido - linha.Hoje!.PrecoLiquido, marco.MudancaNaSobra);
        Assert.True(marco.MudancaNaSobra > 0);
    }

    [Theory]
    [InlineData(29.90, 29.90)]
    [InlineData(29.91, 30.90)]
    [InlineData(27.81, 27.90)]
    [InlineData(0.50, 0.90)]
    public void O_final_90_e_o_primeiro_preco_que_nao_fica_abaixo(decimal preco, decimal esperado) =>
        Assert.Equal(esperado, TabelaDePrecos.TerminarEm90(preco));

    [Fact]
    public void O_csv_traz_cada_periodo_marca_a_projecao_e_diz_o_motivo()
    {
        var csv = Calcular(Lista + "\n=1+1;;10,00;").Csv("24/12/2026").Split("\r\n");

        Assert.StartsWith("produto;NCM;preço hoje;ICMS (%);preço em ", csv[0], StringComparison.Ordinal);
        Assert.Contains("preço em 2033 (projeção);sobra muda em 2033", csv[0], StringComparison.Ordinal);
        Assert.EndsWith(";situação;tabelas de", csv[0], StringComparison.Ordinal);
        Assert.StartsWith("Panela;7323.93.00;59,90;18;", csv[1], StringComparison.Ordinal);
        Assert.Contains(";63,77;0,00;", csv[1], StringComparison.Ordinal);
        Assert.StartsWith("'=1+1;", csv[3], StringComparison.Ordinal);
        Assert.Contains("Sem preço novo: Sem NCM.", csv[3], StringComparison.Ordinal);
        Assert.Contains(csv, l => l.Contains("projeção", StringComparison.Ordinal) && l.Contains("2029", StringComparison.Ordinal));
    }

    [Fact]
    public void A_folha_para_imprimir_tem_o_periodo_pedido_e_avisa_da_projecao()
    {
        var tabela = Calcular(Lista + "\nSem código;;10,00;");

        var folha = tabela.Folha("2033");

        Assert.Equal(["Hoje", "2033 (projeção)"], folha.Colunas);
        Assert.Equal("Panela", folha.Linhas[0].Titulo);
        Assert.Equal(["59,90", "60,54"], folha.Linhas[0].Celulas);
        Assert.Equal(["10,00", "sem preço novo"], folha.Linhas[2].Celulas);
        Assert.Contains("projeção", folha.Complemento, StringComparison.Ordinal);
    }
}
