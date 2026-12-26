using System.IO;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.Empresa;

namespace Simulador.App.Testes;

/// <summary>Nenhum caminho joga fora o que não foi salvo sem perguntar, e o que se salva é o que a tela diz.</summary>
public sealed class TrocarTestes : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("simulador-").FullName;

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private string Arquivo(string nome, string texto)
    {
        var caminho = Path.Combine(_pasta, nome);
        File.WriteAllText(caminho, texto);
        return caminho;
    }

    public static TheoryData<string, bool> Caminhos()
    {
        var dados = new TheoryData<string, bool>();
        foreach (var c in new[] { "nova", "exemplo", "arquivo", "recente", "soltar", "como venda" })
        {
            dados.Add(c, false);
        }
        foreach (var c in new[] { "nova", "exemplo", "arquivo", "recente", "soltar", "importar" })
        {
            dados.Add(c, true);
        }
        return dados;
    }

    private void Ir(JanelaVM vm, string caminho, bool empresa, string outro)
    {
        switch (caminho)
        {
            case "nova" when empresa:
                vm.NovaEmpresa();
                break;
            case "nova":
                vm.Arquivo.Nova();
                break;
            case "exemplo":
                vm.Arquivo.Abrir(empresa ? Exemplo.Loja : Exemplo.Todos[3]);
                break;
            case "arquivo":
                vm.Arquivo.Abrir(outro);
                break;
            case "recente":
                vm.Arquivo.Abrir(new ArquivoRecente(outro));
                break;
            case "soltar":
                vm.Arquivo.Soltar([outro]);
                break;
            case "importar":
                vm.Importar.CriarNova = true;
                vm.Importar.Usar();
                break;
            default:
                vm.AbrirComoVenda(vm.Empresa.Vendas.Itens[0]);
                break;
        }
    }

    [Theory]
    [MemberData(nameof(Caminhos))]
    public void Trocar_pergunta_antes(string caminho, bool empresa) => Palco.Abrir(1280, (vm, janela) =>
    {
        var outro = Arquivo("outro.json", (empresa ? Exemplo.Loja : Exemplo.Todos[3]).Ler());
        var meu = Arquivo("minha.json", (empresa ? Exemplo.Loja : Exemplo.Todos[0]).Ler());
        vm.Arquivo.Abrir(Exemplo.Loja);
        if (caminho == "importar")
        {
            var leitura = vm.Importar.LerExemplo();
            var relogio = System.Diagnostics.Stopwatch.StartNew();
            while (!leitura.IsCompleted && relogio.Elapsed < TimeSpan.FromSeconds(30))
            {
                Palco.Assentar();
            }
        }
        List<string> perguntas = [];
        bool? resposta = null;
        janela.Perguntar = p =>
        {
            perguntas.Add(p);
            return resposta;
        };
        string Agora() => empresa ? vm.Empresa.ParaSalvar() : vm.Venda.ParaSalvar();
        void Mexer()
        {
            vm.Arquivo.Abrir(meu);
            if (empresa)
            {
                vm.Empresa.Nome = "Trabalho de uma tarde";
                vm.Empresa.EmDia();
            }
            else
            {
                vm.Venda.Formulario.Valor = "3.210,00";
                vm.Venda.EmDia();
            }
        }

        // Sem mudança, ninguém pergunta.
        vm.Arquivo.Abrir(meu);
        Assert.Empty(perguntas);

        Mexer();
        var antes = Agora();
        Ir(vm, caminho, empresa, outro);
        Assert.Equal(["Salvar as mudanças em minha.json?"], perguntas);
        Assert.Equal((antes, meu), (Agora(), empresa ? vm.Empresa.Caminho : vm.Arquivo.Caminho));
        Assert.NotEqual(antes, File.ReadAllText(meu));

        // Sim: grava no arquivo dela, e só então troca.
        resposta = true;
        Ir(vm, caminho, empresa, outro);
        Assert.Equal(antes, File.ReadAllText(meu));
        Assert.NotEqual(antes, Agora());

        // Não: troca, e o arquivo continua como estava.
        File.WriteAllText(meu, (empresa ? Exemplo.Loja : Exemplo.Todos[0]).Ler());
        var original = File.ReadAllText(meu);
        resposta = false;
        Mexer();
        perguntas.Clear();
        Ir(vm, caminho, empresa, outro);
        Assert.NotEqual(antes, Agora());
        Assert.Equal(original, File.ReadAllText(meu));
        Assert.Single(perguntas);
    });

    [Fact]
    public void Exemplo_intocado_nao_pergunta() => Palco.Abrir(1280, (vm, janela) =>
    {
        janela.Perguntar = _ => throw new InvalidOperationException("não era para perguntar");
        foreach (var exemplo in Exemplo.Todos.Append(Exemplo.Loja).Append(Exemplo.Loja))
        {
            vm.Arquivo.Abrir(exemplo);
        }
        vm.NovaEmpresa();
        vm.NovaEmpresa();
        vm.Arquivo.Nova();
    });

    [Fact]
    public void Uma_comparacao_por_salvar_tambem_pergunta() => Palco.Abrir(1280, (vm, janela) =>
    {
        var comparacao = Arquivo("comparacao.json", Simulador.Relatorio.ArquivoDeCaso.EscreverComparacao(vm.Venda.Caso, vm.Venda.Caso with { Operacao = vm.Venda.Caso.Operacao with { Valor = 5 } }));
        vm.Ir(Pagina.Comparar);
        vm.Comparar.Formulario!.Valor = "77,00";
        vm.Comparar.EmDia();
        Assert.True(vm.Comparar.FaltaSalvar);
        List<string> perguntas = [];
        janela.Perguntar = p =>
        {
            perguntas.Add(p);
            return null;
        };
        Assert.False(vm.Arquivo.Abrir(comparacao));
        Assert.Equal("Salvar a comparação antes de trocar?", Assert.Single(perguntas));
        Assert.Equal("77,00", vm.Comparar.Formulario.Valor);
        janela.Perguntar = _ => false;
    });

    /// <summary>A dica, o aviso de não salvo, o título da janela e o arquivo gravado falam da mesma coisa.</summary>
    [Fact]
    public void Salvar_grava_o_que_a_pagina_diz() => Palco.Abrir(1280, (vm, janela) =>
    {
        var (venda, empresa) = (Arquivo("venda.json", Exemplo.Todos[0].Ler()), Arquivo("empresa.json", Exemplo.Loja.Ler()));
        foreach (var pagina in Enum.GetValues<Pagina>().Where(p => p != Pagina.Hipoteses))
        {
            vm.Arquivo.Abrir(venda);
            vm.Arquivo.Abrir(empresa);
            vm.Venda.Formulario.Valor = $"{3_210 + (int)pagina},00";
            vm.Venda.EmDia();
            vm.Empresa.Nome = $"Mudou em {pagina}";
            vm.Empresa.EmDia();
            vm.Ir(pagina);
            if (pagina == Pagina.Comparar)
            {
                Assert.Equal(("Salvar as duas vendas (Ctrl+S)", "Simulador da Reforma Tributária"), (vm.DicaDeSalvar, vm.TituloDaJanela));
                continue;
            }
            var daVenda = pagina == Pagina.UmaVenda;
            Assert.Equal(daVenda ? "Salvar em venda.json (Ctrl+S)" : "Salvar a empresa em empresa.json (Ctrl+S)", vm.DicaDeSalvar);
            Assert.Equal(daVenda ? "Alterações não salvas na venda" : "Alterações não salvas na empresa", vm.Situacao);
            Assert.StartsWith(daVenda ? "venda.json" : "empresa.json", vm.TituloDaJanela);
            Assert.True(Saidas.Salvar(janela, vm));
            Assert.Equal((!daVenda, daVenda), (vm.Arquivo.TemMudancas, vm.Empresa.TemMudancas));
            Assert.Equal((daVenda ? "Salvo em venda.json." : "Salvo em empresa.json.", ""), (vm.Arquivo.Recado, vm.Situacao));
            vm.Arquivo.Salvar(venda);
            vm.Arquivo.Salvar(vm.Empresa, empresa);
        }
    });

    [Fact]
    public void Cadastros_exporta_com_uma_venda_sem_conta() => Palco.Abrir(1280, (vm, _) =>
    {
        vm.Arquivo.Abrir(Exemplo.Todos.First(e => e.Arquivo == "combustivel"));
        Assert.False(vm.Venda.TemConta);
        vm.Ir(Pagina.Cadastros);
        Assert.Equal((false, false), (vm.TemOQueExportar, Saidas.TemOQueExportar(vm)));
        Assert.Equal("Cole antes a lista de produtos.", vm.Arquivo.Recado);
        vm.Cadastros.Colar(Capturas.CadastroDeExemplo);
        Assert.Equal((true, true), (vm.TemOQueExportar, Saidas.TemOQueExportar(vm)));
    });

    [Theory]
    [InlineData("nova.json", "{\"formato\": 2, \"operacao\": {}}", "Este arquivo é de uma versão mais nova. Atualize o programa.")]
    [InlineData("empresa.json", "{\"formato\": 9, \"tipo\": \"empresa\"}", "Este arquivo é de uma versão mais nova. Atualize o programa.")]
    [InlineData("torta.json", "{\"formato\": \"x\"}", "Não consegui abrir este arquivo. A simulação atual foi mantida.")]
    [InlineData("lista.json", "[1]", "Não consegui abrir este arquivo. A simulação atual foi mantida.")]
    [InlineData("produtos.XLSX", "PK", "É uma planilha. Abra antes a página que vai recebê-la: Vendas, Compras, Estoque, Contratos ou Cadastros.")]
    public void O_arquivo_que_nao_abre_diz_o_motivo(string nome, string texto, string recado) => Palco.Abrir(1280, (vm, _) =>
    {
        Assert.False(vm.Arquivo.Abrir(Arquivo(nome, texto)));
        Assert.Equal(recado, vm.Arquivo.Recado);
    });

    [Fact]
    public void Contrato_com_ano_longe_diz_o_limite() => Palco.Abrir(1280, (vm, _) =>
    {
        vm.Arquivo.Abrir(Exemplo.Loja);
        vm.Ir(Pagina.Contratos);
        vm.Empresa.Contratos.Adicionar();
        vm.Empresa.Contratos.Fim = "12/2150";
        Assert.Equal("Use um ano de 2000 a 2100.", vm.Empresa.Contratos.ErroDasDatas);
        vm.Empresa.Contratos.Fim = "dezembro";
        Assert.Equal("Escreva o mês e o ano, como 03/2027.", vm.Empresa.Contratos.ErroDasDatas);
    });

    /// <summary>O caso que o QA achou: com Código e NCM, o arroz pagava como produto comum.</summary>
    [Fact]
    public void Colar_nas_listas_da_empresa() => Palco.Abrir(1280, (vm, _) =>
    {
        vm.NovaEmpresa();
        vm.Empresa.Vendas.Colar("Código\tDescrição\tNCM\tValor\n101\tArroz\t1006.30.21\t10.000,00");
        Assert.Equal("10063021", vm.Empresa.Vendas.Itens[0].Grupo.Operacao.Produto);
        var recado = vm.Empresa.Compras.Colar("Conta\tValor\nSalários\t10.000,00\nEnergia\t800,00\nTecido\t5.000,00").Replace("\u2060", "").Replace('\u00A0', ' ');
        Assert.StartsWith("2 linhas, R$ 5.800,00. Ficou de fora o que não dá crédito, R$ 10.000,00: Salários.", recado);
        Assert.Equal([Area.Despesas, Area.Compras], vm.Empresa.Compras.Itens.Select(i => i.Grupo.Area));
        recado = vm.Empresa.Contratos.Colar("Contrato\tValor\tInício\tFim\nA\t10,00\t03/2027\t12/2028\nB\t10,00\t\t");
        Assert.Contains("Um contrato veio sem datas: ficou de 01/2027 a 12/2033.", recado);
        Assert.Equal([new(2028, 12, 31), new(2033, 12, 31)], vm.Empresa.Contratos.Itens.Select(i => i.Grupo.Vigencia!.Fim));
        vm.Empresa.ColarEstoque("Item\tCusto\tICMS\nArroz\t15.000,00\t0");
        Assert.False(vm.Empresa.Inventario[0].Fora);
    });
}
