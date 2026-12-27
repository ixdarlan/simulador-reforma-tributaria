namespace Simulador.Empresa.Notas;

public sealed record NotaDeFora(NotaFiscal Nota, string Motivo);

/// <param name="Vendas">As que a empresa emitiu para vender.</param>
/// <param name="Devolucoes">De venda: o que está nelas abate.</param>
/// <param name="Compras">De outros para a empresa.</param>
/// <param name="DevolucoesDeCompra">Abatem das compras.</param>
/// <param name="Empresa">O resumo do CNPJ de quem a pasta é. Nulo na planilha.</param>
/// <param name="Meses">O primeiro dia de cada mês que aparece nas notas que valeram.</param>
public sealed record NotasSeparadas(
    IReadOnlyList<NotaFiscal> Vendas,
    IReadOnlyList<NotaFiscal> Devolucoes,
    IReadOnlyList<NotaFiscal> Compras,
    IReadOnlyList<NotaFiscal> DevolucoesDeCompra,
    IReadOnlyList<NotaDeFora> Outras,
    string? Empresa,
    int Repetidas,
    int Canceladas,
    int SemProtocolo,
    IReadOnlyList<DateOnly> Meses);

/// <summary>O que cada nota de uma pasta é para a empresa: cada uma conta uma vez, e só se valer.</summary>
public static class NotasDoMes
{
    /// <summary>De onde os números vieram, para a tela dizer.</summary>
    public static string DeOnde(IEnumerable<NotaFiscal> notas) => notas.All(n => n.DePlanilha) ? "Planilha de notas" : "Notas fiscais (XML)";

    public static NotasSeparadas Separar(IReadOnlyList<NotaFiscal> notas, IReadOnlySet<string> canceladas)
    {
        List<NotaFiscal> unicas = [];
        HashSet<string> vistas = new(StringComparer.Ordinal);
        var (repetidas, cancelaram) = (0, 0);
        // A cópia com o protocolo vale mais que a sem ele.
        foreach (var n in notas.OrderByDescending(n => n.Autorizada))
        {
            if (n.Identidade is { } id && !vistas.Add(id))
            {
                repetidas++;
            }
            else if (n.Identidade is { } cancelada && canceladas.Contains(cancelada))
            {
                cancelaram++;
            }
            else
            {
                unicas.Add(n);
            }
        }
        List<NotaDeFora> outras = [.. unicas.Where(n => n.Recusada || n.DeTeste)
            .Select(n => new NotaDeFora(n, n.DeTeste ? "Nota de teste da Sefaz, sem valor fiscal." : "A Sefaz não autorizou esta nota."))];
        var validas = unicas.Where(n => !n.Recusada && !n.DeTeste).ToList();
        var empresa = QuemApareceMais(validas);
        List<NotaFiscal> vendas = [], devolucoes = [], compras = [], devolucoesDeCompra = [];
        foreach (var n in validas)
        {
            var devolucao = n.Devolucao || n.Itens.Any(i => Movimentos.Ler(i.Cfop) is Movimento.DevolucaoDeVenda or Movimento.DevolucaoDeCompra);
            // A planilha não diz quem emitiu: vale o lado do CFOP.
            if (n.DePlanilha)
            {
                (n.Entrada ? devolucao ? devolucoes : compras : devolucao ? devolucoesDeCompra : vendas).Add(n);
            }
            else if (n.Emitente == empresa)
            {
                // Na devolução que a própria empresa emite, a entrada é do que ela tinha vendido.
                if (devolucao && n.Entrada)
                {
                    devolucoes.Add(n);
                }
                else if (devolucao)
                {
                    devolucoesDeCompra.Add(n);
                }
                else if (n.Entrada)
                {
                    outras.Add(new(n, "Nota de entrada emitida pela empresa: não é venda."));
                }
                else
                {
                    vendas.Add(n);
                }
            }
            else if (empresa is not null && n.Destinatario == empresa)
            {
                (devolucao ? devolucoes : compras).Add(n);
            }
            else
            {
                outras.Add(new(n, "Esta nota não é da empresa: ela não emite nem recebe."));
            }
        }
        return new(vendas, devolucoes, compras, devolucoesDeCompra, outras, empresa, repetidas, cancelaram, validas.Count(n => !n.Autorizada && !n.DePlanilha),
            [.. validas.Select(n => n.Emissao).OfType<DateOnly>().Select(d => new DateOnly(d.Year, d.Month, 1)).Distinct().Order()]);
    }

    // Nas vendas a empresa emite e nas compras recebe: é quem está em mais notas. No empate, quem emitiu a primeira.
    private static string? QuemApareceMais(IReadOnlyList<NotaFiscal> notas) => notas
        .SelectMany(n => new[] { n.Emitente, n.Destinatario }.OfType<string>().Distinct())
        .GroupBy(quem => quem, StringComparer.Ordinal)
        .OrderByDescending(g => g.Count())
        .ThenByDescending(g => notas.Count(n => n.Emitente == g.Key))
        .FirstOrDefault()?.Key;
}
