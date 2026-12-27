using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Threading;
using Simulador.App.Telas;

namespace Simulador.App.Testes;

/// <summary>Os testes de tempo rodam sozinhos, depois dos outros: a suíte, e a do motor que roda ao lado, não disputam os núcleos com eles.</summary>
[CollectionDefinition("Tempo", DisableParallelization = true)]
public sealed class ColecaoDeTempo { }

/// <summary>A lista no limite: o que a pessoa sente ao mudar um valor e ao abrir o arquivo.</summary>
[Collection("Tempo")]
public sealed class ListasGrandesTestes
{
    // Nenhum deles pede resposta sobre o PIS e a Cofins: a lista inteira entra na conta, a pequena e a do máximo.
    private static readonly string[] Ncm = ["3924.10.00", "1006.30.21", "6109.10.00", "7323.93.00", "9403.60.00", "9999.99.99"];

    private static string Colados(int linhas)
    {
        var t = new StringBuilder("Produto\tNCM\tValor\n");
        for (var i = 0; i < linhas; i++)
        {
            t.Append($"Produto {i}\t{Ncm[i % Ncm.Length]}\t{10 + i % 90},00\n");
        }
        return t.ToString();
    }

    private static void Esperar(Task tarefa)
    {
        var quadro = new DispatcherFrame();
        _ = tarefa.ContinueWith(_ => quadro.Continue = false, TaskScheduler.FromCurrentSynchronizationContext());
        Dispatcher.PushFrame(quadro);
        tarefa.GetAwaiter().GetResult();
    }

    /// <summary>
    /// Em milissegundos, a troca de um valor numa lista deste tamanho: do que foi digitado à tela pronta.
    /// É a menor de seis medidas, porque uma máquina ocupada só faz demorar mais. As duas primeiras trocas pagam o que o programa ainda não tinha preparado.
    /// </summary>
    private static long Trocar(int linhas)
    {
        var tempos = new List<long>();
        Palco.Abrir(1280, (vm, _) =>
        {
            var e = vm.Empresa;
            e.Nova();
            vm.IrAPagina(Pagina.Vendas);
            var recado = e.Vendas.Colar(Colados(linhas));
            e.EmDia();
            Palco.Assentar();
            Assert.Equal(Math.Min(linhas, GruposVM.Maximo), e.Vendas.Itens.Count);
            if (linhas > GruposVM.Maximo)
            {
                Assert.Contains($"As outras {linhas - GruposVM.Maximo} não couberam: o limite é {GruposVM.Maximo}.", recado, StringComparison.Ordinal);
            }
            Assert.Empty(e.Contas!.Resultado.ForaDaConta);
            for (var k = 0; k < 8; k++)
            {
                var relogio = Stopwatch.StartNew();
                e.Vendas.Formulario.Valor = $"{125 + k},00";
                Esperar(e.Adiantar());
                vm.Ferramenta!.EmDia();
                Palco.Assentar();
                tempos.Add(relogio.ElapsedMilliseconds);
            }
        });
        return tempos.Skip(2).Min();
    }

    /// <summary>
    /// O alvo é 300 ms num computador comum, mas um limite em milissegundos falha pela lentidão da máquina do CI.
    /// Por isso a lista no máximo é comparada com uma pequena, na mesma máquina, uma e outra alternadas em duas voltas.
    /// No CI, sozinha, a do máximo custa até 3 vezes a pequena; um atraso que cresce com a lista, de 1 ms a cada 8 linhas, passa de 5 vezes.
    /// </summary>
    [Fact]
    public void Com_o_maximo_de_linhas_mudar_um_valor_responde_logo()
    {
        // Arrange
        const int Pequena = 100;
        var (pequena, maxima) = (Trocar(Pequena), long.MaxValue);

        // Act
        for (var volta = 0; volta < 2; volta++)
        {
            maxima = Math.Min(maxima, Trocar(GruposVM.Maximo + 7));
            pequena = Math.Min(pequena, Trocar(Pequena));
        }

        // Assert
        Assert.True(maxima < 3.5 * pequena, $"com {GruposVM.Maximo} linhas, {maxima} ms; com {Pequena}, {pequena} ms");
    }

    [Fact]
    public void A_conta_feita_fora_da_janela_e_a_mesma() => Palco.Abrir(1280, (vm, _) =>
    {
        var e = vm.Empresa;
        e.Nova();
        e.Vendas.Colar(Colados(200));
        e.EmDia();
        e.Vendas.Formulario.Valor = "999,00";

        Esperar(e.Adiantar());
        Assert.True(e.EmDia());

        var feita = e.Contas!.Resultado;
        var direta = Simulador.Empresa.CalculoDaEmpresa.Calcular(e.Dados!, e.Hipoteses.Atual, e.Contas.Tabelas);
        Assert.Equal(direta.Periodos.Select(m => (m.Periodo, m.Sobra)), feita.Periodos.Select(m => (m.Periodo, m.Sobra)));
    });

    [Fact]
    public void Empresa_grande_abre_com_a_conta_pronta_e_sem_travar() => Palco.Abrir(1280, (vm, _) =>
    {
        var e = vm.Empresa;
        e.Nova();
        e.Vendas.Colar(Colados(1000));
        e.EmDia();
        var pasta = Directory.CreateTempSubdirectory("simulador-");
        var caminho = Path.Combine(pasta.FullName, "grande.json");
        Assert.True(vm.Arquivo.Salvar(e, caminho));
        e.Nova();

        var abrindo = vm.Arquivo.AbrirSemTravar(caminho);
        Assert.False(abrindo.IsCompleted);
        Esperar(abrindo);

        Assert.Equal((caminho, 1000, false), (e.Caminho, e.Vendas.Itens.Count, e.TemMudancas));
        pasta.Delete(true);
    });
}
