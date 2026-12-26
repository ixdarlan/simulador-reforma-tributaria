using Simulador.Motor;
using Simulador.Relatorio;
using static Simulador.Relatorio.FormatoBr;

namespace Simulador.Empresa;

/// <summary>A conta de um contrato em uma página: serve de anexo ao pedido, ou à conversa.</summary>
public static class RelatorioDoContrato
{
    public static byte[] Gerar(ContaDoContrato k, PaginaDaEmpresa p, Hipoteses h, IReadOnlyList<string> avisos, Identificacao id, byte[] normal, byte[] forte) =>
        RelatorioPdf.Gerar(Folha(k, p, h, avisos), id, normal, forte);

    /// <param name="avisos">O que a conta da empresa avisa: vai no PDF como aparece na tela.</param>
    public static FolhaDeTabela Folha(ContaDoContrato k, PaginaDaEmpresa p, Hipoteses h, IReadOnlyList<string>? avisos = null)
    {
        var (v, op) = (k.Contrato.Vigencia!, k.Contrato.Operacao);
        var nome = k.Contrato.Nome.Length > 0 ? k.Contrato.Nome : "Contrato";
        var preco = v.PrecoTravado ? "com o preço travado" : "com os impostos somados ao preço";
        return new(
            "Contrato e reforma tributária",
            $"{nome}: {Reais(k.PrecoDeHoje)} por mês, de {Data(v.Inicio)} a {Data(v.Fim)}, {preco}. {Textos.DescreverVenda(op)}.",
            p.Resposta,
            p.Complemento,
            p.Tabela.Colunas,
            [.. p.Tabela.Linhas.Select(l => (l.Titulo, (IReadOnlyList<string>)[.. l.Celulas.Select(c => c.Texto)], l.Forte))],
            [
                ("Como a conta é feita",
                [
                    "Para sobrar igual: o preço do mês que deixa a quem vende, depois dos impostos, o mesmo que hoje.",
                    "Travado, sobra: o que fica para quem vende, depois dos impostos, se o preço continuar o de hoje.",
                    "Cada mês do contrato vale pelo período em que ele cai. Depois de 2033, vale a regra de 2033.",
                    $"De 2029 em diante, as alíquotas são projeção: {Textos.NomeDoCenario(h)}.",
                ]),
                ("O que a lei diz", [p.Limite, PaginasDaEmpresa.Estimativa]),
                .. avisos is { Count: > 0 } ? new (string, IReadOnlyList<string>)[] { ("Avisos da conta da empresa", avisos) } : [],
            ]);
    }
}
