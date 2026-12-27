using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Testes;

/// <summary>Os testes de tempo rodam sozinhos: nenhum outro teste disputa os núcleos com eles.</summary>
[CollectionDefinition("Medicao", DisableParallelization = true)]
public sealed class ColecaoDeMedicao { }

[Collection("Medicao")]
public class MedicaoTestes
{
    private static readonly TabelasEmbutidas T = Casos.Tabelas;
    private static readonly Hipoteses H = new();

    [Fact]
    public void Cinco_mil_grupos_em_menos_de_cinco_segundos()
    {
        var empresa = Loja.Presumido with { Grupos = [.. Enumerable.Range(1, 5_000).Select(i => i % 2 == 0 ? Loja.Venda(i, $"v{i}") : Loja.Mercadoria(i, $"c{i}"))] };
        var relogio = System.Diagnostics.Stopwatch.StartNew();
        CalculoDaEmpresa.Calcular(empresa, H, T);
        Assert.InRange(relogio.Elapsed.TotalSeconds, 0, 5);
    }
}
