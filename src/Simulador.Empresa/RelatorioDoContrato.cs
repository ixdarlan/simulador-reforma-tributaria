using Simulador.Motor;
using Simulador.Relatorio;
using static Simulador.Relatorio.FormatoBr;

namespace Simulador.Empresa;

/// <summary>A conta de um contrato em uma página: serve de anexo ao pedido, ou à conversa.</summary>
public static class RelatorioDoContrato
{
    /// <param name="avisos">O que muda os números do contrato, sem contar a situação da empresa.</param>
    public static FolhaDeTabela Folha(ContaDoContrato k, PaginaDaEmpresa p, Hipoteses h, IReadOnlyList<string>? avisos, Func<Hipoteses, ContaDoContrato?> calcular)
    {
        var (v, op) = (k.Contrato.Vigencia!, k.Contrato.Operacao);
        var nome = k.Contrato.Nome.Length > 0 ? k.Contrato.Nome : "Contrato";
        var preco = v.PrecoTravado ? "com o preço travado" : "com os impostos somados ao preço";
        // No Simples, o que sobra para quem vende segue a alíquota do DAS, e dela se chega à receita. Este PDF pode ir a
        // terceiros: saem as duas colunas, o total delas na resposta e no efeito das hipóteses.
        var semSobra = op.Vendedor == RegimeVendedor.SimplesNacional;
        IReadOnlyList<string> Colunas(IReadOnlyList<string> todas) => semSobra ? [.. todas.Take(2)] : todas;
        // Sem preço travado, decide só pelo preço a cobrar: "nada muda" também dependeria da sobra escondida.
        var ate = $"até {v.Fim.Month:00}/{v.Fim.Year}";
        var resposta = !semSobra ? p.Resposta
            : v.PrecoTravado ? $"O preço está travado {ate}."
            : Math.Abs(k.ACobrar) <= Indicador.Tolerancia ? $"O preço combinado aguenta {ate}: nada muda."
            : p.Resposta;
        return new(
            "Contrato e reforma tributária",
            $"{nome}: {Reais(k.PrecoDeHoje)} por mês, de {Data(v.Inicio)} a {Data(v.Fim)}, {preco}. {Textos.DescreverVenda(op)}.",
            resposta,
            p.Complemento,
            Colunas(p.Tabela.Colunas),
            [.. p.Tabela.Linhas.Select(l => (l.Titulo, Colunas([.. l.Celulas.Select(c => c.Texto)]), l.Forte))],
            [
                ("Como a conta é feita",
                [
                    "Para sobrar igual: o preço do mês que deixa a quem vende, depois dos impostos, o mesmo que hoje.",
                    .. semSobra ? Array.Empty<string>() : ["Travado, sobra: o que fica para quem vende, depois dos impostos, se o preço continuar o de hoje."],
                    "Cada mês do contrato vale pelo período em que ele cai. Depois de 2033, vale a regra de 2033.",
                ]),
                ("Hipóteses usadas", [.. Textos.HipotesesUsadas(h, noPadrao => Efeito(k, calcular(noPadrao), semSobra), k.RevendeMonofasico).Select(x => x.Texto)]),
                ("O que a lei diz", [p.Limite, PaginasDaEmpresa.Estimativa]),
                .. avisos is { Count: > 0 } ? new (string, IReadOnlyList<string>)[] { ("Avisos da conta", avisos) } : [],
            ]);
    }

    /// <summary>Quanto o contrato inteiro muda por causa de uma hipótese. <paramref name="padrao"/> é a conta sem ela.</summary>
    private static string Efeito(ContaDoContrato agora, ContaDoContrato? padrao, bool semSobra)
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
        if (!semSobra)
        {
            Se("perda com o preço travado", agora.AMenos - padrao.AMenos);
        }
        return partes.Count == 0 ? (semSobra ? "Não muda o preço a cobrar no contrato." : "Não muda os totais do contrato.") : $"Efeito no contrato inteiro, contra o padrão: {string.Join(", ", partes)}.";
    }
}
