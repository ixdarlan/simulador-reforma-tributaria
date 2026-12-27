using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Testes;

/// <summary>Os nomes de cada número de "A conta".</summary>
public class ContaEmPalavrasTestes
{
    private static readonly Hipoteses H = new();

    private static IReadOnlyList<LinhaDeMemoria> Conta(Operacao op, string periodo) => Comparador.Comparar(op, H, Casos.Tabelas).Periodos.Single(p => p.Periodo == periodo).Memoria;

    [Fact]
    public void Cada_numero_tem_o_seu_nome()
    {
        var linhas = Conta(Casos.Mercadoria(), "2027-03");
        var icms = linhas.Single(l => l.Id == "baseVelha");

        Assert.Equal("= (preço sem ICMS e ISS + CBS e IBS) ÷ (1 − alíquota do ano)", Textos.EmPalavras(icms));
        Assert.Equal("O ICMS faz parte do preço sobre o qual é cobrado. Por isso a conta divide.", Textos.PorQue(icms));
        Assert.Equal("= CBS + IBS do estado + IBS do município + ICMS", Textos.EmPalavras(linhas.Single(l => l.Id == "total")));
    }

    [Fact]
    public void Nenhuma_linha_mostra_nome_de_dentro_do_programa()
    {
        foreach (var op in new[] { Casos.Mercadoria(), Casos.Servico() })
        {
            foreach (var periodo in Casos.Tabelas.Periodos(H.InicioDaCobranca))
            {
                foreach (var linha in Conta(op, periodo.Id))
                {
                    var palavras = Textos.EmPalavras(linha);
                    Assert.Equal(linha.Operandos.Count == 0, palavras.Length == 0);
                    Assert.DoesNotContain("IbsEstado", palavras, StringComparison.Ordinal);
                    Assert.DoesNotContain("Cbs", palavras, StringComparison.Ordinal);
                }
            }
        }
    }
}
