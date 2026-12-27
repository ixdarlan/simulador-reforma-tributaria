using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.Parametros;

namespace Simulador.App.Testes;

/// <summary>Salvar, recentes, preferências e o que volta depois de uma queda. Cada teste tem a pasta dele.</summary>
public sealed class ArquivosTestes : IDisposable
{
    private static readonly TabelasEmbutidas Tabelas = TabelasEmbutidas.Carregar();

    private readonly string _raiz = Directory.CreateTempSubdirectory("simulador-").FullName;

    private readonly List<JanelaVM> _abertas = [];

    private DateTimeOffset _agora = new(2026, 12, 25, 14, 32, 0, TimeSpan.FromHours(-3));

    private string DoPrograma => Path.Combine(_raiz, "programa");

    public void Dispose()
    {
        // Enquanto uma janela está aberta, a trava dela não se apaga.
        _abertas.ForEach(vm => vm.Arquivo.Cair());
        Directory.Delete(_raiz, recursive: true);
    }

    private JanelaVM Nova(string? pasta = null)
    {
        _abertas.Add(new(Tabelas, new(pasta ?? DoPrograma), () => _agora));
        return _abertas[^1];
    }

    private string Exemplo(string exemplo, string nome, [CallerFilePath] string aqui = "")
    {
        var caminho = Path.Combine(_raiz, nome);
        File.Copy(Path.Combine(Path.GetDirectoryName(aqui)!, "..", "..", "exemplos", exemplo + ".json"), caminho);
        return caminho;
    }

    private void Digitar(JanelaVM vm, string valor)
    {
        _agora = _agora.AddSeconds(5);
        vm.Venda.Formulario.Valor = valor;
        vm.Venda.EmDia();
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateHardLinkW")]
    private static extern bool CreateHardLink(string novo, string existente, IntPtr seguranca);

    private string[] NaPasta() => Directory.Exists(DoPrograma) ? [.. Directory.GetFiles(DoPrograma).Select(Path.GetFileName).Order()!] : [];

    [Fact]
    public void Salvar_grava_no_arquivo_aberto()
    {
        var vm = Nova();
        var loja = Exemplo("servico", "Loja.json");
        Assert.True(vm.Arquivo.Abrir(loja));
        Digitar(vm, "3.000,00");
        Assert.True(vm.Arquivo.TemMudancas);
        Assert.True(vm.Arquivo.Salvar());
        Assert.Equal(vm.Venda.ParaSalvar(), File.ReadAllText(loja));
        Assert.False(vm.Arquivo.TemMudancas);
        Assert.Equal("Salvo em Loja.json.", vm.Arquivo.Recado);
        Assert.Equal([loja], Directory.GetFiles(_raiz));
        // Um arquivo com nome parecido, na mesma pasta, não é do programa.
        File.WriteAllText(loja + ".tmp", "meu");
        Assert.True(vm.Arquivo.Salvar());
        Assert.Equal("meu", File.ReadAllText(loja + ".tmp"));
    }

    [Fact]
    public void Salvar_como_troca_o_arquivo_aberto()
    {
        var vm = Nova();
        var loja = Exemplo("servico", "Loja.json");
        var antes = File.ReadAllText(loja);
        vm.Arquivo.Abrir(loja);
        Digitar(vm, "3.000,00");
        var outra = Path.Combine(_raiz, "Outra.json");
        Assert.True(vm.Arquivo.Salvar(outra));
        Assert.Equal((outra, "Outra.json"), (vm.Arquivo.Caminho, vm.Arquivo.Nome));
        Digitar(vm, "4.000,00");
        Assert.True(vm.Arquivo.Salvar());
        Assert.Equal(vm.Venda.ParaSalvar(), File.ReadAllText(outra));
        Assert.Equal(antes, File.ReadAllText(loja));
    }

    [Fact]
    public void Sem_conseguir_gravar_o_arquivo_antigo_continua_inteiro()
    {
        var vm = Nova();
        var loja = Exemplo("servico", "Loja.json");
        var antes = File.ReadAllText(loja);
        vm.Arquivo.Abrir(loja);
        Digitar(vm, "3.000,00");
        using (File.Open(loja, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.False(vm.Arquivo.Salvar());
        }
        Assert.Equal("Não consegui gravar o arquivo. Veja se ele está aberto em outro programa.", vm.Arquivo.Recado);
        Assert.True(vm.Arquivo.TemMudancas);
        Assert.Equal(antes, File.ReadAllText(loja));
        Assert.Equal([loja], Directory.GetFiles(_raiz));
    }

    /// <summary>
    /// Grava ao lado e troca: se a luz cair no meio, um dos dois arquivos está inteiro.
    /// O segundo nome continua no arquivo antigo quando ele é trocado, e mudaria junto se fosse escrito por cima.
    /// </summary>
    [Fact]
    public void Salvar_troca_o_arquivo_em_vez_de_escrever_por_cima()
    {
        var vm = Nova();
        var loja = Exemplo("servico", "Loja.json");
        var (antes, segundoNome) = (File.ReadAllText(loja), Path.Combine(_raiz, "Segundo nome.json"));
        Assert.True(CreateHardLink(segundoNome, loja, IntPtr.Zero));
        vm.Arquivo.Abrir(loja);
        Digitar(vm, "3.000,00");
        Assert.True(vm.Arquivo.Salvar());
        Assert.Equal((vm.Venda.ParaSalvar(), antes), (File.ReadAllText(loja), File.ReadAllText(segundoNome)));
    }

    /// <summary>Com um campo errado, o que se salva é a última conta certa. O programa diz isso.</summary>
    [Fact]
    public void Salvar_com_um_campo_errado_avisa()
    {
        var vm = Nova();
        var loja = Path.Combine(_raiz, "Loja.json");
        Digitar(vm, "3.000,00");
        Digitar(vm, "três mil");
        Assert.True(vm.Arquivo.Salvar(loja));
        Assert.Equal("Salvo em Loja.json, sem o campo com erro.", vm.Arquivo.Recado);
        Assert.Contains("\"valor\": \"3000\"", File.ReadAllText(loja));
    }

    [Fact]
    public void Nova_venda_volta_ao_comeco_e_se_desfaz()
    {
        var vm = Nova();
        var loja = Exemplo("servico", "Loja.json");
        vm.Arquivo.Abrir(loja);
        vm.Arquivo.Nova();
        Assert.Equal((null, false, "1.000,00", true), (vm.Arquivo.Caminho, vm.Arquivo.TemMudancas, vm.Venda.Formulario.Valor, vm.Venda.Formulario.Mercadoria));
        vm.Arquivo.Desfazer();
        Assert.Equal((loja, true), (vm.Arquivo.Caminho, vm.Venda.Formulario.Servico));
        var limpa = Nova();
        limpa.Arquivo.Nova();
        Assert.False(limpa.Arquivo.PodeDesfazer);
    }

    /// <summary>O relatório de outra venda não pode sair com o cliente desta. Quem assina é o mesmo.</summary>
    [Fact]
    public void Outra_venda_sai_sem_o_cliente_do_relatorio()
    {
        var vm = Nova();
        (vm.Venda.Relatorio.Cliente, vm.Venda.Relatorio.Responsavel) = ("Padaria Exemplo", "Ana Souza");

        vm.Arquivo.Abrir(Exemplo("servico", "Loja.json"));
        var aoAbrir = (vm.Venda.Relatorio.Cliente, vm.Venda.Relatorio.Responsavel);
        vm.Venda.Relatorio.Cliente = "Padaria Exemplo";
        vm.Arquivo.Nova();

        Assert.Equal(("", "Ana Souza"), aoAbrir);
        Assert.Equal(("", "Ana Souza"), (vm.Venda.Relatorio.Cliente, vm.Venda.Relatorio.Responsavel));
    }

    [Fact]
    public void Onze_recentes_guardam_dez()
    {
        var vm = Nova();
        var caminhos = Enumerable.Range(1, 11).Select(n => Exemplo("servico", $"Venda {n}.json")).ToList();
        caminhos.ForEach(c => Assert.True(vm.Arquivo.Abrir(c)));
        Assert.Equal(caminhos.Skip(1).Reverse(), vm.Arquivo.Recentes.Caminhos);
        // Abrir de novo traz para o começo, sem repetir. O Windows não separa maiúscula de minúscula.
        vm.Arquivo.Abrir(caminhos[4].ToUpperInvariant());
        Assert.Equal((10, caminhos[4].ToUpperInvariant()), (vm.Arquivo.Recentes.Caminhos.Count, vm.Arquivo.Recentes.Caminhos[0]));
        Assert.DoesNotContain(caminhos[4], vm.Arquivo.Recentes.Caminhos);
        Assert.Equal(vm.Arquivo.Recentes.Caminhos, Nova().Arquivo.Recentes.Caminhos);
    }

    [Fact]
    public void Duas_janelas_dividem_a_lista_de_recentes()
    {
        var (uma, outra) = (Nova(), Nova());
        var (a, b) = (Exemplo("servico", "A.json"), Exemplo("arroz", "B.json"));
        uma.Arquivo.Abrir(a);
        outra.Arquivo.Abrir(b);
        Assert.Equal([b, a], uma.Arquivo.Recentes.Caminhos);
    }

    /// <summary>A última pasta muda a cada arquivo aberto. Isso não pode desfazer o tema escolhido na outra janela.</summary>
    [Fact]
    public void Duas_janelas_nao_apagam_a_preferencia_uma_da_outra()
    {
        var (uma, outra) = (Nova(), Nova());
        uma.Preferencias.Tema = TemaEscolhido.Escuro;
        outra.Arquivo.Abrir(Exemplo("servico", "Loja.json"));
        Assert.Equal((TemaEscolhido.Escuro, _raiz), (Nova().Preferencias.Tema, Nova().Preferencias.UltimaPasta));
        Assert.Equal(TemaEscolhido.Escuro, outra.Preferencias.Tema);
    }

    [Fact]
    public async Task Arquivo_que_sumiu_se_explica_e_sai_da_lista()
    {
        var vm = Nova();
        var (loja, outra) = (Exemplo("servico", "Loja.json"), Exemplo("arroz", "Outra.json"));
        vm.Arquivo.Abrir(loja);
        vm.Arquivo.Abrir(outra);
        File.Delete(loja);
        Assert.False(vm.Arquivo.Abrir(loja));
        Assert.Equal("Loja.json não está mais nesta pasta.", vm.Arquivo.Recado);
        Assert.Equal((outra, 2), (vm.Arquivo.Caminho, vm.Arquivo.Recentes.Caminhos.Count));

        var linhas = vm.Arquivo.Recentes.Caminhos.Select(c => new ArquivoRecente(c)).ToList();
        await Task.WhenAll(linhas.Select(l => l.Conferir()));
        Assert.Equal([(false, Path.GetFileName(_raiz)), (true, "Não está mais nesta pasta. Tirar da lista")], linhas.Select(l => (l.Sumiu, l.Detalhe)));
        vm.Arquivo.Abrir(linhas[1]);
        Assert.Equal([outra], vm.Arquivo.Recentes.Caminhos);
        vm.Arquivo.Nova();
        vm.Arquivo.Abrir(linhas[0]);
        Assert.Equal(outra, vm.Arquivo.Caminho);
    }

    [Fact]
    public void Recentes_desligados_nao_deixam_rastro()
    {
        var vm = Nova();
        vm.Arquivo.Abrir(Exemplo("servico", "Loja.json"));
        Assert.Equal(_raiz, vm.Preferencias.UltimaPasta);
        vm.Preferencias.GuardarRecentes = false;
        Assert.Empty(vm.Arquivo.Recentes.Caminhos);
        vm.Arquivo.Abrir(Exemplo("arroz", "Outra.json"));
        Assert.Empty(vm.Arquivo.Recentes.Caminhos);
        Assert.Null(vm.Preferencias.UltimaPasta);
        Assert.DoesNotContain("recentes.json", NaPasta());
    }

    [Fact]
    public void Queda_oferece_so_a_janela_que_caiu()
    {
        var (caiu, aberta) = (Nova(), Nova());
        Digitar(caiu, "2.000,00");
        Digitar(aberta, "3.000,00");
        _agora = new(2026, 12, 25, 14, 32, 10, TimeSpan.FromHours(-3));
        caiu.Arquivo.Proteger();
        aberta.Arquivo.Proteger();
        Assert.Equal(["recuperacao-1.json", "recuperacao-1.trava", "recuperacao-2.json", "recuperacao-2.trava"], NaPasta());
        caiu.Arquivo.Cair();

        var nova = Nova();
        Assert.Equal("O programa fechou antes de salvar a venda de R$ 2.000,00, às 14h32.", nova.Arquivo.Queda);
        // Quem abre ao mesmo tempo não recebe a mesma oferta.
        Assert.Equal("", Nova().Arquivo.Queda);
        nova.Arquivo.Recuperar();
        Assert.Equal(("2.000,00", true, ""), (nova.Venda.Formulario.Valor, nova.Arquivo.TemMudancas, nova.Arquivo.Queda));
        nova.Arquivo.Desfazer();
        Assert.Equal("1.000,00", nova.Venda.Formulario.Valor);
    }

    /// <summary>Recuperou e caiu de novo, antes de qualquer mudança: a venda continua guardada.</summary>
    [Fact]
    public void Cair_logo_depois_de_recuperar_nao_perde()
    {
        var vm = Nova();
        Digitar(vm, "2.000,00");
        vm.Arquivo.Proteger();
        vm.Arquivo.Cair();
        var outra = Nova();
        outra.Arquivo.Recuperar();
        outra.Arquivo.Cair();
        Assert.Contains("R$ 2.000,00", Nova().Arquivo.Queda);
    }

    [Fact]
    public void Duas_quedas_sao_oferecidas_uma_por_vez()
    {
        var (a, b) = (Nova(), Nova());
        Digitar(a, "2.000,00");
        Digitar(b, "3.000,00");
        a.Arquivo.Proteger();
        b.Arquivo.Proteger();
        a.Arquivo.Cair();
        b.Arquivo.Cair();
        var vm = Nova();
        Assert.Contains("R$ 2.000,00", vm.Arquivo.Queda);
        vm.Arquivo.Descartar();
        Assert.Contains("R$ 3.000,00", vm.Arquivo.Queda);
        Assert.Equal("1.000,00", vm.Venda.Formulario.Valor);
        vm.Arquivo.Descartar();
        Assert.Equal("", vm.Arquivo.Queda);
        vm.Arquivo.Fechar();
        Assert.Empty(NaPasta());
    }

    /// <summary>Fechar sem responder não é descartar.</summary>
    [Fact]
    public void Oferta_sem_resposta_volta_na_proxima_vez()
    {
        var vm = Nova();
        Digitar(vm, "2.000,00");
        vm.Arquivo.Proteger();
        vm.Arquivo.Cair();
        var outra = Nova();
        outra.Arquivo.Fechar();
        Assert.Contains("R$ 2.000,00", Nova().Arquivo.Queda);
    }

    [Fact]
    public void Recuperar_lembra_o_arquivo_e_o_dia()
    {
        var vm = Nova();
        var loja = Exemplo("servico", "Loja.json");
        vm.Arquivo.Abrir(loja);
        Digitar(vm, "2.000,00");
        vm.Arquivo.Proteger();
        vm.Arquivo.Cair();
        _agora = _agora.AddDays(2);
        var outra = Nova();
        Assert.Equal("O programa fechou antes de salvar a venda de R$ 2.000,00 (Loja.json), em 25/12/2026, às 14h32.", outra.Arquivo.Queda);
        outra.Arquivo.Recuperar();
        Assert.Equal((loja, true), (outra.Arquivo.Caminho, outra.Arquivo.TemMudancas));
        Assert.True(outra.Arquivo.Salvar());
        Assert.Contains("\"valor\": \"2000\"", File.ReadAllText(loja));
    }

    [Fact]
    public void Fechar_normal_apaga_a_recuperacao()
    {
        var vm = Nova();
        Digitar(vm, "2.000,00");
        vm.Arquivo.Proteger();
        Assert.Contains("recuperacao-1.json", NaPasta());
        vm.Arquivo.Fechar();
        Assert.Empty(NaPasta());
    }

    [Fact]
    public void Recuperacao_some_ao_salvar_e_ao_desfazer_tudo()
    {
        var vm = Nova();
        Digitar(vm, "2.000,00");
        vm.Arquivo.Proteger();
        vm.Arquivo.Salvar(Path.Combine(_raiz, "Loja.json"));
        Assert.DoesNotContain("recuperacao-1.json", NaPasta());
        Digitar(vm, "3.000,00");
        vm.Arquivo.Proteger();
        Assert.Contains("recuperacao-1.json", NaPasta());
        vm.Arquivo.Desfazer();
        vm.Arquivo.Proteger();
        Assert.DoesNotContain("recuperacao-1.json", NaPasta());
        Digitar(vm, "4.000,00");
        vm.Arquivo.Proteger();
        // Desligou: o que já estava guardado some na hora.
        vm.Preferencias.GuardarRecuperacao = false;
        Assert.DoesNotContain("recuperacao-1.json", NaPasta());
        Digitar(vm, "5.000,00");
        vm.Arquivo.Proteger();
        Assert.DoesNotContain("recuperacao-1.json", NaPasta());
    }

    [Fact]
    public void Lista_de_produtos_salva_fecha_reabre_e_continua()
    {
        // Arrange
        var vm = Nova();
        vm.Cadastros.Colar("Produto\tNCM\nTigela\t39241000\nPacote\t96190000");
        var linha = vm.Cadastros.Linhas[1];
        linha.Escolhida = linha.Opcoes[1].Valor;
        var caminho = Path.Combine(_raiz, "cadastro.json");

        // Act
        Assert.True(vm.Cadastros.TemMudancas);
        Assert.True(vm.Arquivo.Salvar(vm.Cadastros, caminho));
        var outra = Nova();
        var abriu = outra.Arquivo.Abrir(caminho);

        // Assert
        Assert.True(abriu);
        Assert.Equal((false, false), (vm.Cadastros.TemMudancas, outra.Cadastros.TemMudancas));
        Assert.Equal((Pagina.Cadastros, "cadastro.json"), (outra.Pagina, outra.Cadastros.NomeDoArquivo));
        Assert.Equal(vm.Cadastros.Linhas.Select(l => (l.Nome, l.Classificacao)), outra.Cadastros.Linhas.Select(l => (l.Nome, l.Classificacao)));
        Assert.Contains(caminho, outra.Arquivo.Recentes.Caminhos);
    }

    [Fact]
    public void Trocar_a_lista_solta_o_arquivo_e_desistir_mantem_a_que_estava()
    {
        // Arrange
        var vm = Nova();
        vm.Cadastros.Colar("Produto\tNCM\nTigela\t39241000");
        vm.Arquivo.Salvar(vm.Cadastros, Path.Combine(_raiz, "cadastro.json"));

        // Act
        vm.Cadastros.Colar("Produto\tNCM\nCaneca\t39241000");
        var trocada = (vm.Cadastros.Caminho, vm.Cadastros.TemMudancas);
        vm.Arquivo.PodeTrocar = oQue => oQue != Trabalho.Cadastros;
        vm.Cadastros.Colar("Produto\tNCM\nCopo\t39241000");

        // Assert
        Assert.Equal((null, true), trocada);
        Assert.Equal("Caneca", Assert.Single(vm.Cadastros.Linhas).Nome);
    }

    [Fact]
    public void Lista_nao_salva_volta_depois_de_uma_queda_em_arquivo_separado()
    {
        // Arrange
        var caiu = Nova();
        caiu.Cadastros.Colar("Produto\tNCM\nTigela\t39241000\nCaneca\t39241000");
        caiu.Arquivo.Proteger();
        Assert.Equal(["cadastro-1.json", "recuperacao-1.trava"], NaPasta());
        caiu.Arquivo.Cair();

        // Act
        var nova = Nova();
        var oferta = nova.Arquivo.Queda;
        nova.Arquivo.Recuperar();

        // Assert
        Assert.Equal("O programa fechou antes de salvar a lista de 2 produtos, às 14h32.", oferta);
        Assert.Equal((2, true, Pagina.Cadastros), (nova.Cadastros.Linhas.Count, nova.Cadastros.TemMudancas, nova.Pagina));
        Assert.Equal("", Nova().Arquivo.Queda);
    }

    [Fact]
    public void Lista_salva_ou_com_a_recuperacao_desligada_nao_fica_guardada()
    {
        // Arrange
        var vm = Nova();
        vm.Cadastros.Colar("Produto\tNCM\nTigela\t39241000");
        vm.Arquivo.Proteger();

        // Act
        vm.Arquivo.Salvar(vm.Cadastros, Path.Combine(_raiz, "cadastro.json"));
        var salva = NaPasta();
        vm.Cadastros.Colar("Produto\tNCM\nCaneca\t39241000");
        vm.Arquivo.Proteger();
        vm.Preferencias.GuardarRecuperacao = false;

        // Assert
        Assert.DoesNotContain("cadastro-1.json", salva);
        Assert.DoesNotContain("cadastro-1.json", NaPasta());
    }

    [Fact]
    public void Fechar_com_a_lista_por_salvar_pergunta_por_ela() => Palco.Abrir(1280, (vm, janela) =>
    {
        // Arrange
        var perguntas = new List<string>();
        janela.Perguntar = p =>
        {
            perguntas.Add(p);
            return perguntas.Count == 1 ? null : false;
        };
        vm.IrAPagina(Pagina.Cadastros);
        vm.Cadastros.Colar("Produto\tNCM\nTigela\t39241000");
        Palco.Assentar();

        // Act
        janela.Close();

        // Assert
        Assert.Equal(["Salvar a lista de produtos antes de fechar?"], perguntas);
        Assert.True(janela.IsVisible);
        Assert.Equal(("Alterações não salvas na lista", "Salvar esta lista (Ctrl+S)"), (vm.Situacao, vm.DicaDeSalvar));
    });

    [Fact]
    public void Recuperacao_estragada_some_sem_oferecer()
    {
        Directory.CreateDirectory(DoPrograma);
        File.WriteAllText(Path.Combine(DoPrograma, "recuperacao-1.json"), "{ pela metade");
        var vm = Nova();
        Assert.Equal("", vm.Arquivo.Queda);
        vm.Arquivo.Fechar();
        Assert.Empty(NaPasta());
    }

    /// <summary>Um arquivo no lugar da pasta: o Windows recusa criar qualquer coisa ali.</summary>
    [Fact]
    public void Pasta_sem_permissao_nao_derruba_o_programa()
    {
        var ocupado = Path.Combine(_raiz, "ocupado");
        File.WriteAllText(ocupado, "");
        var vm = Nova(ocupado);
        var loja = Exemplo("servico", "Loja.json");
        Assert.True(vm.Arquivo.Abrir(loja));
        vm.Preferencias.Tema = TemaEscolhido.Escuro;
        Digitar(vm, "2.000,00");
        vm.Arquivo.Proteger();
        Assert.Equal((TemaEscolhido.Escuro, 1), (vm.Preferencias.Tema, vm.Arquivo.Recentes.Caminhos.Count));
        Assert.Contains(ocupado, vm.Preferencias.Motivo);
        vm.Arquivo.Fechar();
        Assert.Equal("", Nova().Preferencias.Motivo);
    }

    [Theory]
    [InlineData("{ pela metade")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{ \"tema\": \"roxo\" }")]
    public void Preferencia_estragada_volta_ao_padrao(string texto)
    {
        Directory.CreateDirectory(DoPrograma);
        File.WriteAllText(Path.Combine(DoPrograma, "preferencias.json"), texto);
        File.WriteAllText(Path.Combine(DoPrograma, "recentes.json"), texto);
        var vm = Nova();
        Assert.Equal((TemaEscolhido.Windows, true, true), (vm.Preferencias.Tema, vm.Preferencias.GuardarRecentes, vm.Preferencias.GuardarRecuperacao));
        Assert.Empty(vm.Arquivo.Recentes.Caminhos);
        vm.Preferencias.Tema = TemaEscolhido.Claro;
        Assert.Equal(TemaEscolhido.Claro, Nova().Preferencias.Tema);
    }

    [Fact]
    public void Apagar_tudo_nao_deixa_nada()
    {
        var vm = Nova();
        vm.Arquivo.Abrir(Exemplo("servico", "Loja.json"));
        vm.Preferencias.Tema = TemaEscolhido.Escuro;
        Digitar(vm, "2.000,00");
        vm.Arquivo.Proteger();
        Assert.Equal(["preferencias.json", "recentes.json", "recuperacao-1.json", "recuperacao-1.trava"], NaPasta());
        vm.Arquivo.ApagarTudo();
        Assert.Equal(["recuperacao-1.trava"], NaPasta());
        Assert.Equal(TemaEscolhido.Windows, vm.Preferencias.Tema);
        Assert.Empty(vm.Arquivo.Recentes.Caminhos);
    }

    [Fact]
    public void Fechar_com_mudanca_pergunta() => Palco.Abrir(1280, (vm, janela) =>
    {
        var perguntas = new List<string>();
        bool? resposta = null;
        janela.Perguntar = pergunta =>
        {
            perguntas.Add(pergunta);
            return resposta;
        };
        var loja = Exemplo("servico", "Loja.json");
        vm.Arquivo.Abrir(loja);
        vm.Venda.Formulario.Valor = "3.000,00";
        // Cancelar deixa tudo como estava.
        janela.Close();
        Assert.True(janela.IsVisible);
        resposta = true;
        janela.Close();
        Assert.False(janela.IsVisible);
        Assert.Contains("\"valor\": \"3000\"", File.ReadAllText(loja));
        Assert.Equal(["Salvar as mudanças em Loja.json?", "Salvar as mudanças em Loja.json?"], perguntas);
    });

    /// <summary>Quem pediu para salvar não pode perder a venda porque o arquivo estava preso.</summary>
    [Fact]
    public void Fechar_sem_conseguir_salvar_nao_fecha() => Palco.Abrir(1280, (vm, janela) =>
    {
        var loja = Exemplo("servico", "Loja.json");
        vm.Arquivo.Abrir(loja);
        vm.Venda.Formulario.Valor = "3.000,00";
        janela.Perguntar = _ => true;
        using (File.Open(loja, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            janela.Close();
        }
        Assert.True(janela.IsVisible);
        Assert.Equal(ArquivoVM.NaoGravou, vm.Arquivo.Recado);
        janela.Close();
        Assert.False(janela.IsVisible);
    });

    [Fact]
    public void Fechar_sem_mudanca_nao_pergunta() => Palco.Abrir(1280, (vm, janela) =>
    {
        janela.Perguntar = _ => throw new InvalidOperationException("não era para perguntar");
        vm.Arquivo.Abrir(Exemplo("servico", "Loja.json"));
        vm.Venda.Periodo = "2033";
        janela.Close();
        Assert.False(janela.IsVisible);
    });

    /// <summary>O Windows está desligando: não dá tempo de perguntar. A venda fica guardada para a próxima vez.</summary>
    [Fact]
    public void Fim_de_sessao_guarda_em_vez_de_perguntar()
    {
        Palco.Abrir(1280, (vm, janela) =>
        {
            janela.Perguntar = _ => throw new InvalidOperationException("não era para perguntar");
            vm.Venda.Formulario.Valor = "3.000,00";
            janela.FimDeSessao();
            janela.Close();
        }, new(DoPrograma));
        Assert.Contains("R$ 3.000,00", Nova().Arquivo.Queda);
    }

    [Fact]
    public void Aviso_da_queda_aparece_na_janela_e_some_com_a_resposta()
    {
        var antes = Nova();
        Digitar(antes, "2.000,00");
        antes.Arquivo.Proteger();
        antes.Arquivo.Cair();
        Palco.Abrir(1024, (vm, janela) =>
        {
            Assert.True(janela.Queda.IsVisible);
            var botoes = Palco.Dentro<Button>(janela.Queda).ToList();
            Assert.Equal(["Descartar", "Recuperar"], botoes.Select(b => b.Content).Order());
            botoes.Single(b => b.Content is "Recuperar").RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Palco.Assentar();
            Assert.False(janela.Queda.IsVisible);
            Assert.Equal("2.000,00", vm.Venda.Formulario.Valor);
        }, new(DoPrograma));
    }

    [Fact]
    public void Tema_escolhido_vale_sobre_o_do_windows() => Palco.Rodar(() =>
    {
        var antes = Tema.Atual;
        try
        {
            var p = new Preferencias(new());
            Tema.Seguir(p);
            p.Tema = TemaEscolhido.Escuro;
            Assert.Equal(Tema.Ler(escuro: true)["Fundo"].ToString(), Tema.Atual["Fundo"].ToString());
            p.Tema = TemaEscolhido.Claro;
            Assert.Equal(Tema.Ler(escuro: false)["Fundo"].ToString(), Tema.Atual["Fundo"].ToString());
        }
        finally
        {
            Tema.Aplicar(antes);
        }
    });
}
