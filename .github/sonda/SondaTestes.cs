using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Threading;
using Simulador.App.Telas;

namespace Simulador.App.Testes;

/// <summary>Sonda descartável: reparte o tempo de uma troca entre a conta, o programa e a tela.</summary>
public sealed class SondaTestes
{
    private static readonly string[] Original = ["3924.10.00", "1006.30.21", "3401.11.90", "7323.93.00", "2203.00.00", "9999.99.99"];
    private static readonly string[] SemPergunta = ["3924.10.00", "7323.93.00", "9999.99.99"];

    private static void Esperar(Task tarefa)
    {
        var quadro = new DispatcherFrame();
        _ = tarefa.ContinueWith(_ => quadro.Continue = false, TaskScheduler.FromCurrentSynchronizationContext());
        Dispatcher.PushFrame(quadro);
        tarefa.GetAwaiter().GetResult();
    }

    private static string Medir(int linhas, string[] ncm)
    {
        var texto = new StringBuilder("Produto\tNCM\tValor\n");
        for (var i = 0; i < linhas; i++)
        {
            texto.Append(CultureInfo.InvariantCulture, $"Produto {i}\t{ncm[i % ncm.Length]}\t{10 + i % 90},00\n");
        }
        var saida = "";
        Palco.Abrir(1280, (vm, _) =>
        {
            var e = vm.Empresa;
            e.Nova();
            vm.IrAPagina(Pagina.Vendas);
            e.Vendas.Colar(texto.ToString());
            e.EmDia();
            Palco.Assentar();
            List<double> conta = [], programa = [], tela = [], total = [];
            var gc = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
            var pausa = GC.GetTotalPauseDuration();
            for (var k = 0; k < 22; k++)
            {
                if (k == 2)
                {
                    gc = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
                    pausa = GC.GetTotalPauseDuration();
                }
                var r = Stopwatch.StartNew();
                e.Vendas.Formulario.Valor = $"{125 + k},00";
                Esperar(e.Adiantar());
                var a = r.Elapsed.TotalMilliseconds;
                vm.Ferramenta!.EmDia();
                var b = r.Elapsed.TotalMilliseconds;
                Palco.Assentar();
                var c = r.Elapsed.TotalMilliseconds;
                if (k >= 2)
                {
                    conta.Add(a);
                    programa.Add(b - a);
                    tela.Add(c - b);
                    total.Add(c);
                }
            }
            static string Resumo(List<double> v) => string.Create(CultureInfo.InvariantCulture, $"{v.Min():0}/{v.Order().ElementAt(v.Count / 2):0}");
            saida = $"linhas {e.Vendas.Itens.Count} fora {e.Contas!.Resultado.ForaDaConta.Count} | total {Resumo(total)} conta {Resumo(conta)} programa {Resumo(programa)} tela {Resumo(tela)}"
                + string.Create(CultureInfo.InvariantCulture, $" | gc {GC.CollectionCount(0) - gc.Item1}/{GC.CollectionCount(1) - gc.Item2}/{GC.CollectionCount(2) - gc.Item3} pausa {(GC.GetTotalPauseDuration() - pausa).TotalMilliseconds / 20:0} ms por troca");
        });
        return saida;
    }

    [Fact]
    public void Repartir_o_tempo_de_uma_troca()
    {
        List<string> linhas = [];
        foreach (var (nome, ncm) in new[] { ("original", Original), ("sem-pergunta", SemPergunta) })
        {
            foreach (var n in new[] { 100, 5000, 100, 5000 })
            {
                linhas.Add($"SONDA {Environment.GetEnvironmentVariable("SONDA_QUAL")} {nome} {Medir(n, ncm)}");
            }
        }
        File.AppendAllLines(Environment.GetEnvironmentVariable("SONDA_SAIDA")!, linhas);
    }
}
