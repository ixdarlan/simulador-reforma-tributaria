using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Threading;
using Simulador.App.Telas;

namespace Simulador.App.Testes;

/// <summary>A lista no limite: o que a pessoa sente ao mudar um valor e ao abrir o arquivo.</summary>
public sealed class ListasGrandesTestes
{
    private static readonly string[] Ncm = ["3924.10.00", "1006.30.21", "3401.11.90", "7323.93.00", "2203.00.00", "9999.99.99"];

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
    /// Por isso a lista no máximo é comparada com uma pequena, medida antes e depois na mesma máquina.
    /// No CI, a do máximo custou até 2,5 vezes a pequena; a volta ao quase 1 s de antes passa de 4 vezes.
    /// </summary>
    [Fact]
    public void Com_o_maximo_de_linhas_mudar_um_valor_responde_logo()
    {
        // Arrange
        const int Pequena = 100;
        var antes = Trocar(Pequena);

        // Act
        var maxima = Trocar(GruposVM.Maximo + 7);
        var pequena = Math.Min(antes, Trocar(Pequena));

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
