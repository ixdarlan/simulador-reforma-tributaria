namespace Simulador.Empresa.Notas;

public sealed record NotaDeFora(NotaFiscal Nota, string Motivo);

/// <param name="Vendas">As que a empresa emitiu para vender.</param>
/// <param name="Devolucoes">De venda: o que está nelas abate.</param>
/// <param name="Compras">De outros para a empresa.</param>
/// <param name="DevolucoesDeCompra">Abatem das compras.</param>
/// <param name="Empresa">O resumo do CNPJ de quem a pasta é. Nulo na planilha.</param>
/// <param name="Meses">O primeiro dia de cada mês das vendas. Sem vendas, o das compras.</param>
/// <param name="EmDuvida">Quem emite e quem recebe aparecem igual: as notas não dizem de quem é a pasta.</param>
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
    IReadOnlyList<DateOnly> Meses,
    bool EmDuvida);

/// <summary>O que cada nota de uma pasta é para a empresa: cada uma conta uma vez, e só se valer.</summary>
public static class NotasDoMes
{
    /// <summary>De onde os números vieram, para a tela dizer.</summary>
    public static string DeOnde(IEnumerable<NotaFiscal> notas) => notas.All(n => n.DePlanilha) ? "Planilha de notas" : "Notas fiscais (XML)";

    /// <param name="daAberta">O resumo do CNPJ da empresa aberta: se ele está nas notas, a pasta é dela.</param>
    /// <param name="recebeu">Na dúvida, a resposta da pessoa: a empresa é quem recebeu.</param>
    public static NotasSeparadas Separar(IReadOnlyList<NotaFiscal> notas, IReadOnlySet<string> canceladas, string? daAberta = null, bool recebeu = false)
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
        var (empresa, emDuvida) = DeQuemSao(validas, daAberta, recebeu);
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
        var doMes = vendas.Count > 0 ? vendas : [.. compras, .. devolucoes, .. devolucoesDeCompra];
        return new(vendas, devolucoes, compras, devolucoesDeCompra, outras, empresa, repetidas, cancelaram, validas.Count(n => !n.Autorizada && !n.DePlanilha),
            [.. doMes.Select(n => n.Emissao).OfType<DateOnly>().Select(Mes).Distinct().Order()], emDuvida);
    }

    public static DateOnly Mes(DateOnly d) => new(d.Year, d.Month, 1);

    /// <summary>
    /// Se as notas novas são de outra empresa, e começam outra importação: a das anteriores não aparece nelas, nem vendendo
    /// nem comprando. Enquanto não se sabe qual é a das anteriores, nada é descartado.
    /// </summary>
    public static bool DeOutraEmpresa(NotasSeparadas? antes, IReadOnlyList<NotaFiscal> novas) =>
        antes is { EmDuvida: false, Empresa: { } empresa }
        && novas.Any(n => n.Emitente is not null)
        && !novas.Any(n => n.Emitente == empresa || n.Destinatario == empresa);

    // Nas vendas a empresa emite e nas compras recebe: é quem está em mais notas.
    private static (string? Empresa, bool EmDuvida) DeQuemSao(IReadOnlyList<NotaFiscal> notas, string? daAberta, bool recebeu)
    {
        var porQuem = notas
            .SelectMany(n => new[] { n.Emitente, n.Destinatario }.OfType<string>().Distinct())
            .GroupBy(quem => quem, StringComparer.Ordinal)
            .ToList();
        if (daAberta is not null && porQuem.Exists(g => g.Key == daAberta))
        {
            return (daAberta, false);
        }
        var maximo = porQuem.Select(g => g.Count()).DefaultIfEmpty(0).Max();
        // No empate, quem mais emitiu, que é o de quem guarda as próprias vendas; se a pessoa disser, quem mais recebeu.
        var empatados = porQuem.Where(g => g.Count() == maximo).Select(g => g.Key).OrderByDescending(quem => notas.Count(n => n.Emitente == quem)).ToList();
        return (recebeu ? empatados.LastOrDefault() : empatados.FirstOrDefault(), empatados.Count > 1);
    }
}
