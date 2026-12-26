using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Simulador.App.Base;
using Simulador.App.Paginas;
using Simulador.App.Telas;
using Simulador.Empresa;
using Simulador.Sped;

namespace Simulador.App.Testes;

/// <summary>A página Importar na janela de verdade, com os arquivos inventados que vão dentro do programa.</summary>
public sealed class ImportarTestes
{
    private static void Esperar(Task tarefa)
    {
        var relogio = System.Diagnostics.Stopwatch.StartNew();
        while (!tarefa.IsCompleted)
        {
            Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(30), "a leitura não terminou");
            Palco.Assentar();
        }
        tarefa.GetAwaiter().GetResult();
        Palco.Assentar();
    }

    private static PaginaImportar Abrir(JanelaVM vm, JanelaPrincipal janela, bool ler = true)
    {
        vm.IrAPagina(Pagina.Importar);
        if (ler)
        {
            vm.Importar.Cancelar();
            Esperar(vm.Importar.Ler("ecd-exemplo.txt", () => Texto(Ecd())));
        }
        Palco.Assentar();
        return Palco.Dentro<PaginaImportar>(janela.Conteudo).Single();
    }

    private static Button Botao(DependencyObject onde, string nome) =>
        Palco.Dentro<Button>(onde).First(b => b.IsVisible && (b.Content as string == nome || System.Windows.Automation.AutomationProperties.GetName(b) == nome));

    private static void Clicar(ButtonBase botao)
    {
        botao.RaiseEvent(new(ButtonBase.ClickEvent));
        Palco.Assentar();
    }

    private static Stream Texto(string texto) => new MemoryStream(Encoding.Latin1.GetBytes(texto));

    private static string Ecd(string de = "", string para = "")
    {
        using var leitor = new StreamReader(typeof(ImportarVM).Assembly.GetManifestResourceStream("exemplos/sped/ecd-exemplo.txt")!, Encoding.Latin1);
        var texto = leitor.ReadToEnd();
        Assert.True(de.Length == 0 || texto.Contains(de), de);
        return de.Length == 0 ? texto : texto.Replace(de, para);
    }

    [Theory]
    [InlineData(1280)]
    [InlineData(1024)]
    public void Do_exemplo_a_visao_geral(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        var antes = vm.Venda.ParaSalvar();
        var pagina = Abrir(vm, janela);
        Assert.Equal((true, 9), (vm.Importar.Conferindo, vm.Importar.Faltam));
        Assert.All(vm.Importar.Conferencias, c => Assert.True(c.Bate, c.ToString()));
        Assert.Null(vm.Empresa.Dados);
        Clicar(pagina.BotaoUsar);
        Assert.Equal(Pagina.VisaoGeral, vm.Pagina);
        Assert.Equal((100_000m, "Empresa de exemplo"), (vm.Empresa.Contas!.Hoje.Vendas, vm.Empresa.Dados!.Nome));
        Assert.Equal("9 itens da importação esperam você.", vm.Empresa.Pendencia);
        Assert.Equal(antes, vm.Venda.ParaSalvar());
        Clicar(Botao(janela.Conteudo, "Responder em Importar"));
        Assert.Equal((Pagina.Importar, true), (vm.Pagina, vm.Importar.Conferindo));
    });

    [Fact]
    public void Usar_os_numeros_da_para_desfazer() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Arquivo.Abrir(Exemplo.Loja);
        var antes = vm.Empresa.ParaSalvar();
        Clicar(Abrir(vm, janela).BotaoUsar);
        Assert.NotEqual(antes, vm.Empresa.ParaSalvar());
        vm.Desfazer();
        Assert.Equal(antes, vm.Empresa.ParaSalvar());
    });

    [Fact]
    public void Responder_muda_a_linha_e_passa_para_a_proxima() => Palco.Abrir(1280, (vm, janela) =>
    {
        var pagina = Abrir(vm, janela);
        var primeira = vm.Importar.Pergunta!;
        vm.Importar.Resposta = "abc";
        Clicar(Botao(pagina.PainelDaPergunta, "Responder"));
        Assert.Equal(primeira.Id, vm.Importar.Pergunta!.Id);
        Assert.NotEmpty(vm.Importar.ErroDaResposta);
        vm.Importar.Resposta = "10";
        Assert.Empty(vm.Importar.ErroDaResposta);
        Palco.Teclar(pagina.CampoDaResposta, Key.Enter);
        Palco.Assentar();
        Assert.NotEqual(primeira.Id, vm.Importar.Pergunta!.Id);
        while (vm.Importar.TemPergunta)
        {
            Clicar(Botao(pagina.PainelDaPergunta, "Pular"));
        }
        Assert.False(pagina.PainelDaPergunta.IsVisible);
        Clicar(Botao(pagina, "Rever as perguntas"));
        Assert.Equal(primeira.Id, vm.Importar.Pergunta!.Id);
    });

    [Fact]
    public void Conta_sem_area_pergunta_se_da_credito() => Palco.Abrir(1280, (vm, janela) =>
    {
        var pagina = Abrir(vm, janela);
        vm.Importar.SoFalta = true;
        Palco.Assentar();
        Assert.All(vm.Importar.Linhas, l => Assert.True(l.Falta));
        Assert.Equal(9, vm.Importar.Linhas.Count);
        Clicar(Botao(pagina.Tabela, "Despesas gerais dá crédito"));
        Assert.Equal((8, 8), (vm.Importar.Faltam, vm.Importar.Linhas.Count));
        vm.Importar.Tudo = true;
        Palco.Assentar();
        var linha = vm.Importar.Linhas.Single(l => l.Nome == "Despesas gerais");
        Assert.Equal((true, "lido"), (linha.Respondida, linha.Como));
        vm.Importar.Dizer(linha, null);
        Assert.Equal(9, vm.Importar.Faltam);
    });

    /// <summary>Importar de novo troca o que veio de arquivo. O que a pessoa digitou ou corrigiu fica.</summary>
    [Fact]
    public void Atualizar_guarda_o_que_a_pessoa_corrigiu() => Palco.Abrir(1280, (vm, janela) =>
    {
        Clicar(Abrir(vm, janela).BotaoUsar);
        vm.IrAPagina(Pagina.Compras);
        Palco.Assentar();
        var energia = vm.Empresa.Dados!.Grupos.Single(g => g.Nome == "Energia elétrica");
        vm.Empresa.Compras.Escolhido = vm.Empresa.Compras.Itens.Single(i => i.Grupo.Id == energia.Id);
        vm.Empresa.Compras.Formulario.Valor = "2.500,00";
        vm.Empresa.EmDia();
        Palco.Assentar();
        var corrigida = vm.Empresa.Dados!.Grupos.Single(g => g.Id == energia.Id);
        Assert.Equal((2_500m, OrigemDoDado.Informado), (corrigida.Operacao.Valor, corrigida.Origem));

        var pagina = Abrir(vm, janela);
        Assert.Equal((true, true), (vm.Importar.PodeAtualizar, vm.Importar.Atualizar));
        Clicar(pagina.BotaoUsar);
        var depois = vm.Empresa.Dados!.Grupos;
        Assert.Equal(2_500m, Assert.Single(depois, g => g.Nome == "Energia elétrica").Operacao.Valor);
        Assert.Equal(100_000m, depois.Where(g => g.Area == Area.Vendas).Sum(g => g.Operacao.Valor));
        Assert.Equal(depois.Count, depois.Select(g => g.Id).Distinct().Count());
    });

    /// <summary>Uma EFD sem movimento zerava as vendas, sem dizer nada.</summary>
    [Fact]
    public void Arquivo_sem_vendas_nao_apaga_as_que_ja_estao() => Palco.Abrir(1280, (vm, janela) =>
    {
        Clicar(Abrir(vm, janela).BotaoUsar);
        var antes = vm.Empresa.Dados!;
        vm.Importar.Cancelar();
        const string Vazia = "|0000|006|0|||01112026|30112026|Empresa de exemplo|11222333000181|SP|3550308||00|2|\n|0001|0|\n|0110|2|||9|\n|9999|4|\n";
        var pagina = Abrir(vm, janela, ler: false);
        Esperar(vm.Importar.Ler("vazia.txt", () => Texto(Vazia)));
        Assert.True(vm.Importar.Atualizar, vm.Importar.Erro);
        Assert.Contains(vm.Importar.Avisos, a => a == "Este arquivo não tem vendas.");
        Clicar(pagina.BotaoUsar);
        var depois = vm.Empresa.Dados!;
        Assert.Equal(antes.Grupos.Select(g => g.Id).Order(), depois.Grupos.Select(g => g.Id).Order());
        Assert.Equal((antes.Estoque, antes.OutrasDespesas, antes.DiasParaReceber), (depois.Estoque, depois.OutrasDespesas, depois.DiasParaReceber));
        Assert.Contains("O arquivo não traz vendas, compras, despesas, estoque e outras despesas: ficou o que já estava. Dá para desfazer.", vm.Arquivo.Recado);
    });

    [Fact]
    public void Arquivo_de_outro_CNPJ_nao_atualiza_a_empresa_aberta() => Palco.Abrir(1280, (vm, janela) =>
    {
        Clicar(Abrir(vm, janela).BotaoUsar);
        var cnpj = vm.Empresa.Dados!.Cnpj!;
        var pagina = Abrir(vm, janela, ler: false);
        Esperar(vm.Importar.Ler("outra.txt", () => Texto(Ecd(cnpj, "11222333000181" == cnpj ? "11444777000161" : "11222333000181"))));
        Assert.Equal((false, false), (vm.Importar.PodeAtualizar, vm.Importar.Atualizar));
        Assert.True(pagina.OutraEmpresa.IsVisible);
        Assert.StartsWith("Este arquivo não é de Empresa de exemplo", pagina.OutraEmpresa.Text);
    });

    [Theory]
    [InlineData("isto não é SPED", ErroDoSped.NaoEhSped)]
    [InlineData("|0000|LECF|0012|11222333000181|Empresa|", "Este é o arquivo do Imposto de Renda (ECF). O programa lê a ECD e as duas EFD.")]
    public void O_que_nao_serve_explica_e_continua_em_escolher(string conteudo, string esperado) => Palco.Abrir(1280, (vm, janela) =>
    {
        var pagina = Abrir(vm, janela, ler: false);
        Esperar(vm.Importar.Ler("x.txt", () => Texto(conteudo)));
        Assert.Equal((true, "não serve", esperado), (vm.Importar.Escolhendo, vm.Importar.Situacao, pagina.Problema.Text));
        Esperar(vm.Importar.LerExemplo());
        Assert.Equal((true, ""), (vm.Importar.Conferindo, vm.Importar.Erro));
    });

    [Fact]
    public void Arquivo_cortado_e_arquivo_preso_explicam() => Palco.Abrir(1280, (vm, janela) =>
    {
        Abrir(vm, janela, ler: false);
        var inteira = Ecd();
        Esperar(vm.Importar.Ler("x.txt", () => Texto(inteira[..(inteira.Length / 2)])));
        Assert.Equal(ErroDoSped.Cortado, vm.Importar.Erro);
        Esperar(vm.Importar.Ler("x.txt", () => throw new IOException("preso")));
        Assert.Equal(ImportarVM.NaoLeu, vm.Importar.Erro);
    });

    /// <summary>Um arquivo que nunca acaba: a janela continua viva, a barra aparece, e Cancelar volta ao começo.</summary>
    [Fact]
    public void Cancelar_no_meio_da_leitura() => Palco.Abrir(1280, (vm, janela) =>
    {
        var pagina = Abrir(vm, janela, ler: false);
        var cabeca = Ecd().Split('\n')[0] + "\n";
        var lendo = vm.Importar.Ler("grande.txt", () => new SemFim(Encoding.Latin1.GetBytes(cabeca), Encoding.Latin1.GetBytes("|I200|1|01012025|10|N|\r\n")));
        var relogio = System.Diagnostics.Stopwatch.StartNew();
        while (!vm.Importar.Lendo && relogio.Elapsed < TimeSpan.FromSeconds(10))
        {
            Palco.Assentar();
        }
        Palco.Assentar();
        Assert.True(pagina.ParteLer.IsVisible);
        Clicar(Botao(pagina.ParteLer, "Cancelar"));
        Esperar(lendo);
        Assert.Equal((true, "", "não escolhido"), (vm.Importar.Escolhendo, vm.Importar.Erro, vm.Importar.Situacao));
    });

    [Fact]
    public void Soltar_um_SPED_abre_Importar_e_nao_entra_nos_recentes()
    {
        var pasta = Directory.CreateTempSubdirectory("simulador-");
        var caminho = Path.Combine(pasta.FullName, "ecd.txt");
        File.WriteAllText(caminho, Ecd(), Encoding.Latin1);
        try
        {
            Palco.Abrir(1280, (vm, _) =>
            {
                vm.Arquivo.Soltar([caminho]);
                Assert.Equal(Pagina.Importar, vm.Pagina);
                var relogio = System.Diagnostics.Stopwatch.StartNew();
                while (!vm.Importar.Conferindo && relogio.Elapsed < TimeSpan.FromSeconds(30))
                {
                    Palco.Assentar();
                }
                Assert.Equal((true, "ecd.txt"), (vm.Importar.Conferindo, vm.Importar.Cartoes[0].Arquivo));
            }, new PastaDoPrograma(Path.Combine(pasta.FullName, "programa")));
            // Nem o conteúdo nem o caminho do arquivo ficam no computador.
            Assert.All(Directory.Exists(Path.Combine(pasta.FullName, "programa")) ? Directory.GetFiles(Path.Combine(pasta.FullName, "programa"), "*", SearchOption.AllDirectories) : [],
                f => Assert.DoesNotContain("ecd.txt", File.ReadAllText(f)));
        }
        finally
        {
            pasta.Delete(true);
        }
    }

    [Theory]
    [InlineData(1280)]
    [InlineData(1024)]
    public void Tudo_cabe_e_tem_nome_para_o_leitor(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        var pagina = Abrir(vm, janela);
        var limite = Palco.Onde(pagina, janela).Right;
        Assert.All(Palco.Dentro<TextBlock>(pagina).Where(t => t.IsVisible), t => Assert.True(Palco.Onde(t, janela).Right <= limite + 0.5, t.Text));
        Assert.All(Palco.Dentro<Control>(pagina).Where(c => c.IsVisible && c.Focusable && c is ButtonBase or TextBox),
            c => Assert.False(string.IsNullOrWhiteSpace(UIElementAutomationPeer.CreatePeerForElement(c).GetName()), c.ToString()));
    });

    [Fact]
    public void Sem_empresa_a_pagina_oferece_importar() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.IrAPagina(Pagina.VisaoGeral);
        Palco.Assentar();
        Clicar(Botao(janela.Conteudo, "Importar SPED"));
        Assert.Equal((Pagina.Importar, "Importar SPED"), (vm.Pagina, vm.Titulo));
    });

    private static string Arquivo(string nome)
    {
        using var leitor = new StreamReader(typeof(ImportarVM).Assembly.GetManifestResourceStream($"exemplos/sped/{nome}")!, Encoding.Latin1);
        return leitor.ReadToEnd();
    }

    private static Entrada De(string nome, string texto) => new(nome, () => Texto(texto));

    [Theory]
    [InlineData(1280)]
    [InlineData(1024)]
    public void Tres_arquivos_dao_a_empresa_com_produtos(double largura) => Palco.Abrir(largura, (vm, janela) =>
    {
        var pagina = Abrir(vm, janela, ler: false);
        Clicar(pagina.BotaoExemplo);
        var relogio = System.Diagnostics.Stopwatch.StartNew();
        while (!vm.Importar.Conferindo && relogio.Elapsed < TimeSpan.FromSeconds(30))
        {
            Palco.Assentar();
        }
        Assert.Equal(["lido", "lido", "lido"], vm.Importar.Cartoes.Select(c => c.Situacao));
        Assert.Equal("Mês de 11/2026.", vm.Importar.Cartoes[1].Resumo);
        var limite = Palco.Onde(pagina, janela).Right;
        Assert.All(Palco.Dentro<TextBlock>(pagina).Where(t => t.IsVisible), t => Assert.True(Palco.Onde(t, janela).Right <= limite + 0.5, t.Text));
        Clicar(pagina.BotaoUsar);
        Assert.Equal((100_000m, 12), (vm.Empresa.Contas!.Hoje.Vendas, vm.Empresa.Dados!.Grupos.Count(g => g.Area == Area.Vendas)));
    });

    [Fact]
    public void Pergunta_com_opcoes_mostra_botoes() => Palco.Abrir(1280, (vm, janela) =>
    {
        var pagina = Abrir(vm, janela, ler: false);
        Esperar(vm.Importar.LerExemplo());
        while (!vm.Importar.TemOpcoes && vm.Importar.TemPergunta)
        {
            vm.Importar.Pular();
        }
        Palco.Assentar();
        Assert.Equal("Ateliê Exemplo é do Simples?", vm.Importar.Pergunta!.Texto);
        Assert.False(pagina.CampoDaResposta.IsVisible);
        Clicar(Botao(pagina.PainelDaPergunta, "Não"));
        Assert.NotEqual(RascunhoDaEmpresa.FornecedoresDoSimples, vm.Importar.Pergunta?.Id);
        Clicar(pagina.BotaoUsar);
        Assert.DoesNotContain(vm.Empresa.Dados!.Grupos, g => g.Area == Area.Compras && g.Operacao.Vendedor == Simulador.Motor.RegimeVendedor.SimplesNacional);
    });

    [Fact]
    public void Juntar_outro_arquivo_guarda_o_que_ja_foi_lido_e_respondido() => Palco.Abrir(1280, (vm, janela) =>
    {
        var pagina = Abrir(vm, janela);
        vm.Importar.Dizer(vm.Importar.Linhas.First(l => l.Pergunta), true);
        Assert.Equal(8, vm.Importar.Faltam);
        Esperar(vm.Importar.Ler("compras.txt", () => Texto(Arquivo("efd-icms-ipi-exemplo.txt"))));
        Assert.Equal((true, 8, "lido", "não escolhido", "compras.txt"), (vm.Importar.Conferindo, vm.Importar.Faltam, vm.Importar.Cartoes[0].Situacao, vm.Importar.Cartoes[1].Situacao, vm.Importar.Cartoes[2].Arquivo));
        // O que não serve explica, e o resto continua na tela.
        Esperar(vm.Importar.Ler("foto.png", () => Texto("nada")));
        Assert.Equal((true, ErroDoSped.NaoEhSped, "lido"), (vm.Importar.Conferindo, pagina.ProblemaAoJuntar.Text, vm.Importar.Cartoes[2].Situacao));
        Assert.True(pagina.ProblemaAoJuntar.IsVisible);
    });

    [Fact]
    public void Entre_varios_os_que_servem_entram_e_os_outros_explicam() => Palco.Abrir(1280, (vm, janela) =>
    {
        Abrir(vm, janela, ler: false);
        Esperar(vm.Importar.Ler([De("a.txt", Ecd()), De("b.txt", "nada"), De("c.txt", Arquivo("efd-contribuicoes-exemplo.txt").Replace("11222333000181", "99888777000100"))]));
        Assert.Equal((true, "lido", "não escolhido"), (vm.Importar.Conferindo, vm.Importar.Cartoes[0].Situacao, vm.Importar.Cartoes[1].Situacao));
        Assert.StartsWith($"b.txt: {ErroDoSped.NaoEhSped}", vm.Importar.Erro);
        Assert.Contains("c.txt: Este arquivo é de outra empresa", vm.Importar.Erro);
    });

    [Fact]
    public void Cancelar_ao_juntar_volta_ao_que_ja_estava_lido() => Palco.Abrir(1280, (vm, janela) =>
    {
        Abrir(vm, janela);
        var cabeca = Ecd().Split('\n')[0] + "\n";
        var lendo = vm.Importar.Ler("grande.txt", () => new SemFim(Encoding.Latin1.GetBytes(cabeca), Encoding.Latin1.GetBytes("|I200|1|01012025|10|N|\r\n")));
        var relogio = System.Diagnostics.Stopwatch.StartNew();
        while (!vm.Importar.Lendo && relogio.Elapsed < TimeSpan.FromSeconds(10))
        {
            Palco.Assentar();
        }
        vm.Importar.Cancelar();
        Esperar(lendo);
        Assert.Equal((true, "lido"), (vm.Importar.Conferindo, vm.Importar.Cartoes[0].Situacao));
    });

    /// <summary>A pessoa corrigiu um total que veio da ECD. A EFD traz o mesmo dado por produto: entrar os dois contaria duas vezes.</summary>
    [Fact]
    public void Produto_da_EFD_nao_soma_com_o_total_corrigido_da_ECD() => Palco.Abrir(1280, (vm, janela) =>
    {
        Clicar(Abrir(vm, janela).BotaoUsar);
        vm.IrAPagina(Pagina.Vendas);
        Palco.Assentar();
        vm.Empresa.Vendas.Escolhido = vm.Empresa.Vendas.Itens.First();
        vm.Empresa.Vendas.Formulario.Valor = "120.000,00";
        vm.Empresa.EmDia();
        var pagina = Abrir(vm, janela, ler: false);
        Esperar(vm.Importar.LerExemplo());
        Assert.True(vm.Importar.Atualizar);
        Clicar(pagina.BotaoUsar);
        var grupos = vm.Empresa.Dados!.Grupos;
        Assert.Equal(120_000m, Assert.Single(grupos, g => g.Area == Area.Vendas).Operacao.Valor);
        Assert.Equal(60_000m, grupos.Where(g => g.Area == Area.Compras).Sum(g => g.Operacao.Valor));
    });

    [Fact]
    public void Soltar_varios_SPED_le_todos()
    {
        var pasta = Directory.CreateTempSubdirectory("simulador-");
        try
        {
            string[] nomes = ["ecd-exemplo.txt", "efd-contribuicoes-exemplo.txt", "efd-icms-ipi-exemplo.txt"];
            foreach (var nome in nomes)
            {
                File.WriteAllText(Path.Combine(pasta.FullName, nome), Arquivo(nome), Encoding.Latin1);
            }
            Palco.Abrir(1280, (vm, _) =>
            {
                vm.Arquivo.Soltar([.. nomes.Select(n => Path.Combine(pasta.FullName, n))]);
                var relogio = System.Diagnostics.Stopwatch.StartNew();
                while (!vm.Importar.Conferindo && relogio.Elapsed < TimeSpan.FromSeconds(30))
                {
                    Palco.Assentar();
                }
                Assert.Equal(nomes, vm.Importar.Cartoes.Select(c => c.Arquivo));
            }, new PastaDoPrograma(Path.Combine(pasta.FullName, "programa")));
        }
        finally
        {
            pasta.Delete(true);
        }
    }

    private sealed class SemFim(byte[] cabeca, byte[] linha) : Stream
    {
        private long _onde;

        public override bool CanRead => true;

        public override bool CanSeek => true;

        public override bool CanWrite => false;

        public override long Length => long.MaxValue;

        public override long Position { get => _onde; set => _onde = value; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            for (var i = 0; i < count; i++, _onde++)
            {
                buffer[offset + i] = _onde < cabeca.Length ? cabeca[_onde] : linha[(_onde - cabeca.Length) % linha.Length];
            }
            return count;
        }

        public override void Flush() { }

        public override long Seek(long offset, SeekOrigin origin) => _onde = offset;

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
