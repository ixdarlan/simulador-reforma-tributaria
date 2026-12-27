using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Simulador.App.Base;
using Simulador.App.Controles;
using Simulador.App.Paginas;
using Simulador.App.Telas;
using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.App.Testes;

/// <summary>A empresa inteira na janela de verdade: preencher, conferir, salvar e desfazer.</summary>
public sealed class EmpresaNaTelaTestes
{
    private static readonly Pagina[] Areas = [Pagina.VisaoGeral, Pagina.Vendas, Pagina.Compras, Pagina.Fiscal, Pagina.Caixa, Pagina.Resultado, Pagina.Estoque];

    public static TheoryData<Pagina> Todas => [.. Areas];

    private static AreaVM Ir(JanelaVM vm, Pagina pagina)
    {
        vm.IrAPagina(pagina);
        Palco.Assentar();
        return (AreaVM)vm.Ferramenta!;
    }

    private static AreaVM ComALoja(JanelaVM vm, Pagina pagina)
    {
        vm.Arquivo.Abrir(Exemplo.Loja);
        return Ir(vm, pagina);
    }

    private static ResultadoDaFerramenta Resultado(JanelaPrincipal janela) => Palco.Dentro<ResultadoDaFerramenta>(janela.Conteudo).Single();

    private static void Clicar(ButtonBase botao)
    {
        botao.RaiseEvent(new(ButtonBase.ClickEvent));
        Palco.Assentar();
    }

    private static PastaDoPrograma Pasta(out string caminho)
    {
        caminho = Directory.CreateTempSubdirectory("simulador-").FullName;
        return new(Path.Combine(caminho, "programa"));
    }

    /// <summary>Os números do plano, na loja que vai dentro do programa.</summary>
    [Fact]
    public void Loja_de_exemplo_chega_aos_numeros_do_plano() => Palco.Abrir(1280, (vm, _) =>
    {
        ComALoja(vm, Pagina.VisaoGeral);
        var (c, e) = (vm.Empresa.Contas!, vm.Empresa.Dados!);
        Assert.Equal((100_000m, 60_000m), (e.Grupos.Where(g => g.Area == Area.Vendas).Sum(g => g.Operacao.ValorDaOperacao), e.Grupos.Where(g => g.Area == Area.Compras).Sum(g => g.Operacao.ValorDaOperacao)));
        Assert.Equal((12, 12), (e.Grupos.Count(g => g.Area == Area.Vendas), e.Grupos.Count(g => g.Area == Area.Compras)));
        Assert.Empty(c.Resultado.ForaDaConta);
        var (hoje, marco, fim) = (c.Hoje, c.Mes("2027-03"), c.Mes("2033"));
        // No plano, os produtos eram um grupo só. Aqui cada um arredonda o seu imposto: a folga é de centavos.
        foreach (var (plano, mes, linha) in new[]
        {
            (10_193.00m, hoje, "aRecolher"), (22_807.00m, hoje, "sobra"), (106_466.74m, marco, "vendas"), (67_485.52m, marco, "compras"),
            (11_305.66m, marco, "aRecolher"), (27_675.56m, marco, "sobra"), (7_899.13m, fim, "aRecolher"), (28_302.20m, fim, "sobra"),
        })
        {
            Assert.InRange(mes.Valor(linha), plano - 0.12m, plano + 0.12m);
        }
        Assert.Equal((Pagina.VisaoGeral, "Loja da Esquina", false), (vm.Pagina, vm.Aberto, vm.Empresa.TemMudancas));
    });

    [Theory]
    [MemberData(nameof(Todas))]
    public void Sem_empresa_a_pagina_convida(Pagina pagina) => Palco.Abrir(1280, (vm, janela) =>
    {
        Ir(vm, pagina);
        var resultado = Resultado(janela);
        Assert.Equal("Nenhuma empresa aberta.", resultado.Resposta.Text);
        Assert.Equal((true, false, false), (resultado.Comeco.IsVisible, resultado.Convite.IsVisible, resultado.Partes.IsVisible));
        Assert.DoesNotContain(Palco.Dentro<UserControl>(janela.Conteudo), p => p is EntradaDaEmpresa or EntradaDosGrupos && p.IsVisible);
        Clicar(Palco.Dentro<Button>(resultado.Comeco).Single(b => (string)b.Content == "Ver a de exemplo"));
        Assert.Equal((pagina, true, false), (vm.Pagina, resultado.Partes.IsVisible, resultado.Comeco.IsVisible));
    });

    [Theory]
    [MemberData(nameof(Todas))]
    public void Area_mostra_a_conta_e_nao_mexe_na_venda(Pagina pagina) => Palco.Abrir(1280, (vm, janela) =>
    {
        var antes = vm.Venda.ParaSalvar();
        var area = ComALoja(vm, pagina);
        var salva = vm.Empresa.ParaSalvar();
        var resultado = Resultado(janela);
        Assert.Equal((area.Resposta, true), (resultado.Resposta.Text, resultado.Partes.IsVisible));
        Assert.InRange(area.Numeros.Count, 2, 4);
        Assert.True(resultado.OsNumeros.IsVisible);
        foreach (var outra in Areas)
        {
            Ir(vm, outra);
        }
        // Montar e desmontar os formulários não pode mudar a empresa.
        Assert.Equal((salva, false), (vm.Empresa.ParaSalvar(), vm.Empresa.TemMudancas));
        vm.IrAPagina(Pagina.UmaVenda);
        Assert.Equal((antes, false), (vm.Venda.ParaSalvar(), vm.Arquivo.TemMudancas));
    });

    [Theory]
    [MemberData(nameof(Todas))]
    public void Numero_da_tabela_abre_a_conta_e_o_Esc_volta(Pagina pagina) => Palco.Abrir(1600, (vm, janela) =>
    {
        var area = ComALoja(vm, pagina);
        var tabela = Palco.Dentro<TabelaNaTela>(Resultado(janela)).Single();
        var numeros = Palco.Dentro<Button>(tabela).ToList();
        Assert.NotEmpty(numeros);
        foreach (var numero in new[] { numeros[0], numeros[^1] })
        {
            area.Aba = AbaDaFerramenta.Tabela;
            Palco.Assentar();
            numero.Focus();
            Clicar(numero);
            Assert.Equal(AbaDaFerramenta.Conta, area.Aba);
            var linha = Assert.IsType<ListBoxItem>(FocusManager.GetFocusedElement(janela));
            Assert.Equal(area.LinhaDaConta, ((LinhaNaTela)linha.DataContext).Id);
            Palco.Teclar(linha, Key.Escape);
            Palco.Assentar();
            Assert.Equal(AbaDaFerramenta.Tabela, area.Aba);
            // A tabela pode ter sido refeita; o foco volta a ela.
            numero.Focus();
        }
    });

    [Fact]
    public void Digitar_uma_empresa_do_zero() => Palco.Abrir(1280, (vm, janela) =>
    {
        Ir(vm, Pagina.Fiscal);
        Clicar(Palco.Dentro<Button>(Resultado(janela).Comeco).Single(b => (string)b.Content == "Digitar uma empresa"));
        Assert.Equal((Pagina.VisaoGeral, "Falta dizer o que a empresa vende."), (vm.Pagina, Resultado(janela).Resposta.Text));
        Clicar(Resultado(janela).Convite);
        Assert.Equal((Pagina.Vendas, 1), (vm.Pagina, vm.Empresa.Vendas.Itens.Count));
        var entrada = Palco.Dentro<EntradaDosGrupos>(janela.Conteudo).Single();
        Assert.Same(entrada.CampoNome, FocusManager.GetFocusedElement(janela));
        entrada.CampoNome.Text = "Potes";
        entrada.Formulario.CampoValor.Text = "18.000,00";
        vm.Ferramenta!.EmDia();
        Palco.Assentar();
        var grupo = Assert.Single(vm.Empresa.Dados!.Grupos);
        Assert.Equal(("Potes", 18_000m, Area.Vendas), (grupo.Nome, grupo.Operacao.ValorDaOperacao, grupo.Area));
        Assert.Equal("Potes, 18.000,00 por mês", AutomationProperties.GetName((ListBoxItem)entrada.Lista.ItemContainerGenerator.ContainerFromIndex(0)));
        Assert.True(Resultado(janela).Partes.IsVisible);
        Assert.Equal((true, "Alterações não salvas na empresa"), (vm.PodeDesfazer, vm.Situacao));
    });

    [Fact]
    public void Compra_guarda_o_que_nao_esta_no_formulario() => Palco.Abrir(1280, (vm, _) =>
    {
        ComALoja(vm, Pagina.Compras);
        var compras = vm.Empresa.Compras;
        compras.Escolhido = compras.Itens.Single(i => i.Nome == "Energia");
        Assert.Equal((CreditoDoGrupo.SemIcms, Area.Despesas), (compras.Credito, compras.Tipo));
        compras.Formulario.Valor = "3.000,00";
        vm.Empresa.EmDia();
        var energia = vm.Empresa.Dados!.Grupos.Single(g => g.Nome == "Energia");
        Assert.Equal((3000m, false), (energia.Operacao.ValorDaOperacao, energia.Operacao.Creditos!.Icms));
        compras.Credito = CreditoDoGrupo.PelaRegra;
        vm.Empresa.EmDia();
        Assert.Null(vm.Empresa.Dados!.Grupos.Single(g => g.Nome == "Energia").Operacao.Creditos);
    });

    [Fact]
    public void Trocar_de_item_leva_o_que_foi_digitado_e_nao_mexe_no_outro() => Palco.Abrir(1280, (vm, _) =>
    {
        ComALoja(vm, Pagina.Vendas);
        var vendas = vm.Empresa.Vendas;
        vendas.Escolhido = vendas.Itens[1];
        var segundo = vendas.Itens[1].Grupo;
        vendas.Escolhido = vendas.Itens[0];
        vendas.Formulario.Valor = "20.000,00";
        vendas.Escolhido = vendas.Itens[1];
        vm.Empresa.EmDia();
        Assert.Equal((20_000m, segundo), (vendas.Itens[0].Grupo.Operacao.ValorDaOperacao, vendas.Itens[1].Grupo));
        // Um número que não deu para entender não vale, nem trava o resto.
        vendas.Formulario.Valor = "mil";
        Assert.False(vm.Empresa.EmDia());
        vendas.Escolhido = vendas.Itens[2];
        Assert.True(vm.Empresa.EmDia());
        Assert.Equal(segundo, vendas.Itens[1].Grupo);
    });

    [Fact]
    public void Campo_errado_deixa_a_conta_anterior_e_diz_qual_e() => Palco.Abrir(1280, (vm, janela) =>
    {
        var area = ComALoja(vm, Pagina.VisaoGeral);
        var antes = vm.Empresa.Dados;
        vm.Empresa.Repasse = "120";
        area.EmDia();
        Palco.Assentar();
        Assert.Equal((antes, true, "Vai de 0% a 100%."), (vm.Empresa.Dados, area.Desatualizado, vm.Empresa.Erros["Repasse"]));
        vm.Empresa.Repasse = "50";
        area.EmDia();
        Assert.Equal((50m, false), (vm.Empresa.Dados!.RepasseDosFornecedores, area.Desatualizado));
    });

    [Fact]
    public void No_Simples_o_repasse_fica_desativado_com_o_motivo_e_guardado() => Palco.Abrir(1280, (vm, janela) =>
    {
        // Arrange
        var area = ComALoja(vm, Pagina.VisaoGeral);
        vm.Empresa.Repasse = "50";
        area.EmDia();

        // Act
        vm.Empresa.Regime = RegimeVendedor.SimplesNacional;
        area.EmDia();
        Palco.Assentar();

        // Assert
        Assert.False(vm.Empresa.PodeMudarORepasse);
        Assert.StartsWith("No Simples, a conta mantém o preço de compra de hoje.", vm.Empresa.NotaDoRepasse);
        Assert.Equal((50m, "50"), (vm.Empresa.Dados!.RepasseDosFornecedores, vm.Empresa.Repasse));
    });

    [Fact]
    public void Desfazer_volta_a_empresa_e_nao_a_venda() => Palco.Abrir(1280, (vm, janela) =>
    {
        ComALoja(vm, Pagina.Vendas);
        var antes = vm.Empresa.Dados;
        Clicar(Palco.Dentro<Button>(janela.Conteudo).Single(b => AutomationProperties.GetName(b) == "Tirar o item escolhido"));
        vm.Ferramenta!.EmDia();
        Assert.Equal(11, vm.Empresa.Dados!.Grupos.Count(g => g.Area == Area.Vendas));
        vm.Desfazer();
        Palco.Assentar();
        Assert.Equal((antes, 12), (vm.Empresa.Dados, vm.Empresa.Vendas.Itens.Count));
        vm.Refazer();
        Assert.Equal(11, vm.Empresa.Vendas.Itens.Count);
        vm.Desfazer();
        vm.Desfazer();
        Assert.Equal((false, "Nenhuma empresa aberta.", "Venda avulsa"), (vm.Empresa.Aberta, vm.Ferramenta.Resposta, vm.Aberto));
    });

    [Fact]
    public void Mudar_o_estado_e_o_regime_leva_os_produtos() => Palco.Abrir(1280, (vm, _) =>
    {
        ComALoja(vm, Pagina.VisaoGeral);
        vm.Empresa.Uf = "RJ";
        vm.Empresa.Regime = RegimeVendedor.SimplesNacional;
        Assert.True(vm.Empresa.EmDia());
        var e = vm.Empresa.Dados!;
        Assert.Equal(("RJ", RegimeVendedor.SimplesNacional, 600_000m), (e.Uf, e.Regime, e.Simples!.Receita12Meses));
        Assert.All(e.Grupos.Where(g => g.Area == Area.Vendas), g => Assert.Equal(("RJ", "RJ"), (g.Operacao.Origem, g.Operacao.Destino)));
        vm.Empresa.Regime = RegimeVendedor.LucroReal;
        Assert.True(vm.Empresa.EmDia());
        Assert.Null(vm.Empresa.Dados!.Simples);
    });

    [Theory]
    [InlineData(1280)]
    [InlineData(1024)]
    public void Visao_geral_mostra_todos_os_periodos_e_a_planilha_da_pagina_nao_muda(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        // Arrange
        var area = ComALoja(vm, Pagina.VisaoGeral);
        var antes = area.Csv();

        // Act
        Clicar(Resultado(janela).Acao);

        // Assert
        Assert.Equal("Ver só o período escolhido", area.Acao);
        Assert.StartsWith("De hoje a 2033", area.Resposta);
        Assert.True(area.Tabela!.Colunas.Count > 8);
        Assert.Empty(Cortes.Em(janela.Raiz));
        Assert.Equal(antes, area.Csv());
        Assert.True(vm.TemTodosOsPeriodos);
        Assert.StartsWith("Todos os períodos", area.CsvDeTodos());
    });

    [Fact]
    public void Colar_do_Excel_poe_as_linhas_e_diz_o_que_nao_achou() => Palco.Abrir(1280, (vm, _) =>
    {
        vm.NovaEmpresa();
        Ir(vm, Pagina.Vendas);
        var recado = vm.Empresa.Vendas.Colar("Produto\tNCM\tValor\tICMS\r\nPotes\t39241000\t18.000,00\t12\r\nEstranho\t99999999\t500,00\t\r\n");
        vm.Empresa.EmDia();
        Assert.Equal("2 linhas, R$ 18.500,00. Não achei o código 99999999: ficou com a tributação integral.", recado.Replace("\u2060", "").Replace('\u00A0', ' '));
        var grupos = vm.Empresa.Dados!.Grupos;
        Assert.Equal([("Potes", 18_000m, 12m), ("Estranho", 500m, 18m)], grupos.Select(g => (g.Nome, g.Operacao.ValorDaOperacao, g.Operacao.Hoje.Icms)));
        Assert.Equal("39241000", grupos[0].Operacao.Produto);
        Assert.StartsWith("Copie as linhas no Excel antes", vm.Empresa.Vendas.Colar(""), StringComparison.Ordinal);
        Assert.Equal(2, vm.Empresa.Vendas.Itens.Count);
    });

    [Fact]
    public void Colar_avisa_o_codigo_que_tem_mais_de_uma_regra() => Palco.Abrir(1280, (vm, _) =>
    {
        // Arrange
        vm.NovaEmpresa();
        Ir(vm, Pagina.Vendas);

        // Act
        var recado = vm.Empresa.Vendas.Colar("Produto\tNCM\tValor\r\nPacote A\t96190000\t100,00\r\nPacote B\t96190000\t100,00\r\nPotes\t39241000\t100,00\r\n");

        // Assert
        Assert.EndsWith(" Há código com mais de uma regra, e usei a primeira (9619.00.00 como Fralda). Confira o produto.", recado);
    });

    [Fact]
    public void Abrir_como_venda_e_desfazivel() => Palco.Abrir(1280, (vm, janela) =>
    {
        ComALoja(vm, Pagina.Vendas);
        var antes = vm.Venda.ParaSalvar();
        Clicar(Palco.Dentro<Button>(janela.Conteudo).Single(b => b.Content is "Abrir como venda"));
        Assert.Equal((Pagina.UmaVenda, 18_000m, "39241000"), (vm.Pagina, vm.Venda.Caso.Operacao.ValorDaOperacao, vm.Venda.Caso.Operacao.Produto));
        Assert.Equal("Aberto como venda: Potes de plástico.", vm.Arquivo.Recado);
        vm.Desfazer();
        Assert.Equal(antes, vm.Venda.ParaSalvar());
        Assert.True(vm.Empresa.Aberta);
    });

    [Fact]
    public void Salvar_e_abrir_a_empresa_pelo_mesmo_Abrir()
    {
        var pasta = Pasta(out var raiz);
        Palco.Abrir(1280, (vm, _) =>
        {
            ComALoja(vm, Pagina.Resultado);
            vm.Empresa.Estoque = "90.000,00";
            var caminho = Path.Combine(raiz, "minha loja.json");
            Assert.True(vm.Arquivo.Salvar(vm.Empresa, caminho));
            Assert.Equal((false, "", "minha loja.json - Simulador da Reforma Tributária"), (vm.Empresa.TemMudancas, vm.Situacao, vm.TituloDaJanela));
            vm.IrAPagina(Pagina.UmaVenda);
            vm.Arquivo.Abrir(caminho);
            Assert.Equal((Pagina.VisaoGeral, 90_000m, caminho), (vm.Pagina, vm.Empresa.Dados!.Estoque, vm.Empresa.Caminho));
            // Arquivo estragado não tira o que está na tela.
            File.WriteAllText(caminho, File.ReadAllText(caminho).Replace("\"empresa\": {", "\"empresa\": {{", StringComparison.Ordinal));
            var antes = vm.Empresa.Dados;
            vm.Arquivo.Abrir(caminho);
            Assert.Equal((antes, false), (vm.Empresa.Dados, vm.Arquivo.Recado.StartsWith("Exemplo", StringComparison.Ordinal)));
            Assert.NotEmpty(vm.Arquivo.Recado);
        }, pasta);
        Directory.Delete(raiz, recursive: true);
    }

    [Fact]
    public void Queda_do_programa_devolve_a_empresa()
    {
        var pasta = Pasta(out var raiz);
        Palco.Rodar(() =>
        {
            var tabelas = Simulador.Parametros.TabelasEmbutidas.Carregar();
            var primeira = new JanelaVM(tabelas, pasta);
            primeira.Arquivo.Abrir(Exemplo.Loja);
            primeira.Empresa.Estoque = "77.000,00";
            primeira.Arquivo.Proteger();
            primeira.Arquivo.Cair();
            var segunda = new JanelaVM(tabelas, pasta);
            Assert.StartsWith("O programa fechou antes de salvar a empresa Loja da Esquina", segunda.Arquivo.Queda, StringComparison.Ordinal);
            var venda = segunda.Venda.ParaSalvar();
            segunda.Arquivo.Recuperar();
            Assert.Equal((77_000m, true, Pagina.VisaoGeral, venda), (segunda.Empresa.Dados!.Estoque, segunda.Empresa.TemMudancas, segunda.Pagina, segunda.Venda.ParaSalvar()));
            segunda.Arquivo.Cair();
        });
        Directory.Delete(raiz, recursive: true);
    }

    [Fact]
    public void Periodo_que_so_a_empresa_tem_nao_vai_para_a_venda() => Palco.Abrir(1280, (vm, _) =>
    {
        var area = ComALoja(vm, Pagina.Fiscal);
        area.Periodo = "2031";
        Assert.Equal("2031", vm.Venda.Periodo);
        vm.Empresa.Hipoteses.Atual = vm.Empresa.Hipoteses.Atual with { InicioDaCobranca = new(2027, 1, 1) };
        area.EmDia();
        area.Periodo = "2027";
        Assert.Equal(("2027", "2031"), (area.Periodo, vm.Venda.Periodo));
    });

    [Fact]
    public void Csv_leva_todas_as_linhas_e_o_aviso() => Palco.Abrir(1280, (vm, _) =>
    {
        foreach (var pagina in Areas)
        {
            var linhas = ComALoja(vm, pagina).Csv().Split("\r\n");
            Assert.Contains(PaginasDaEmpresa.Estimativa, linhas);
            var colunas = linhas[0].Split(';').Length;
            Assert.All(linhas.TakeWhile(l => l.Length > 0), l => Assert.Equal(colunas, l.Split(';').Length));
        }
        Assert.Equal(1 + 12, ComALoja(vm, Pagina.Vendas).Csv().Split("\r\n").TakeWhile(l => l.Length > 0).Count(l => !l.StartsWith("Total", StringComparison.Ordinal)));
    });

    /// <summary>Acima do sublimite, com compra sem resposta, crédito sobrando e um item sem conta.</summary>
    private static void ComTodosOsAvisos(JanelaVM vm)
    {
        vm.Arquivo.Abrir(Exemplo.Loja);
        var (loja, t) = (vm.Empresa.Dados!, Simulador.Parametros.TabelasEmbutidas.Carregar());
        var venda = loja.Grupos.First(g => g.Area == Area.Vendas);
        var compra = loja.Grupos.First(g => g.Area == Area.Compras);
        var gas = compra with { Id = "gas", Nome = "Gás de cozinha", Operacao = compra.Operacao with { Produto = "27111910", Classificacao = t.ClassificacoesDoProduto("27111910").First(k => !k.TemConta).Codigo } };
        var empresa = loja with
        {
            Regime = RegimeVendedor.SimplesNacional,
            PorForaDoDas = true,
            Simples = new(AnexoSimples.I, 4_000_000, 50_000),
            Grupos = [venda with { Operacao = venda.Operacao with { Valor = 1_000 } }, compra with { Operacao = compra.Operacao with { Valor = 60_000 } }, compra with { Id = "aberta", Nome = "Sem resposta", FaltaResponder = true }, gas],
        };
        var pasta = Directory.CreateTempSubdirectory("simulador-").FullName;
        var arquivo = Path.Combine(pasta, "avisos.json");
        File.WriteAllText(arquivo, ArquivoDaEmpresa.Escrever(new(empresa, new())));
        vm.Arquivo.Abrir(arquivo);
        Directory.Delete(pasta, recursive: true);
    }

    [Theory]
    [InlineData(1280, 100)]
    [InlineData(1024, 100)]
    [InlineData(1280, 200)]
    [InlineData(1024, 200)]
    public void Avisos_da_empresa_aparecem_inteiros(double largura, int zoom) => Palco.Abrir(largura, (vm, janela) =>
    {
        vm.Preferencias.Zoom = zoom;
        ComTodosOsAvisos(vm);
        foreach (var pagina in new[] { Pagina.VisaoGeral, Pagina.Vendas, Pagina.Compras, Pagina.Fiscal, Pagina.Caixa, Pagina.Resultado })
        {
            var area = Ir(vm, pagina);
            var limite = Palco.Dentro<TextBlock>(Resultado(janela)).Single(x => x.Text == area.Limite);
            Assert.Contains("sublimite", limite.Text);
            Assert.Equal((true, TextWrapping.Wrap, TextTrimming.None), (limite.IsVisible, limite.TextWrapping, limite.TextTrimming));
            Assert.Empty(Cortes.Em(janela.Raiz));
        }
    });

    [Fact]
    public void Csv_leva_os_avisos_da_pagina() => Palco.Abrir(1280, (vm, _) =>
    {
        ComTodosOsAvisos(vm);

        var linhas = Ir(vm, Pagina.VisaoGeral).Csv().Split("\r\n");

        foreach (var trecho in new[] { "fora da conta", "sublimite", "pergunta em aberto", "saldo credor" })
        {
            Assert.Contains(linhas, l => l.Contains(trecho, StringComparison.Ordinal));
        }
        var colunas = linhas[0].Split(';').Length;
        Assert.All(linhas.TakeWhile(l => l.Length > 0), l => Assert.Equal(colunas, l.Split(';').Length));
    });

    /// <summary>O texto cede, e os números não saem do lugar. Ao alargar a janela, ele aparece mais.</summary>
    [Theory]
    [InlineData(1280)]
    [InlineData(1600)]
    public void Tabela_com_texto_cabe_sem_rolar_para_o_lado(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        foreach (var pagina in new[] { Pagina.VisaoGeral, Pagina.Fiscal })
        {
            ComALoja(vm, pagina);
            var tabela = Palco.Dentro<TabelaNaTela>(Resultado(janela)).Single();
            var rolagem = (ScrollViewer)tabela.Parent;
            Assert.True(rolagem.ExtentWidth <= rolagem.ViewportWidth, $"{pagina}: {rolagem.ExtentWidth} em {rolagem.ViewportWidth}");
            Assert.All(Palco.Dentro<TextBlock>(tabela).Where(t => t.TextTrimming != TextTrimming.None && t.Text.Length > 0), t => Assert.Equal(t.Text, t.ToolTip));
        }
    });

    [Theory]
    [InlineData(1024)]
    [InlineData(1280)]
    public void Nada_passa_da_janela(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        foreach (var pagina in Areas)
        {
            ComALoja(vm, pagina);
            foreach (var parte in Palco.Dentro<Border>(janela.Conteudo).Where(b => b.IsVisible && b.Name.StartsWith("Painel", StringComparison.Ordinal)))
            {
                Assert.True(Palco.Onde(parte, janela).Right <= largura, $"{pagina}: {parte.Name}");
            }
            Assert.All(Palco.Dentro<Control>(janela.Conteudo).Where(c => c is TextBox or ComboBox or ListBox && c.IsVisible), c => Assert.NotEmpty(AutomationProperties.GetName(c)));
        }
    });

    private static (DadosDaEmpresa Loja, Grupo Venda) VendaDaEfd(JanelaVM vm)
    {
        vm.Arquivo.Abrir(Exemplo.Loja);
        var loja = vm.Empresa.Dados!;
        return (loja, loja.Grupos.First(g => g.Area == Area.Vendas) with { Id = "efd:v:x", Origem = OrigemDoDado.Lido });
    }

    /// <summary>O valor com ICMS-ST acompanha os números da área dele quando o arquivo novo chega.</summary>
    [Theory]
    [InlineData(true, 500, 500)] // vendas pela EFD: o valor novo
    [InlineData(true, 0, 0)] // mesmo zero
    [InlineData(true, null, null)] // só pela ECD: não se sabe
    [InlineData(false, null, 3000)] // não trouxe vendas: o de antes
    public void Atualizar_por_arquivo_leva_o_ST_com_a_area(bool trouxeVendas, int? novo, int? fica) => Palco.Abrir(1280, (vm, _) =>
    {
        var (loja, venda) = VendaDaEfd(vm);
        var antes = loja with { Grupos = [venda], VendasComStFora = 3_000, ComprasComStFora = 700 };
        vm.Empresa.Importar(antes, atualizar: false, faltam: 0);

        vm.Empresa.Importar(antes with { Grupos = trouxeVendas ? [venda] : [], VendasComStFora = novo, ComprasComStFora = null }, atualizar: true, faltam: 0);

        Assert.Equal((fica, 700), ((int?)vm.Empresa.Dados!.VendasComStFora, (int?)vm.Empresa.Dados.ComprasComStFora));
        Assert.Single(vm.Empresa.Dados.Grupos);
    });

    /// <summary>Uma EFD só com vendas com ST não gera grupo, e mesmo assim troca as vendas de antes.</summary>
    [Fact]
    public void EFD_so_com_vendas_com_ST_troca_as_vendas_de_antes() => Palco.Abrir(1280, (vm, _) =>
    {
        var (loja, venda) = VendaDaEfd(vm);
        var antes = loja with { Grupos = [venda] };
        vm.Empresa.Importar(antes, atualizar: false, faltam: 0);

        vm.Empresa.Importar(antes with { Grupos = [], VendasComStFora = 900 }, atualizar: true, faltam: 0);

        Assert.Empty(vm.Empresa.Dados!.Grupos);
        Assert.Equal(900, vm.Empresa.Dados.VendasComStFora);
    });
}
