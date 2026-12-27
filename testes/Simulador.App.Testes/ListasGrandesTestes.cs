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

    [Fact]
    public void Com_o_maximo_de_linhas_mudar_um_valor_responde_logo() => Palco.Abrir(1280, (vm, janela) =>
    {
        var e = vm.Empresa;
        e.Nova();
        vm.IrAPagina(Pagina.Vendas);
        var recado = e.Vendas.Colar(Colados(GruposVM.Maximo + 7));
        e.EmDia();
        Palco.Assentar();
        Assert.Equal(GruposVM.Maximo, e.Vendas.Itens.Count);
        Assert.Contains($"As outras 7 não couberam: o limite é {GruposVM.Maximo}.", recado, StringComparison.Ordinal);

        // A primeira mudança paga o que o programa ainda não tinha preparado.
        var tempos = new List<(long Conta, long Janela)>();
        for (var k = 0; k < 6; k++)
        {
            var relogio = Stopwatch.StartNew();
            e.Vendas.Formulario.Valor = $"{125 + k},00";
            Esperar(e.Adiantar());
            var conta = relogio.ElapsedMilliseconds;
            vm.Ferramenta!.EmDia();
            Palco.Assentar();
            tempos.Add((conta, relogio.ElapsedMilliseconds - conta));
        }

        var medido = string.Join(" | ", tempos.Select(t => $"conta {t.Conta} + janela {t.Janela} ms"));
        var meio = tempos.Skip(1).Select(x => x.Conta + x.Janela).Order().ElementAt(2);
        // O alvo é 300 ms num computador comum. A máquina do CI desenha sem placa de vídeo e fica perto de 340 ms;
        // o limite daqui serve para pegar a volta ao quase 1 s de antes, sem falhar pela lentidão dela.
        Assert.True(meio < 600, medido);
    });

    [Fact]
    public void Sonda_temporaria()
    {
        var saida = new StringBuilder();
        for (var volta = 0; volta < 3; volta++)
        {
            foreach (var linhas in new[] { 100, 1000, GruposVM.Maximo })
            {
                Palco.Abrir(1280, (vm, _) =>
                {
                    var e = vm.Empresa;
                    e.Nova();
                    vm.IrAPagina(Pagina.Vendas);
                    e.Vendas.Colar(Colados(linhas));
                    e.EmDia();
                    Palco.Assentar();
                    saida.Append($"[{linhas}:");
                    for (var k = 0; k < 8; k++)
                    {
                        var relogio = Stopwatch.StartNew();
                        e.Vendas.Formulario.Valor = $"{125 + k},00";
                        Esperar(e.Adiantar());
                        var conta = relogio.ElapsedMilliseconds;
                        vm.Ferramenta!.EmDia();
                        Palco.Assentar();
                        saida.Append($" {conta}+{relogio.ElapsedMilliseconds - conta}");
                    }
                    saida.Append(']');
                });
            }
        }
        Assert.Fail("SONDA " + saida);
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
