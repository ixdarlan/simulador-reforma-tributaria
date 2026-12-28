using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.Empresa;
using Simulador.Empresa.Planilha;
using Simulador.Testes.Planilha;

namespace Simulador.App.Testes;

/// <summary>Abrir planilha: escolher as colunas, conferir e trazer. Nada muda na lista antes do fim.</summary>
public sealed class PlanilhaTestes : IDisposable
{
    private const string DaLoja = "Descrição;NCM;Valor total;Alíq. ICMS\nPanela;7323.93.00;1.000,00;18%\nTigela;3924.10.00;300,00;18%\nTigela;3924.10.00;200,00;18%\nTOTAL;;1.500,00;\n";
    private readonly string _pasta = Directory.CreateTempSubdirectory("simulador-").FullName;

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private static string Limpo(string texto) => texto.Replace("\u2060", "").Replace('\u00A0', ' ');

    private static void Esperar(Task tarefa)
    {
        var relogio = Stopwatch.StartNew();
        while (!tarefa.IsCompleted)
        {
            Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(30), "Demorou demais.");
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
        }
        tarefa.GetAwaiter().GetResult();
        Palco.Assentar();
    }

    private static Func<Stream> Texto(string texto) => () => new MemoryStream(Encoding.UTF8.GetBytes(texto));

    private static PlanilhaVM Aberta(JanelaVM vm, ListaDaPlanilha lista, string texto = DaLoja)
    {
        var p = new PlanilhaVM(lista, vm.Arquivo.Colunas);
        Esperar(p.Abrir("loja.csv", Texto(texto)));
        return p;
    }

    private static void ComEmpresa(Action<JanelaVM, JanelaPrincipal> teste, PastaDoPrograma? pasta = null) => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.NovaEmpresa();
        teste(vm, janela);
    }, pasta);

    [Fact]
    public void A_planilha_da_loja_entra_sem_mexer_em_nada() => ComEmpresa((vm, _) =>
    {
        var p = Aberta(vm, vm.Empresa.Vendas.DaPlanilha());
        Assert.True(p.NasColunas);
        Assert.Equal(["A: Descrição", "C: Valor total", "B: NCM", "D: Alíq. ICMS", "Não tem", "Não tem"], p.Campos.Select(c => c.Opcoes.First(o => o.Valor == c.Coluna).Nome));
        Esperar(p.Seguir());
        Assert.Equal("2 produtos, R$ 1.500,00.", Limpo(p.Resposta));
        Assert.Equal(("Trazer 2 produtos", "4", "3", "1"), (p.TextoDoBotao, p.QuantasTodas, p.QuantasEntram, p.QuantasDeFora));
        Assert.Equal("Somar os repetidos: 3 linhas viram 2 produtos", p.TextoDeSomar);
        Assert.Empty(vm.Empresa.Vendas.Itens);
        Esperar(p.Seguir());
        Assert.Equal(["Panela", "Tigela"], vm.Empresa.Vendas.Itens.Select(i => i.Nome));
        Assert.Equal(1500, vm.Empresa.Contas!.Empresa.Grupos.Sum(g => g.Operacao.ValorDaOperacao));
        Assert.Equal("2 linhas, R$ 1.500,00.", Limpo(p.Recado));
    });

    [Fact]
    public void Trocar_e_juntar_se_desfazem_de_uma_vez() => ComEmpresa((vm, _) =>
    {
        vm.Empresa.Vendas.Colar("Produto\tValor\nCopo\t10,00\nPrato\t20,00");
        vm.Empresa.EmDia();
        // Uma mudança pela metade não pode sumir junto com a planilha.
        vm.Empresa.Vendas.Nome = "Copo azul";
        foreach (var trocar in new[] { true, false })
        {
            var p = Aberta(vm, vm.Empresa.Vendas.DaPlanilha());
            Esperar(p.Seguir());
            Assert.Equal((true, false, "Escolha se troca a lista ou se junta a ela."), (p.TemLista, p.PodeSeguir, p.Falta));
            Esperar(p.Seguir());
            Assert.Equal(2, vm.Empresa.Vendas.Itens.Count);
            if (trocar)
            {
                p.VaiTrocar = true;
            }
            else
            {
                p.VaiJuntar = true;
            }
            Esperar(p.Seguir());
            Assert.Equal(trocar ? ["Panela", "Tigela"] : ["Copo azul", "Prato", "Panela", "Tigela"], vm.Empresa.Vendas.Itens.Select(i => i.Nome));
            vm.Empresa.Desfazer();
            Assert.Equal(["Copo azul", "Prato"], vm.Empresa.Vendas.Itens.Select(i => i.Nome));
        }
    });

    [Fact]
    public void Pelo_CFOP_o_que_nao_e_venda_fica_de_fora_e_a_devolucao_nao_se_marca() => ComEmpresa((vm, _) =>
    {
        const string texto = "Produto;NCM;CFOP;Valor\nCopo;3924.10.00;5102;1.000,00\nCopo;3924.10.00;1202;200,00\nBrinde;3924.10.00;5910;50,00\n";
        var p = Aberta(vm, vm.Empresa.Vendas.DaPlanilha(), texto);
        var cfop = p.Campos.First(c => c.Campo == Campo.Cfop);
        Assert.Equal((2, false, "CFOP"), (cfop.Coluna, cfop.Obrigatorio, cfop.Nome));
        Esperar(p.Seguir());
        Assert.Equal([(true, true), (false, false), (false, true)], p.Linhas.Select(l => (l.Entra, l.PodeEntrar)));
        p.Linhas[1].Entra = true;
        Assert.False(p.Linhas[1].Entra);
        Assert.Equal("1 produto, R$ 1.000,00.", Limpo(p.Resposta));
        Esperar(p.Seguir());

        // As colunas lembradas sem o CFOP, como as de antes, não desligam a regra.
        p = Aberta(vm, vm.Empresa.Vendas.DaPlanilha(), texto);
        p.Campos.First(c => c.Campo == Campo.Cfop).Coluna = CampoDaPlanilha.Nenhuma;
        Esperar(p.Seguir());
        p.VaiTrocar = true;
        Esperar(p.Seguir());
        Assert.Equal(2, Aberta(vm, vm.Empresa.Vendas.DaPlanilha(), texto).Campos.First(c => c.Campo == Campo.Cfop).Coluna);
    });

    [Fact]
    public void Preco_sozinho_abre_a_janela_e_avisa() => ComEmpresa((vm, _) =>
    {
        // Arrange
        const string SoPreco = "Produto\tNCM\tPreço\nCopo\t3924.10.00\t10,00";
        var lista = vm.Empresa.Vendas.DaPlanilha();
        var p = new PlanilhaVM(lista, vm.Arquivo.Colunas);

        // Act
        var pede = PlanilhaVM.PedeConferir(lista, SoPreco);
        Esperar(p.Colar(SoPreco));
        Esperar(p.Seguir());

        // Assert
        Assert.True(pede);
        Assert.StartsWith("Li \"Preço\" como o valor do mês", p.Alertas, StringComparison.Ordinal);
    });

    [Fact]
    public void Sem_saber_qual_e_o_valor_pergunta() => ComEmpresa((vm, _) =>
    {
        var p = Aberta(vm, vm.Empresa.Vendas.DaPlanilha(), "Produto;Qtde;Preço;Soma\nCopo;2;10,00;20,00\n");
        Assert.Contains("parece o valor de uma unidade", p.Avisos);
        var valor = p.Campos.First(c => c.Campo == Campo.Valor);
        Assert.Equal(CampoDaPlanilha.Nenhuma, valor.Coluna);
        Esperar(p.Seguir());
        Assert.Equal((true, "Escolha a coluna de Valor do mês."), (p.NasColunas, valor.Erro));
        valor.Coluna = 0;
        Assert.Equal("Esta coluna já é a de Produto. Escolha outra.", valor.Erro);
        Esperar(p.Seguir());
        Assert.True(p.NasColunas);
        valor.Coluna = 3;
        Assert.Empty(valor.Erro);
        Esperar(p.Seguir());
        Assert.Equal("1 produto, R$ 20,00.", Limpo(p.Resposta));
    });

    [Fact]
    public void Lembra_as_colunas_so_com_os_mesmos_titulos() => ComEmpresa((vm, _) =>
    {
        const string texto = "Produto;Preço;Venda\nSegredo;1,00;20,00\n";
        var p = Aberta(vm, vm.Empresa.Vendas.DaPlanilha(), texto);
        p.Campos.First(c => c.Campo == Campo.Valor).Coluna = 1;
        Esperar(p.Seguir());
        Esperar(p.Seguir());
        var guardado = File.ReadAllText(Path.Combine(_pasta, "colunas.json"));
        Assert.DoesNotContain("Segredo", guardado);
        Assert.DoesNotContain("loja.csv", guardado);

        p = Aberta(vm, vm.Empresa.Vendas.DaPlanilha(), texto);
        Assert.Equal((1, "Usei as colunas que você escolheu da última vez."), (p.Campos.First(c => c.Campo == Campo.Valor).Coluna, p.Avisos));
        Assert.Equal(2, Aberta(vm, vm.Empresa.Vendas.DaPlanilha(), texto.Replace("Produto", "Item")).Campos.First(c => c.Campo == Campo.Valor).Coluna);

        vm.Preferencias.GuardarColunas = false;
        Assert.False(File.Exists(Path.Combine(_pasta, "colunas.json")));
        Esperar(p.Seguir());
        p.VaiTrocar = true;
        Esperar(p.Seguir());
        Assert.False(File.Exists(Path.Combine(_pasta, "colunas.json")));
        vm.Preferencias.GuardarColunas = true;
        p = Aberta(vm, vm.Empresa.Vendas.DaPlanilha(), texto);
        Esperar(p.Seguir());
        p.VaiTrocar = true;
        Esperar(p.Seguir());
        Assert.True(File.Exists(Path.Combine(_pasta, "colunas.json")));
        vm.Arquivo.ApagarTudo();
        Assert.False(File.Exists(Path.Combine(_pasta, "colunas.json")));
    }, new(_pasta));

    [Fact]
    public void Abas_linhas_escondidas_e_a_marca_de_cada_linha() => ComEmpresa((vm, _) =>
    {
        var x = new Xlsx().Aba("", "Capa").Aba(Xlsx.Linha(1, "Produto", "Valor") + Xlsx.Linha(2, "Copo", 10) + Xlsx.Linha(3, "Prato", 20).Replace("<row ", "<row hidden=\"1\" ") + Xlsx.Linha(4, "Total", 30), "Vendas")
            .Aba(Xlsx.Linha(1, "Produto", "Valor") + Xlsx.Linha(2, "Faca", 5), "Outra").Gravar().ToArray();
        var p = new PlanilhaVM(vm.Empresa.Vendas.DaPlanilha(), vm.Arquivo.Colunas);
        Esperar(p.Abrir("loja.xlsx", () => new MemoryStream(x)));
        // A primeira só tem a capa.
        Assert.Equal((true, 1), (p.TemAbas, p.QualAba));
        Esperar(p.Seguir());
        Assert.Equal("1 produto, R$ 10,00.", Limpo(p.Resposta));
        Assert.Equal("Incluir 1 linha escondida no Excel", p.TextoDasOcultas);
        var total = p.Linhas.First(l => l.Nome == "Total");
        Assert.Equal("Parece um total.", total.Motivo);
        total.Entra = true;
        Assert.Equal("2 produtos, R$ 40,00.", Limpo(p.Resposta));
        p.ComOcultas = true;
        Esperar(p.Conta);
        // A marca da pessoa continua.
        Assert.Equal("3 produtos, R$ 60,00.", Limpo(p.Resposta));
        p.SoAsDeFora = true;
        Assert.Equal((0, true), (p.Linhas.Count, p.NadaAqui));
        p.Voltar();
        p.QualAba = 2;
        Esperar(p.Conta);
        Esperar(p.Seguir());
        Assert.Equal("1 produto, R$ 5,00.", Limpo(p.Resposta));
        p.Voltar();
        p.QualAba = 0;
        Esperar(p.Conta);
        Assert.Equal((true, false), (p.AbaVazia, p.PodeSeguir));
    });

    [Fact]
    public void Fracao_e_tipo_das_compras_se_perguntam() => ComEmpresa((vm, _) =>
    {
        var p = Aberta(vm, vm.Empresa.Compras.DaPlanilha(), "Produto;Valor;ICMS\nTecido;100,00;0,18\nEnergia;50,00;0,18\n");
        Assert.Equal((true, true, true), (p.PerguntaFracao, p.EhFracao, p.PerguntaTipo));
        p.Tipo = TipoDasCompras.Despesas;
        p.NaoEhFracao = true;
        Esperar(p.Seguir());
        Esperar(p.Seguir());
        Assert.All(vm.Empresa.Compras.Itens, i => Assert.Equal((Area.Despesas, 0.18m), (i.Grupo.Area, i.Grupo.Operacao.Hoje.Icms)));
    });

    [Fact]
    public void Estoque_e_cadastros_tambem_recebem() => ComEmpresa((vm, _) =>
    {
        var p = Aberta(vm, vm.Empresa.EstoqueDaPlanilha(), "Item;Custo;PIS\nPanela;1.000,00;1,65\nArroz;500,00;0\n");
        Esperar(p.Seguir());
        Esperar(p.Seguir());
        Assert.Equal((2, "1.000,00"), (vm.Empresa.Inventario.Count, vm.Empresa.Estoque));
        p = Aberta(vm, vm.Empresa.EstoqueDaPlanilha(), "Item;Custo\nCopo;10,00\n");
        Esperar(p.Seguir());
        p.VaiJuntar = true;
        Esperar(p.Seguir());
        Assert.Equal(["Panela", "Arroz", "Copo"], vm.Empresa.Inventario.Select(i => i.Item.Nome));

        p = Aberta(vm, vm.Cadastros.DaPlanilha(), "Produto;NCM\nLivro;4901.99.00\nSal;9999.99.99\n");
        Esperar(p.Seguir());
        Assert.Equal("2 produtos.", p.Resposta);
        Esperar(p.Seguir());
        p = Aberta(vm, vm.Cadastros.DaPlanilha(), "Produto;NCM\nCopo;3924.10.00\n");
        Esperar(p.Seguir());
        p.VaiJuntar = true;
        Esperar(p.Seguir());
        Assert.Equal(["Livro", "Sal", "Copo"], vm.Cadastros.Linhas.Select(l => l.Nome));
    });

    [Fact]
    public void Cinco_mil_linhas_aparecem_logo_e_o_que_nao_cabe_e_dito() => ComEmpresa((vm, _) =>
    {
        var texto = new StringBuilder("Produto;NCM;Valor\n");
        for (var i = 1; i <= GruposVM.Maximo + 3; i++)
        {
            texto.Append(System.Globalization.CultureInfo.InvariantCulture, $"Produto {i};3924.10.00;10,00\n");
        }
        var relogio = Stopwatch.StartNew();
        var p = Aberta(vm, vm.Empresa.EstoqueDaPlanilha(), texto.ToString());
        Esperar(p.Seguir());
        Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(5), $"{relogio.Elapsed}");
        Assert.Equal("Só cabem 5.000 itens. Os últimos 3 ficam de fora.", p.Falta);
        Esperar(p.Seguir());
        Assert.Equal(GruposVM.Maximo, vm.Empresa.Inventario.Count);
    });

    [Fact]
    public void O_arquivo_que_nao_serve_diz_por_que() => ComEmpresa((vm, _) =>
    {
        var p = Aberta(vm, vm.Empresa.Vendas.DaPlanilha(), "%PDF-1.7");
        Assert.Equal((true, ErroDaPlanilha.NaoEhPlanilha, false), (p.TemErro, p.Erro, p.PodeSeguir));
        Esperar(p.Abrir(Path.Combine(_pasta, "sumiu.xlsx")));
        Assert.Equal(ErroDaPlanilha.Presa, p.Erro);
        Esperar(p.Abrir("sped.csv", Texto("|0000|LECD|")));
        Assert.True(p.EhSped);
        // Outro arquivo, na mesma janela, começa de novo.
        Esperar(p.Abrir("loja.csv", Texto(DaLoja)));
        Assert.Equal((false, true), (p.TemErro, p.NasColunas));
    });

    [Fact]
    public void A_janela_mostra_o_que_ficou_de_fora_e_o_que_falta() => ComEmpresa((vm, _) =>
    {
        const string texto = "Produto;NCM;Valor;CST\nArroz;;10.000,00;000\nCopo;3924.10.00;5.000,00;000\nCerveja;2203.00.00;300,00;060\nDevolução;3924.10.00;-200,00;000\n";
        const string devolucao = "R$ 200,00 em linhas negativas, como devolução ou desconto, não foram descontados.";
        const string substituicao = "Ficou de fora o que tem substituição tributária, R$ 300,00. O programa ainda não faz essa conta.";
        var p = new PlanilhaVM(vm.Empresa.Vendas.DaPlanilha(), vm.Arquivo.Colunas);
        var janela = ForaDaTela.Levar(new JanelaPlanilha(p, _ => null));
        List<string> ditas = [];
        Leitor.Disse += ditas.Add;
        janela.Show();
        try
        {
            Esperar(p.Abrir("loja.csv", Texto(texto)));
            var cst = p.Campos.First(c => c.Campo == Campo.Cst);
            Assert.Equal((3, false, "CST ou CSOSN"), (cst.Coluna, cst.Obrigatorio, cst.Nome));
            Esperar(p.Seguir());

            var alertas = (TextBlock)janela.FindName("Alertas");
            Assert.True(alertas.IsVisible);
            Assert.Equal($"{devolucao}\n{substituicao}\n1 produto sem NCM ou NBS (67% do valor): entra com a tributação integral.", Limpo(alertas.Text));
            Assert.Contains(ditas, d => Limpo(d).Contains(substituicao, StringComparison.Ordinal));
            Assert.Equal("Sem código: entra com a tributação integral.", p.Linhas.First(l => l.Nome == "Arroz").Motivo);
            var cerveja = p.Linhas.First(l => l.Nome == "Cerveja");
            Assert.Equal((false, true, "O programa ainda não faz a conta da substituição tributária."), (cerveja.Entra, cerveja.PodeEntrar, cerveja.Motivo));

            // Marcada pela pessoa, sai do aviso.
            cerveja.Entra = true;
            Assert.Equal($"{devolucao}\n1 produto sem NCM ou NBS (65% do valor): entra com a tributação integral.", Limpo(p.Alertas));
            cerveja.Entra = false;
            Esperar(p.Seguir());
            // Muda o aviso, não a conta.
            Assert.Equal([("Arroz", null, 10_000m), ("Copo", "39241000", 5_000m)], vm.Empresa.Vendas.Itens.Select(i => (i.Nome, i.Grupo.Operacao.Produto, i.Grupo.Operacao.ValorDaOperacao)));
        }
        finally
        {
            Leitor.Disse -= ditas.Add;
            janela.Close();
        }
    });

    [Fact]
    public void Colar_sem_coluna_de_codigo_nao_abre_a_janela_e_o_recado_diz() => ComEmpresa((vm, janela) =>
    {
        List<JanelaPlanilha> abertas = [];
        janela.Mostrar = j => abertas.Add((JanelaPlanilha)j);

        janela.Colar(vm.Empresa.Compras.DaPlanilha(), "Produto\tValor\nCopo\t10,00\nPrato\t20,00");

        Assert.Empty(abertas);
        Assert.Equal($"2 linhas, R$ 30,00. {Colagem.SemColunaDeCodigo}", Limpo(vm.Arquivo.Recado));
    });

    [Fact]
    public void Vendas_e_compras_dizem_que_o_valor_e_do_mes() => ComEmpresa((vm, _) =>
    {
        ListaDaPlanilha[] listas = [vm.Empresa.Vendas.DaPlanilha(), vm.Empresa.Compras.DaPlanilha(), vm.Empresa.EstoqueDaPlanilha(), vm.Empresa.Bens.DaPlanilha()];

        var abertas = listas.Select(l => Aberta(vm, l)).ToList();

        Assert.Equal(["Valor do mês", "Valor do mês", "Custo", "Preço"], abertas.Select(p => p.Campos.First(c => c.Campo == Campo.Valor).Nome));
        abertas.ForEach(p => Esperar(p.Seguir()));
        Assert.Equal([true, true, false, false], abertas.Select(p => p.Complemento.StartsWith("É o valor de um mês.", StringComparison.Ordinal)));
    });

    [Theory]
    [InlineData(100)]
    [InlineData(200)]
    public void A_janela_vai_do_teclado_ao_fim(int zoom) => ComEmpresa((vm, _) =>
    {
        Ampliacao.Aplicar(zoom);
        var p = new PlanilhaVM(vm.Empresa.Vendas.DaPlanilha(), vm.Arquivo.Colunas);
        var janela = ForaDaTela.Levar(new JanelaPlanilha(p, _ => null));
        List<string> ditas = [];
        Leitor.Disse += ditas.Add;
        janela.Show();
        try
        {
            Esperar(p.Abrir("loja.csv", Texto(DaLoja)));
            Assert.Same(p.Campos[0], ((FrameworkElement)FocusManager.GetFocusedElement(janela)).DataContext);
            // Os botões do fim não dependem da rolagem.
            void Avista(FrameworkElement botao)
            {
                var onde = Palco.Onde(botao, janela);
                Assert.True(onde.Bottom <= janela.ActualHeight && onde.Right <= janela.ActualWidth && onde.Height > 0, $"{onde}");
            }
            Avista(janela.Principal);
            Avista(janela.Cancelar);
            Assert.All(Palco.Dentro<ComboBox>(janela).Where(c => c.IsVisible), c => Assert.NotEmpty(System.Windows.Automation.AutomationProperties.GetName(c)));
            Esperar(p.Seguir());
            Assert.Contains(ditas, d => Limpo(d) == "2 produtos, R$ 1.500,00.");
            Avista(janela.Principal);
            janela.Linhas.SelectedIndex = 0;
            Palco.Teclar(janela.Linhas, Key.Space);
            Assert.Equal("1 produto, R$ 500,00.", Limpo(p.Resposta));
            Assert.Equal("Linha 2, Panela, 1.000,00. Fica de fora.", p.Linhas[0].Leitura);
            Esperar(p.Seguir());
            Assert.False(janela.IsVisible);
            Assert.Single(vm.Empresa.Vendas.Itens);
        }
        finally
        {
            Leitor.Disse -= ditas.Add;
            janela.Close();
        }
    });

    [Fact]
    public void Botao_arquivo_solto_e_colagem_abrem_a_mesma_janela() => ComEmpresa((vm, janela) =>
    {
        List<JanelaPlanilha> abertas = [];
        janela.Mostrar = j => abertas.Add((JanelaPlanilha)j);
        var caminho = Path.Combine(_pasta, "loja.csv");
        File.WriteAllText(caminho, DaLoja);
        janela.EscolherPlanilha = _ => caminho;

        vm.Arquivo.Soltar([caminho]);
        Assert.Empty(abertas);
        Assert.StartsWith("É uma planilha. Abra antes a página", vm.Arquivo.Recado);

        foreach (var (pagina, titulo) in new[] { (Pagina.Vendas, "Vendas da planilha"), (Pagina.Compras, "Compras e despesas da planilha"), (Pagina.Estoque, "Estoque da planilha"), (Pagina.Contratos, "Contratos da planilha"), (Pagina.Cadastros, "Produtos da planilha") })
        {
            vm.Ir(pagina);
            Palco.Assentar();
            abertas.Clear();
            Palco.Dentro<Button>(janela).First(b => b.Name == "BotaoPlanilha" && b.IsVisible).RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            vm.Arquivo.Soltar([caminho]);
            Assert.Equal(2, abertas.Count);
            Assert.All(abertas, a => Assert.Equal(titulo, ((PlanilhaVM)a.DataContext).Titulo));
            abertas.ForEach(a => a.Close());
        }

        vm.Ir(Pagina.Vendas);
        abertas.Clear();
        void Colar(string texto) => janela.Colar(vm.Empresa.Vendas.DaPlanilha(), texto);
        Colar("Produto\tValor\nCopo\t10,00");
        Assert.Empty(abertas);
        Assert.Equal($"1 linha, R$ 10,00. {Colagem.SemColunaDeCodigo}", Limpo(vm.Arquivo.Recado));
        // Já há um: a pessoa diz se troca ou se junta.
        Colar("Produto\tValor\nPrato\t10,00");
        var p = (PlanilhaVM)Assert.Single(abertas).DataContext;
        Esperar(p.Conta);
        Assert.Equal((true, false), (p.Conferindo, p.EhArquivo));
        Assert.Single(vm.Empresa.Vendas.Itens);
        abertas[0].Close();
    });

    [Theory]
    [InlineData("planilha", "Abrir planilha")]
    [InlineData("excel", "Colar do Excel")]
    [InlineData("colar", "Colar do Excel")]
    [InlineData("colunas", "Abrir planilha")]
    public void A_busca_acha_e_leva_a_uma_lista(string texto, string primeiro) => Palco.Abrir(1280, (vm, janela) =>
    {
        Assert.Contains(primeiro, vm.IrPara.Buscar(texto).Take(2).Select(d => d.Titulo));
        List<string> abertas = [];
        janela.EscolherPlanilha = _ => Path.Combine(_pasta, "nao-ha.csv");
        janela.Mostrar = j => abertas.Add(((PlanilhaVM)j.DataContext).Titulo);
        var abrir = vm.IrPara.Buscar("abrir planilha")[0];
        // Sem empresa, só Cadastros recebe planilha.
        abrir.Ir();
        Assert.Equal(Pagina.Cadastros, vm.Pagina);
        vm.NovaEmpresa();
        vm.Ir(Pagina.Resultado);
        abrir.Ir();
        Assert.Equal((Pagina.Vendas, "Produtos da planilha, Vendas da planilha"), (vm.Pagina, string.Join(", ", abertas)));
    });

    [Fact]
    public void O_sped_com_nome_de_planilha_vai_para_importar() => ComEmpresa((vm, janela) =>
    {
        var caminho = Path.Combine(_pasta, "ecd.csv");
        File.WriteAllText(caminho, "|0000|LECF|0012|");
        janela.Mostrar = j =>
        {
            var p = (PlanilhaVM)j.DataContext;
            Esperar(p.Conta);
            Assert.True(p.EhSped);
            p.IrParaSped();
        };
        vm.Ir(Pagina.Vendas);
        vm.Arquivo.Soltar([caminho]);
        Palco.Assentar();
        Assert.Equal(Pagina.Importar, vm.Pagina);
    });
}
