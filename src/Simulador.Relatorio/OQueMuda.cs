using Simulador.Motor;

namespace Simulador.Relatorio;

/// <summary>Um campo que não é igual nas duas vendas.</summary>
public sealed record Mudanca(string Campo, string EmA, string EmB) : LinhaRefeita
{
    public override string ToString() => $"{Campo}: {EmA} em A, {EmB} em B";
}

public static class OQueMuda
{
    /// <summary>
    /// Só o que é diferente, na ordem da tela. O que existe em um lado só, como o ICMS de quem saiu do Simples, é consequência
    /// de outra mudança, e fica de fora.
    /// </summary>
    /// <param name="produto">O nome do produto e a tributação dele, como a tela mostra.</param>
    public static IReadOnlyList<Mudanca> Entre(Caso a, Caso b, Func<Operacao, string> produto)
    {
        (string Campo, Func<Operacao, string?> Valor)[] daVenda =
        [
            ("O que você vende", o => o.Tipo == TipoOperacao.Servico ? "serviço" : "mercadoria"),
            ("Produto", produto),
            ("Papel de quem vende", o => o.Tipo == TipoOperacao.Mercadoria ? o.Papel.Nome() : null),
            // "Não sei" também é uma resposta: sem a linha, trocar só ela deixaria B "igual a A" com outro imposto.
            ("Atacado ou varejo", o => o.Tipo != TipoOperacao.Mercadoria || o.Papel != PapelDoVendedor.Revende ? null
                : o.Revenda switch { TipoDeRevenda.Atacado => "atacado", TipoDeRevenda.Varejo => "varejo", _ => "não sei" }),
            ("Valor", o => FormatoBr.Reais(o.Valor)),
            ("Frete", o => FormatoBr.Reais(o.Frete)),
            ("Seguro", o => FormatoBr.Reais(o.Seguro)),
            ("Outras despesas", o => FormatoBr.Reais(o.Outras)),
            ("Desconto", o => FormatoBr.Reais(o.Desconto)),
            ("Quem vende", o => o.Vendedor.Nome()),
            ("Anexo do Simples", o => o.Simples?.Anexo.ToString()),
            ("Receita em 12 meses", o => o.Simples is { } s ? FormatoBr.Reais(s.Receita12Meses) : null),
            ("Receita do mês", o => o.Simples is { } s ? FormatoBr.Reais(s.ReceitaDoMes) : null),
            ("Quem compra", o => o.Comprador.Nome()),
            ("Para que compra", o => !o.CompradorEhEmpresa ? null : o.CompradorRevende ? "revenda ou insumo" : "uso próprio"),
            ("O que o comprador faz", o => o.Tipo != TipoOperacao.Mercadoria || !o.CompradorEhEmpresa ? null
                : o.AtividadeDoComprador switch
                {
                    AtividadeDoComprador.Fabricante => "fabricante",
                    AtividadeDoComprador.Atacado => "atacadista",
                    AtividadeDoComprador.Varejo => "varejista",
                    _ => "não sei",
                }),
            ("Estado de origem", o => o.Origem),
            ("Estado de destino", o => o.Destino),
            ("Produto importado", o => o.Tipo == TipoOperacao.Mercadoria ? o.ProdutoImportado ? "sim" : "não" : null),
            ("Imposto de hoje do serviço", o => o.Tipo != TipoOperacao.Servico || o.Simples is not null ? null : o.SemIss switch { null => "ISS", ServicoSemIss.Icms => "ICMS", _ => "nenhum" }),
            ("ICMS", o => DoIcms(o, FormatoBr.Porcento(o.Hoje.Icms))),
            ("ICMS entre estados", o => DoIcms(o, o.Hoje.IcmsInterestadual is { } i ? FormatoBr.Porcento(i) : "o da lei")),
            ("FCP", o => DoIcms(o, FormatoBr.Porcento(o.Hoje.Fcp))),
            ("Redução da base do ICMS", o => DoIcms(o, FormatoBr.Porcento(o.Hoje.ReducaoDaBase))),
            ("IPI", o => DoIcms(o, FormatoBr.Porcento(o.Hoje.Ipi))),
            ("ISS", o => o.Simples is null && o.PagaIss ? FormatoBr.Porcento(o.Hoje.Iss) : null),
            ("PIS e Cofins", o => o.Simples is not null ? null : o.Hoje.PisCofins switch
            {
                PisCofinsHoje.Normal => "normal do regime",
                PisCofinsHoje.Cumulativo => "cumulativo",
                PisCofinsHoje.Zero => "alíquota zero",
                PisCofinsHoje.ZeroComCorte => "zero com o corte",
                _ => $"{FormatoBr.Porcento(o.Hoje.PisInformado)} e {FormatoBr.Porcento(o.Hoje.CofinsInformado)}",
            }),
            (DeOndeVemOPisCofins, o => o.Simples is not null ? null : o.Hoje.RegraDoPisCofins == "operacao.nota" ? "como na nota" : o.Hoje.RegraDoPisCofins?.Split('.')[0] switch
            {
                null => "pela regra do produto",
                "manual" => "escolhido à mão",
                "declarado" => "como na EFD",
                "operacao" => "benefício desta venda",
                _ => "regra confirmada",
            }),
        ];
        (string Campo, Func<Hipoteses, string> Valor)[] dasHipoteses =
        [
            ("CBS e IBS somados, de 2029 a 2033", Textos.NomeDoCenario),
            ("CBS e IBS na base do ICMS e do ISS", h => h.NovosNaBaseDoIcmsEIss ? "entram" : "ficam fora"),
            ("ISS na base do PIS e da Cofins", h => h.IssForaDoPisCofins ? "fora" : "dentro"),
            ("Revenda de monofásicos", h => h.CorteNaRevendaDeMonofasicos == true ? "10% da alíquota normal" : "alíquota zero"),
            ("Metade de um centavo", h => h.Arredondamento == MidpointRounding.ToEven ? "vai para o par" : "vai para cima"),
        ];
        Mudanca[] mudancas =
        [
            .. daVenda.Select(c => (c.Campo, A: c.Valor(a.Operacao), B: c.Valor(b.Operacao)))
                .Concat(dasHipoteses.Select(c => (c.Campo, A: (string?)c.Valor(a.Hipoteses), B: (string?)c.Valor(b.Hipoteses))))
                .Where(c => c.A is not null && c.B is not null && c.A != c.B)
                .Select(c => new Mudanca(c.Campo, c.A!, c.B!)),
        ];
        // Com o PIS e a Cofins já na lista, de onde eles vêm seria repetir a mesma mudança.
        return mudancas.Any(m => m.Campo == "PIS e Cofins") ? [.. mudancas.Where(m => m.Campo != DeOndeVemOPisCofins)] : mudancas;
    }

    private const string DeOndeVemOPisCofins = "Resposta sobre o PIS e a Cofins";

    private static string? DoIcms(Operacao o, string valor) => o.Simples is null && o.PagaIcms ? valor : null;
}
