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

/// <summary>A página Importar na janela de verdade, com a ECD inventada que vai dentro do programa.</summary>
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
            Esperar(vm.Importar.LerExemplo());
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
    [InlineData("|0000|020|0|01112026|30112026|Empresa|", "Esta é a EFD ICMS/IPI. Esta versão do programa lê só a ECD.")]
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
                Assert.Equal((true, "ecd.txt"), (vm.Importar.Conferindo, vm.Importar.Nome));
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
        Clicar(Botao(janela.Conteudo, "Importar a ECD"));
        Assert.Equal((Pagina.Importar, "Importar SPED"), (vm.Pagina, vm.Titulo));
    });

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
