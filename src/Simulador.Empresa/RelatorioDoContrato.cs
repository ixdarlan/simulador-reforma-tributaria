using Simulador.Motor;
using Simulador.Relatorio;
using static Simulador.Relatorio.FormatoBr;

namespace Simulador.Empresa;

/// <summary>A conta de um contrato em uma página: serve de anexo ao pedido, ou à conversa.</summary>
public static class RelatorioDoContrato
{
    public static byte[] Gerar(ContaDoContrato k, PaginaDaEmpresa p, Hipoteses h, IReadOnlyList<string> avisos, Func<Hipoteses, ContaDoContrato?> calcular,
        Identificacao id, byte[] normal, byte[] forte) => RelatorioPdf.Gerar(Folha(k, p, h, avisos, calcular), id, normal, forte);

    /// <param name="avisos">O que a conta da empresa avisa: vai no PDF como aparece na tela.</param>
    public static FolhaDeTabela Folha(ContaDoContrato k, PaginaDaEmpresa p, Hipoteses h, IReadOnlyList<string>? avisos, Func<Hipoteses, ContaDoContrato?> calcular)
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
                ]),
                ("Hipóteses usadas", [.. Textos.HipotesesUsadas(h, noPadrao => Efeito(k, calcular(noPadrao))).Select(x => x.Texto)]),
                ("O que a lei diz", [p.Limite, PaginasDaEmpresa.Estimativa]),
                .. avisos is { Count: > 0 } ? new (string, IReadOnlyList<string>)[] { ("Avisos da conta da empresa", avisos) } : [],
            ]);
    }

    /// <summary>Quanto o contrato inteiro muda por causa de uma hipótese. <paramref name="padrao"/> é a conta sem ela.</summary>
    private static string Efeito(ContaDoContrato agora, ContaDoContrato? padrao)
    {
        if (padrao is null)
        {
            return "Sem a conta no padrão, não há como comparar.";
        }
        List<string> partes = [];
        void Se(string nome, decimal diferenca)
        {
            if (diferenca != 0)
            {
                partes.Add($"{nome} {Reais(Math.Abs(diferenca))} {(diferenca > 0 ? "a mais" : "a menos")}");
            }
        }
        Se("a cobrar para sobrar igual", agora.ACobrar - padrao.ACobrar);
        Se("perda com o preço travado", agora.AMenos - padrao.AMenos);
        return partes.Count == 0 ? "Não muda os totais do contrato." : $"Efeito no contrato inteiro, contra o padrão: {string.Join(", ", partes)}.";
    }
}
