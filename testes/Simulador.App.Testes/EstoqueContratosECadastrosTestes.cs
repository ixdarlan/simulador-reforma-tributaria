using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Simulador.App.Base;
using Simulador.App.Controles;
using Simulador.App.Paginas;
using Simulador.App.Telas;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.App.Testes;

/// <summary>As três páginas da 2.5.0 na janela de verdade.</summary>
public sealed class EstoqueContratosECadastrosTestes
{
    private const string Estoque = "Item\tNCM\tCusto\tAlíquota\nPanela\t7323.93.00\t100.000,00\t9,25\nCopo\t3924.10.00\t20.000,00\t0";

    private static void Clicar(ButtonBase botao)
    {
        botao.RaiseEvent(new(ButtonBase.ClickEvent));
        Palco.Assentar();
    }

    private static ResultadoDaFerramenta Resultado(JanelaPrincipal janela) => Palco.Dentro<ResultadoDaFerramenta>(janela.Conteudo).Single();

    private static void NaLoja(JanelaVM vm, Pagina pagina)
    {
        vm.Arquivo.Abrir(Exemplo.Loja);
        vm.IrAPagina(pagina);
        Palco.Assentar();
    }

    private static string Limpo(string texto) => texto.Replace("\u2060", "").Replace('\u00A0', ' ');

    private static string Resposta(JanelaVM vm) => Limpo(vm.Resposta);

    private static void EmDia(JanelaVM vm)
    {
        vm.Ferramenta!.Calcular();
        Palco.Assentar();
    }

    private static GruposVM ComContrato(JanelaVM vm, JanelaPrincipal janela)
    {
        NaLoja(vm, Pagina.Contratos);
        Assert.Equal("Falta um contrato.", Resposta(vm));
        Clicar(Resultado(janela).Convite);
        var k = vm.Empresa.Contratos;
        (k.Nome, k.Formulario.Valor) = ("Manutenção", "10.000,00");
        EmDia(vm);
        return k;
    }

    [Fact]
    public void Estoque_pelo_total_e_item_por_item() => Palco.Abrir(1280, (vm, janela) =>
    {
        NaLoja(vm, Pagina.Estoque);
        var entrada = Palco.Dentro<EntradaDoEstoque>(janela.Conteudo).Single();
        Assert.True(entrada.Total.IsVisible);
        entrada.CampoEstoque.Text = "120.000,00";
        EmDia(vm);
        Assert.Equal("O estoque de 28/02/2027 dá R$ 11.100,00 de crédito, em 12 parcelas de R$ 925,00.", Resposta(vm));
        Assert.Equal("2 linhas, R$ 120.000,00.", Limpo(vm.Empresa.ColarEstoque(Estoque)));
        EmDia(vm);
        Assert.False(entrada.Total.IsVisible);
        Assert.Equal("2 itens, R$ 100.000,00 com direito ao crédito. 1 fora.", Limpo(entrada.Resumo.Text));
        Assert.StartsWith("O estoque de 28/02/2027 dá R$ 9.249,96", Resposta(vm));
        var marcas = Palco.Dentro<CheckBox>(entrada.Itens).ToList();
        Assert.Equal([true, false], marcas.Select(m => m.IsChecked));
        marcas[1].IsChecked = true;
        EmDia(vm);
        Assert.StartsWith("O estoque de 28/02/2027 dá R$ 11.100,00", Resposta(vm));
        Clicar(entrada.BotaoTotal);
        EmDia(vm);
        Assert.Equal((true, "120.000,00"), (entrada.Total.IsVisible, entrada.CampoEstoque.Text));
        // Texto que não é uma lista não apaga nada.
        Assert.StartsWith("Copie as linhas", vm.Empresa.ColarEstoque(""));
        Assert.Equal("120.000,00", vm.Empresa.Estoque);
    });

    [Fact]
    public void Mes_do_pedido_segue_a_cobranca_ate_a_pessoa_escolher_e_desfaz() => Palco.Abrir(1280, (vm, janela) =>
    {
        // Arrange
        NaLoja(vm, Pagina.Estoque);
        ComboBox Lista() => Palco.Dentro<EntradaDoEstoque>(janela.Conteudo).Single().MesDoPedido;
        string Mostrado() => ((Opcao<int>)Lista().SelectedItem).Nome;
        bool Gravado() => vm.Empresa.ParaSalvar().Contains("apropriacaoDoEstoque", StringComparison.Ordinal);
        Assert.Equal(("Mês do pedido do crédito do estoque", 7), (AutomationProperties.GetName(Lista()), Lista().Items.Count));
        Assert.Equal((0, "Primeiro mês de cobrança", false), ((int)Lista().SelectedValue, Mostrado(), Gravado()));
        Assert.StartsWith("Mês suposto: março de 2027.", vm.Empresa.NotaDoPedido, StringComparison.Ordinal);
        vm.Empresa.Hipoteses.EmJaneiro = true;
        EmDia(vm);
        Assert.Equal((0, "Primeiro mês de cobrança", false), ((int)Lista().SelectedValue, Mostrado(), Gravado()));
        Assert.StartsWith("Mês suposto: janeiro de 2027.", vm.Empresa.NotaDoPedido, StringComparison.Ordinal);
        vm.Empresa.Hipoteses.EmMarco = true;
        EmDia(vm);
        var antes = vm.Empresa.ParaSalvar();

        // Act
        Lista().SelectedValue = 6;
        EmDia(vm);

        // Assert
        Assert.Contains("\"apropriacaoDoEstoque\": \"2027-06-01\"", vm.Empresa.ParaSalvar());
        Assert.Contains("6 em 2028", Limpo(vm.Ferramenta!.Complemento));
        vm.Desfazer();
        Palco.Assentar();
        Assert.Equal(antes, vm.Empresa.ParaSalvar());
        Assert.Equal(0, (int)Lista().SelectedValue);
    });

    /// <summary>O mês que o automático já mostra também é uma escolha: não acompanha a hipótese depois.</summary>
    [Fact]
    public void Marco_escolhido_fica_quando_a_cobranca_muda_e_da_para_voltar_ao_automatico() => Palco.Abrir(1280, (vm, janela) =>
    {
        // Arrange
        NaLoja(vm, Pagina.Estoque);
        ComboBox Lista() => Palco.Dentro<EntradaDoEstoque>(janela.Conteudo).Single().MesDoPedido;
        Lista().SelectedValue = 3;
        EmDia(vm);

        // Act
        vm.Empresa.Hipoteses.EmJaneiro = true;
        EmDia(vm);
        var comEscolha = (Valor: (int)Lista().SelectedValue, Arquivo: vm.Empresa.ParaSalvar());
        Lista().SelectedValue = 0;
        EmDia(vm);

        // Assert
        Assert.Equal(3, comEscolha.Valor);
        Assert.Contains("\"apropriacaoDoEstoque\": \"2027-03-01\"", comEscolha.Arquivo);
        Assert.Equal(0, (int)Lista().SelectedValue);
        Assert.DoesNotContain("apropriacaoDoEstoque", vm.Empresa.ParaSalvar());
    });

    [Fact]
    public void Mes_fora_do_prazo_diz_o_motivo() => Palco.Abrir(1280, (vm, _) =>
    {
        // Arrange
        NaLoja(vm, Pagina.Estoque);

        // Act
        vm.Empresa.MesDoPedido = 9;
        EmDia(vm);

        // Assert
        Assert.Equal("O crédito precisa ser pedido entre janeiro e agosto de 2027", vm.Empresa.Erros[nameof(EmpresaVM.MesDoPedido)]);
    });

    [Fact]
    public void Atualizar_por_arquivo_mantem_o_mes_do_pedido() => Palco.Abrir(1280, (vm, _) =>
    {
        // Arrange
        NaLoja(vm, Pagina.Estoque);
        vm.Empresa.MesDoPedido = 5;
        EmDia(vm);
        var doArquivo = vm.Empresa.Dados! with { ApropriacaoDoEstoque = null };

        // Act
        vm.Empresa.Importar(doArquivo, atualizar: true, faltam: 0);
        Palco.Assentar();

        // Assert
        Assert.Equal((new DateOnly(2027, 5, 1), 5), (vm.Empresa.Dados!.ApropriacaoDoEstoque, vm.Empresa.MesDoPedido));
    });

    [Fact]
    public void Item_que_o_NCM_exclui_fica_desmarcado_e_sem_escolha() => Palco.Abrir(1280, (vm, _) =>
    {
        // Arrange
        const string Farmacia = "Item\tNCM\tCusto\tAlíquota\nPerfume\t3303.00.10\t10.000,00\t0\nCerveja\t2203.00.00\t5.000,00\t9,25\nÁgua\t2201.10.00\t1.000,00\t9,25";
        NaLoja(vm, Pagina.Estoque);

        // Act
        vm.Empresa.ColarEstoque(Farmacia);
        EmDia(vm);

        // Assert
        Assert.Equal([(true, true), (false, false), (false, true)], vm.Empresa.Inventario.Select(i => (i.Dentro, i.PodeMarcar)));
        Assert.Equal("10.000,00", vm.Empresa.Estoque);
    });

    [Fact]
    public void Estoque_contrato_e_maquina_vao_ao_arquivo_e_voltam_com_o_Desfazer() => Palco.Abrir(1280, (vm, janela) =>
    {
        NaLoja(vm, Pagina.Estoque);
        var antes = vm.Empresa.ParaSalvar();
        vm.Empresa.ColarEstoque(Estoque);
        EmDia(vm);
        var comEstoque = vm.Empresa.ParaSalvar();
        // O total da Visão geral vem da lista, e o arquivo leva o mesmo para as versões que não a leem.
        var daLista = ArquivoDaEmpresa.Ler(comEstoque, Simulador.Parametros.TabelasEmbutidas.Carregar())!.Empresa;
        Assert.Equal((daLista.EstoqueComCredito, FormatoBr.Numero(daLista.EstoqueComCredito)), (daLista.Estoque, vm.Empresa.Estoque));
        vm.Empresa.Estoque = "1,00";
        Assert.Equal(FormatoBr.Numero(daLista.EstoqueComCredito), vm.Empresa.Estoque);
        vm.Empresa.Bens.Adicionar();
        vm.Empresa.Bens.Formulario.Valor = "10.000,00";
        EmDia(vm);
        vm.Empresa.Contratos.Adicionar();
        vm.Empresa.Contratos.Formulario.Valor = "500,00";
        EmDia(vm);
        var tudo = vm.Empresa.ParaSalvar();
        var lida = ArquivoDaEmpresa.Ler(tudo, Simulador.Parametros.TabelasEmbutidas.Carregar())!.Empresa;
        Assert.Equal((2, 1, 1), (lida.Inventario.Count, lida.Grupos.Count(g => g.Area == Area.Bens), lida.Grupos.Count(g => g.Area == Area.ContratosDeVenda)));
        // Olhar as outras páginas não perde nada.
        foreach (var pagina in new[] { Pagina.Vendas, Pagina.VisaoGeral, Pagina.Contratos, Pagina.Estoque })
        {
            vm.IrAPagina(pagina);
            EmDia(vm);
            Assert.Equal(tudo, vm.Empresa.ParaSalvar());
        }
        // Desfazer mais uma vez fecharia a loja.
        for (var passo = 0; vm.Empresa.ParaSalvar() != antes; passo++)
        {
            Assert.InRange(passo, 0, 9);
            vm.Desfazer();
            Palco.Assentar();
        }
        Assert.False(vm.Empresa.TemInventario);
        while (vm.PodeRefazer)
        {
            vm.Refazer();
            Palco.Assentar();
        }
        Assert.Equal(tudo, vm.Empresa.ParaSalvar());
        Assert.NotEqual(tudo, comEstoque);
    });

    [Fact]
    public void Maquina_da_o_credito_de_uma_vez() => Palco.Abrir(1280, (vm, janela) =>
    {
        NaLoja(vm, Pagina.Estoque);
        var sobra = vm.Empresa.Contas!.Mes("2027-03").Sobra;
        var entrada = Palco.Dentro<EntradaDoEstoque>(janela.Conteudo).Single();
        Assert.False(entrada.Maquinas.IsVisible);
        entrada.AbaMaquinas.IsChecked = true;
        Palco.Assentar();
        Assert.True(entrada.Maquinas.IsVisible);
        Clicar(entrada.Maquinas.BotaoAdicionar);
        (vm.Empresa.Bens.Nome, vm.Empresa.Bens.Formulario.Valor) = ("Geladeira", "10.000,00");
        EmDia(vm);
        vm.Ferramenta!.Periodo = "2027-03";
        Palco.Assentar();
        Assert.EndsWith("Geladeira custa R$ 9.246,52 em março de 2027, depois do crédito: R$ 753,48 a menos que hoje.", Limpo(vm.Ferramenta.Complemento));
        Assert.False(Resultado(janela).Preco.IsVisible);
        // Máquina não é despesa do mês.
        Assert.Equal(sobra, vm.Empresa.Contas!.Mes("2027-03").Sobra);
    });

    [Fact]
    public void Contrato_do_convite_a_conta() => Palco.Abrir(1280, (vm, janela) =>
    {
        var k = ComContrato(vm, janela);
        Assert.Equal(("01/2027", "12/2033", PrecoDoContrato.Travado, Lados.QuemCompra), (k.Inicio, k.Fim, k.Preco, k.Formulario.Pede));
        Assert.Equal("Com o preço travado, sobram R$ 60.347,88 a menos até 12/2033.", Resposta(vm));
        var pagina = Resultado(janela);
        Assert.Equal((false, true, true), (pagina.Preco.IsVisible, vm.TemPdf, vm.TemOQueExportar));
        // O total abre a conta que soma os períodos; o preço de um mês, a do mês.
        foreach (var (linha, dona) in new[] { (^1, 0), (1, 1) }.Select(x => ((Index)x.Item1, x.Item2)))
        {
            vm.Ferramenta!.Aba = AbaDaFerramenta.Tabela;
            Palco.Assentar();
            var conta = vm.Ferramenta.Tabela!.Linhas[linha].Contas.First(c => c is not null)!;
            vm.Ferramenta.AbrirConta(conta);
            Palco.Assentar();
            Assert.Contains(vm.Ferramenta.LinhaDaConta, conta.Ids);
            Assert.Equal(dona, vm.Ferramenta.Donas.ToList().FindIndex(d => d.Marcada));
        }
        k.Preco = PrecoDoContrato.MaisImpostos;
        EmDia(vm);
        Assert.StartsWith("Com os impostos somados ao preço, o cliente paga R$ 72.755,50 a mais", Resposta(vm));
    });

    [Fact]
    public void Contrato_do_Simples_por_fora_mostra_o_reajuste_na_tela_e_no_CSV() => Palco.Abrir(1280, (vm, janela) =>
    {
        // Arrange
        var k = ComContrato(vm, janela);
        k.Preco = PrecoDoContrato.MaisImpostos;

        // Act
        vm.Empresa.Regime = RegimeVendedor.SimplesNacional;
        vm.Empresa.PorForaDoDas = true;
        EmDia(vm);

        // Assert
        Assert.Contains(" a mais até 12/2033", Resposta(vm));
        var marco = vm.Ferramenta!.Tabela!.Linhas.First(l => l.Titulo.StartsWith("mar", StringComparison.OrdinalIgnoreCase));
        Assert.NotEqual(("10.000,00", "0,00"), (marco.Celulas[0], marco.Celulas[1]));
        // Neste CSV, as colunas são as da tabela, e cada período é uma linha.
        static string NaPlanilha(string numero) => numero.Replace(".", "", StringComparison.Ordinal);
        Assert.Contains($"\r\n{marco.Titulo};{NaPlanilha(marco.Celulas[0])};{NaPlanilha(marco.Celulas[1])};", vm.Ferramenta.Csv());
    });

    [Fact]
    public void Contrato_de_venda_de_quem_e_do_Simples_avisa_na_tela_antes_do_PDF() => Palco.Abrir(1280, (vm, janela) =>
    {
        // Arrange
        ComContrato(vm, janela);
        bool Avisa() => Palco.Dentro<TextBlock>(Resultado(janela)).Any(t => t.IsVisible && t.Text == "Os valores deste PDF permitem estimar a receita da empresa. Confira antes de enviar.");
        var noRegimeNormal = Avisa();

        // Act
        vm.Empresa.Regime = RegimeVendedor.SimplesNacional;
        EmDia(vm);

        // Assert
        Assert.Equal((false, true, true), (noRegimeNormal, Avisa(), vm.TemPdf));
    });

    [Fact]
    public void Data_que_nao_da_para_entender_e_dita_ao_lado_do_campo() => Palco.Abrir(1280, (vm, janela) =>
    {
        var k = ComContrato(vm, janela);
        var salva = vm.Empresa.ParaSalvar();
        k.Fim = "12/2020";
        EmDia(vm);
        Assert.Equal(("O fim precisa ser igual ou posterior ao começo. Corrija o mês final.", true), (k.ErroDasDatas, vm.Desatualizado));
        Assert.Equal(["Datas de Manutenção"], vm.Empresa.CamposErrados);
        k.Fim = "13/2030";
        Assert.StartsWith("Escreva o mês e o ano", k.ErroDasDatas);
        k.Fim = "6/30";
        EmDia(vm);
        Assert.Equal(("", new DateOnly(2030, 6, 30), false), (k.ErroDasDatas, k.Escolhido!.Grupo.Vigencia!.Fim, vm.Desatualizado));
        k.Fim = "12/2033";
        EmDia(vm);
        Assert.Equal(salva, vm.Empresa.ParaSalvar());
    });

    [Fact]
    public void Contrato_de_compra_pergunta_do_fornecedor_e_guarda_o_que_ja_foi_digitado() => Palco.Abrir(1280, (vm, janela) =>
    {
        var k = ComContrato(vm, janela);
        k.Formulario.Valor = "8.000,00";
        k.Tipo = Area.ContratosDeCompra;
        Palco.Assentar();
        Assert.Equal((Lados.QuemVende, "8.000,00"), (k.Formulario.Pede, k.Formulario.Valor));
        k.Formulario.Vendedor = RegimeVendedor.LucroPresumido;
        EmDia(vm);
        Assert.StartsWith("Com o preço travado, sobram para o fornecedor R$ 48.", Resposta(vm));
        // Dois contratos: a página é a do escolhido.
        k.Adicionar();
        (k.Nome, k.Formulario.Valor) = ("Suporte", "1.000,00");
        EmDia(vm);
        Assert.StartsWith("Com o preço travado, sobram R$ 6.0", Resposta(vm));
        k.Escolhido = k.Itens[0];
        Palco.Assentar();
        Assert.StartsWith("Com o preço travado, sobram para o fornecedor R$ 48.", Resposta(vm));
        while (!k.Vazia)
        {
            k.Tirar();
        }
        EmDia(vm);
        Assert.Equal("Falta um contrato.", Resposta(vm));
    });

    [Fact]
    public void PDF_do_contrato_tem_a_tabela_em_uma_pagina_e_a_conta_depois() => Palco.Abrir(1280, (vm, janela) =>
    {
        ComContrato(vm, janela);
        var fontes = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var (normal, forte) = (File.ReadAllBytes(Path.Combine(fontes, "segoeui.ttf")), File.ReadAllBytes(Path.Combine(fontes, "seguisb.ttf")));
        var contratos = (ContratosVM)vm.Ferramenta!;
        var soATabela = Encoding.Latin1.GetString(RelatorioPdf.Gerar(contratos.Folha() with { Memorias = [] }, new("1.0.0", "2026-12-23", new(2026, 12, 26)), normal, forte));
        var pdf = Encoding.Latin1.GetString(contratos.Pdf(new(2026, 12, 26), normal, forte));
        Assert.Contains("/Count 1 >>", soATabela);
        Assert.StartsWith("%PDF", pdf);
        Assert.DoesNotContain("/Count 1 >>", pdf);
        if (Environment.GetEnvironmentVariable("GRAVAR_PDF") is { Length: > 0 } onde)
        {
            File.WriteAllBytes(onde, Encoding.Latin1.GetBytes(pdf));
        }
    });

    [Fact]
    public void O_responsavel_do_PDF_e_o_mesmo_na_venda_e_no_contrato() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Venda.Relatorio.Responsavel = "Ana Souza";

        ComContrato(vm, janela);

        var campo = Assert.Single(Palco.Dentro<TextBox>(janela.Conteudo), t => t.IsVisible && AutomationProperties.GetName(t) == "Responsável que o PDF do contrato identifica");
        Assert.Equal("Ana Souza", campo.Text);
    });

    /// <summary>O PDF pode ir ao cliente ou ao fornecedor: não leva o que a empresa vende e compra. A tela continua dizendo.</summary>
    [Fact]
    public void PDF_do_contrato_nao_leva_os_itens_nem_o_ST_da_empresa() => Palco.Abrir(1280, (vm, janela) =>
    {
        // Arrange
        ComContrato(vm, janela);
        vm.Empresa.Importar(vm.Empresa.Dados! with { VendasComStFora = 3_000 }, atualizar: false, faltam: 0);
        vm.IrAPagina(Pagina.Contratos);
        EmDia(vm);

        // Act
        var textos = ((ContratosVM)vm.Ferramenta!).Folha().Notas.SelectMany(n => n.Textos).ToList();

        // Assert
        Assert.DoesNotContain(textos, t => t.Contains("ICMS-ST", StringComparison.Ordinal) || t.Contains("fora da conta", StringComparison.Ordinal));
        Assert.Contains(PaginasDaEmpresa.Avisos(vm.Empresa.Contas!), t => t.Contains("ICMS-ST", StringComparison.Ordinal));
    });

    [Fact]
    public void Cadastros_da_lista_colada_a_planilha() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.IrAPagina(Pagina.Cadastros);
        Palco.Assentar();
        var pagina = Palco.Dentro<PaginaCadastros>(janela.Conteudo).Single();
        Assert.Equal((false, false, false), (vm.TemOQueExportar, pagina.BotaoDaEmpresa.IsVisible, vm.TemPdf));
        vm.Cadastros.Colar("");
        Assert.StartsWith("Copie as linhas", vm.Cadastros.Recado);
        vm.Cadastros.Colar(Capturas.CadastroDeExemplo);
        Palco.Assentar();
        Assert.Equal("8 produtos: 5 prontos, 1 pede escolha, 1 sem NCM, 1 com NCM que não existe.", pagina.Frase.Text);
        Assert.Equal((true, false), (vm.TemOQueExportar, vm.TemGrafico));
        vm.Cadastros.PedemEscolha = true;
        Palco.Assentar();
        var linha = Assert.Single(vm.Cadastros.Linhas);
        var escolha = Palco.Dentro<ComboBox>(pagina.Tabela).Single(c => c.IsVisible);
        Assert.Null(escolha.SelectedValue);
        // O critério da escolha aparece na tela e conta as regras do NCM.
        var criterio = $"Este NCM tem {linha.Opcoes.Count} regras.";
        Assert.StartsWith(criterio, linha.Criterio);
        Assert.Contains(Palco.Dentro<TextBlock>(pagina.Tabela), t => t.IsVisible && t.Text.StartsWith(criterio, StringComparison.Ordinal));
        escolha.SelectedIndex = 1;
        Palco.Assentar();
        Assert.StartsWith(criterio, linha.Criterio);
        Assert.Equal(("200013", "Alíquota zero", "0"), (linha.Classificacao, linha.Regra, vm.Cadastros.QuantosPedem));
        // A linha escolhida só sai da lista quando a pessoa muda de lista.
        Assert.Single(vm.Cadastros.Linhas);
        vm.Cadastros.Todos = true;
        Palco.Assentar();
        Assert.Equal("200013", linha.Classificacao);
        Assert.Contains("Pacote de higiene;9619.00.00;200013;100;100;não;", vm.Cadastros.Csv());
        vm.Cadastros.SemNcm = true;
        Assert.Equal(["Caixa organizadora", "Feijão do fornecedor novo"], vm.Cadastros.Linhas.Select(l => l.Nome));
    });

    [Fact]
    public void Cadastros_copiado_nao_leva_formula() => Palco.Abrir(1280, (vm, _) =>
    {
        // Arrange
        vm.Cadastros.Colar("Produto\tNCM\n=1+1\t39241000");

        // Act
        var copiado = vm.Cadastros.TabelaParaColar();

        // Assert
        Assert.Contains("\r\n'=1+1\t3924.10.00\t", copiado);
    });

    [Fact]
    public void Cadastros_dos_produtos_da_empresa_aberta() => Palco.Abrir(1280, (vm, janela) =>
    {
        NaLoja(vm, Pagina.Cadastros);
        var salva = vm.Empresa.ParaSalvar();
        Clicar(Palco.Dentro<PaginaCadastros>(janela.Conteudo).Single().BotaoDaEmpresa);
        Assert.Equal(vm.Empresa.Vendas.Itens.Select(i => i.Nome), vm.Cadastros.Linhas.Select(l => l.Nome));
        Assert.StartsWith("12 produtos: ", vm.Cadastros.Resposta);
        Assert.Equal((salva, false), (vm.Empresa.ParaSalvar(), vm.Empresa.TemMudancas));
    });

    [Fact]
    public void Lista_de_cinco_mil_produtos_rola_sem_perder_a_escolha() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.IrAPagina(Pagina.Cadastros);
        vm.Cadastros.Colar(string.Join('\n', Enumerable.Range(1, 5_001).Select(i => $"Pacote {i}\t96190000")));
        Palco.Assentar();
        Assert.StartsWith("Os outros 1 não", vm.Cadastros.Recado);
        var tabela = Palco.Dentro<PaginaCadastros>(janela.Conteudo).Single().Tabela;
        Assert.InRange(Palco.Dentro<ComboBox>(tabela).Count(), 1, 60);
        vm.Cadastros.Linhas[0].Escolhida = vm.Cadastros.Linhas[0].Opcoes[0].Valor;
        var rolagem = Palco.Dentro<ScrollViewer>(tabela).First();
        rolagem.ScrollToEnd();
        Palco.Assentar();
        rolagem.ScrollToHome();
        Palco.Assentar();
        Assert.Equal(("200035", "4999"), (vm.Cadastros.Linhas[0].Classificacao, vm.Cadastros.QuantosPedem));
    });
}
