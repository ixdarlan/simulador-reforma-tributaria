using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.Empresa.Notas;

public enum Gravidade
{
    /// <summary>O que está escrito não é o que a tabela ou a conta dão.</summary>
    Difere,

    /// <summary>Pode estar certo: depende de algo que o XML não diz.</summary>
    Confira,

    Informacao,
}

/// <summary>Uma diferença entre o que a nota traz e o que o programa esperava, com a norma.</summary>
public sealed record Achado(Gravidade Gravidade, string Assunto, string Escrito, string Esperado, string Norma, string Detalhe = "")
{
    /// <summary>Com mais itens que isto, a frase diz só quantos faltam.</summary>
    private const int MaximoDeItens = 10;

    public IReadOnlyList<int> Itens { get; init; } = [];

    public string Frase => $"{NomeDaGravidade}, {QuaisItens}. {Assunto}. Na nota: {Minuscula(Escrito)}. Esperado: {Esperado}.";

    public string Porque => $"{Detalhe} {Norma}.".TrimStart();

    private string NomeDaGravidade => Gravidade switch
    {
        Gravidade.Difere => "Difere",
        Gravidade.Confira => "Confira",
        _ => "Para saber",
    };

    private string QuaisItens => Itens switch
    {
        [] => "nota inteira",
        [var um] => $"item {um}",
        { Count: <= MaximoDeItens } => $"itens {string.Join(", ", Itens.Take(Itens.Count - 1))} e {Itens[^1]}",
        _ => $"itens {string.Join(", ", Itens.Take(MaximoDeItens))} e mais {Itens.Count - MaximoDeItens}",
    };

    // "Sem os campos" entra no meio da frase; "R$ 9,00" e os códigos ficam como estão.
    private static string Minuscula(string texto) => texto.StartsWith("Sem ", StringComparison.Ordinal) ? "s" + texto[1..] : texto;
}

/// <summary>
/// Revisa o que já foi emitido: o código de classificação contra o NCM, a redução contra a tabela, a base de cálculo,
/// a conta de IBS e CBS e os totais. Não diz se a Sefaz aceita a nota, que passa por centenas de outras regras.
/// </summary>
public sealed record RaioXDaNota(IReadOnlyList<Achado> Achados, int Itens, int ComCampos)
{
    private const string Codigo = "Código de classificação";

    private const string RegraGeral = "000001";

    public string Resumo
    {
        get
        {
            if (ComCampos == 0)
            {
                return "Esta nota não traz os campos da reforma (cClassTrib, IBS e CBS).";
            }
            var pontos = Achados.Count(a => a.Gravidade != Gravidade.Informacao);
            var quantos = pontos switch { 0 => "Nenhuma diferença", 1 => "1 ponto para olhar", _ => $"{pontos} pontos para olhar" };
            return $"{quantos}. Itens com os campos da reforma: {ComCampos} de {Itens}.";
        }
    }

    // Ato Conjunto RFB/CGIBS 4/2026, alterado pelo 7/2026 e pelo 27/2026; LC 214, art. 60.
    private const string NormaDoPrazo = "LC 214/2025, art. 60, e Ato Conjunto RFB/CGIBS 4/2026, com as mudanças do 7 e do 27/2026";

    private const string NormaDoLeiaute = "Leiaute da NF-e, NT 2025.002";

    private const string NormaDaBase = "LC 214/2025, art. 12";

    private const string Base = "Base de cálculo";

    private static readonly DateOnly RegimeRegular = new(2026, 8, 3);
    private static readonly DateOnly SemInscricao = new(2026, 12, 1);
    private static readonly DateOnly MonofasicoEImportacao = new(2027, 1, 1);
    private static readonly DateOnly Simples = new(2027, 3, 1);

    public static RaioXDaNota Conferir(NotaFiscal nota, TabelasEmbutidas tabelas)
    {
        var achados = nota.Itens.SelectMany(i => (i.IbsCbs is { } r ? DoItem(nota, i, r, tabelas) : [SemCampos(nota, i)])
            .Select(a => (Achado: a, i.Numero)));
        // O mesmo recado em vários itens aparece uma vez, com a lista deles.
        return new(
            [.. achados.GroupBy(x => x.Achado with { Itens = [] }).Select(g => g.Key with { Itens = [.. g.Select(x => x.Numero)] }), .. DosTotais(nota)],
            nota.Itens.Count,
            nota.Itens.Count(i => i.IbsCbs is not null));
    }

    private static Achado SemCampos(NotaFiscal nota, ItemDaNota item)
    {
        var simples = nota.Crt is 1 or 2 or 4;
        var desde = simples ? Simples
            : item.Combustivel || item.Cfop.StartsWith('3') ? MonofasicoEImportacao
            : nota.EmitenteIsento ? SemInscricao
            : RegimeRegular;
        Achado Novo(Gravidade gravidade, string detalhe) =>
            new(gravidade, "Campos da reforma", "Sem os campos", "cClassTrib, IBS e CBS", NormaDoPrazo, detalhe);
        return nota.Emissao switch
        {
            null => Novo(Gravidade.Confira, "A nota não diz a data de emissão."),
            { } dia when dia < desde => Novo(Gravidade.Informacao, $"Nesta data ainda não era obrigatório: passou a ser em {FormatoBr.Data(desde)}."),
            _ when simples => Novo(Gravidade.Confira,
                $"Quem é do Simples sem opção pelo regime regular preenche desde {FormatoBr.Data(desde)}. O XML não diz se houve opção."),
            _ => Novo(Gravidade.Difere, $"A nota deveria trazer esses campos desde {FormatoBr.Data(desde)}."),
        };
    }

    private static IEnumerable<Achado> DoItem(NotaFiscal nota, ItemDaNota item, IbsCbsDaNota r, TabelasEmbutidas tabelas)
    {
        var classe = tabelas.Classificacoes.FirstOrDefault(c => c.Codigo == r.Classificacao);
        if (DoCodigo(item, r, classe, tabelas) is { } codigo)
        {
            yield return codigo;
        }
        if (r.Base is not { } baseDaConta)
        {
            yield break;
        }
        if (DaBase(nota, item, r, classe, baseDaConta) is { } daBase)
        {
            yield return daBase;
        }
        var teste = nota.Emissao is { } emissao && nota.Crt == 3 ? Teste(tabelas, emissao) : null;
        (string Nome, TributoDaNota? Lido, decimal? Reducao, Parametro<decimal>? Aliquota)[] tributos =
        [
            ("do IBS do estado", r.IbsUf, classe?.ReducaoIbs, teste?.IbsEstado),
            ("do IBS do município", r.IbsMun, classe?.ReducaoIbs, teste?.IbsMunicipio),
            ("da CBS", r.Cbs, classe?.ReducaoCbs, teste?.Cbs),
        ];
        foreach (var (nome, lido, reducao, aliquota) in tributos)
        {
            if (lido is null)
            {
                continue;
            }
            if (aliquota is not null && lido.Aliquota != aliquota.Valor)
            {
                yield return new(Gravidade.Difere, $"Alíquota {nome}", Percentual(lido.Aliquota), Percentual(aliquota.Valor), aliquota.Fontes[0].Norma,
                    nota.Emissao is { Year: 2026 } ? "Em 2026 vale a alíquota de teste." : "Em janeiro e fevereiro de 2027 a nota destaca a alíquota de teste, sem recolher.");
            }
            // Com alíquota zero não há o que reduzir.
            if (reducao is { } certa && lido.Aliquota != 0 && lido.Reducao != certa)
            {
                var comEla = lido is { Diferido: 0, Devolvido: 0 }
                    ? $" Com ela, o valor seria {FormatoBr.Reais(Sobre(baseDaConta, lido.Aliquota * (100 - certa) / 100))}."
                    : "";
                yield return new(Gravidade.Difere, $"Redução {nome}", FormatoBr.Porcento(lido.Reducao), FormatoBr.Porcento(certa), classe!.Fontes[0].Norma,
                    $"É a redução do código {classe.Codigo}, escrito na nota.{comEla}");
            }
            var efetiva = lido.Aliquota * (100 - lido.Reducao) / 100;
            // Na compra de governo a alíquota tem um redutor próprio, que o programa não confere.
            if (lido.Efetiva is { } escrita && !nota.CompraDeGoverno && Math.Abs(escrita - efetiva) > 0.0001m)
            {
                yield return new(Gravidade.Difere, $"Alíquota efetiva {nome}", Percentual(escrita), Percentual(efetiva), NormaDoLeiaute,
                    "É a alíquota com a redução escrita.");
            }
            var valor = Sobre(baseDaConta, lido.Efetiva ?? efetiva) - lido.Diferido - lido.Devolvido;
            if (Math.Abs(lido.Valor - valor) > 0.01m)
            {
                yield return new(Gravidade.Difere, $"Valor {nome}", FormatoBr.Reais(lido.Valor), FormatoBr.Reais(valor), NormaDoLeiaute,
                    "Base vezes a alíquota, menos o diferido e o devolvido.");
            }
        }
        if (r.Ibs is { } soma && r.IbsUf is { } uf && r.IbsMun is { } municipio && Math.Abs(soma - uf.Valor - municipio.Valor) > 0.01m)
        {
            yield return new(Gravidade.Difere, "Total do IBS", FormatoBr.Reais(soma), FormatoBr.Reais(uf.Valor + municipio.Valor), NormaDoLeiaute,
                "É a parte do estado mais a do município.");
        }
    }

    /// <summary>
    /// A base é o valor da operação sem os tributos que o art. 12, § 2º, tira. Só a do regime normal: o Simples não destaca
    /// o que vai no DAS. A importação tem base própria, e o complemento e o ajuste não repetem a operação.
    /// </summary>
    private static Achado? DaBase(NotaFiscal nota, ItemDaNota item, IbsCbsDaNota r, Classificacao? classe, decimal escrita)
    {
        if (nota.Crt != 3 || item.Cfop.StartsWith('3') || nota.Finalidade is not (1 or 4))
        {
            return null;
        }
        var p = r.Parcelas;
        (string Nome, decimal Valor)[] mais =
            [("frete", item.Frete), ("seguro", item.Seguro), ("outras despesas", item.Outras), ("Imposto de Importação", p.Importacao), ("Imposto Seletivo", p.Seletivo)];
        (string Nome, decimal Valor)[] menos =
        [
            ("desconto", item.Desconto), ("ICMS", p.Icms), ("ICMS do destino", p.IcmsDoDestino), ("PIS", p.Pis), ("Cofins", p.Cofins), ("ISS", p.Iss),
        ];
        var certa = item.Valor + mais.Sum(x => x.Valor) - menos.Sum(x => x.Valor);
        if (Math.Abs(escrita - certa) <= 0.01m)
        {
            return null;
        }
        static string Lista(IEnumerable<(string Nome, decimal Valor)> parcelas) =>
            Juntar([.. parcelas.Where(x => x.Valor != 0).Select(x => $"{x.Nome} {FormatoBr.Reais(x.Valor)}")]);
        var composicao = $"Valor {FormatoBr.Reais(item.Valor)}"
            + (Lista(mais) is { Length: > 0 } soma ? $", mais {soma}" : "")
            + (Lista(menos) is { Length: > 0 } sai ? $", menos {sai}" : "") + ".";
        var duvida = p.EmAberto || !item.NoTotal || nota.Finalidade == 4 || r.Cst is not ("000" or "200") || classe is not { TemConta: true };
        return new(duvida ? Gravidade.Confira : Gravidade.Difere, Base, FormatoBr.Reais(escrita), FormatoBr.Reais(certa), NormaDaBase, composicao);
    }

    private static string Juntar(IReadOnlyList<string> partes) => partes.Count switch
    {
        0 => "",
        1 => partes[0],
        _ => $"{string.Join(", ", partes.Take(partes.Count - 1))} e {partes[^1]}",
    };

    /// <summary>Cada total escrito é a soma do mesmo campo nos itens (regras W34 a W56 da NT 2025.002).</summary>
    private static IEnumerable<Achado> DosTotais(NotaFiscal nota)
    {
        var itens = nota.Itens.Select(i => i.IbsCbs).OfType<IbsCbsDaNota>().ToList();
        if (nota.Totais is not { } t)
        {
            if (itens.Count > 0)
            {
                yield return new(Gravidade.Difere, "Totais do IBS e da CBS", "Sem o grupo", "o grupo com os totais", $"{NormaDoLeiaute}, regra W34-20");
            }
            yield break;
        }
        (string Nome, string Regra, decimal? Escrito, Func<IbsCbsDaNota, decimal?> DoItem)[] totais =
        [
            ("da base de cálculo", "W35", t.Base, i => i.Base),
            ("do diferimento do IBS do estado", "W38-10", t.IbsUfDiferido, i => i.IbsUf?.Diferido),
            ("do IBS do estado devolvido", "W39-10", t.IbsUfDevolvido, i => i.IbsUf?.Devolvido),
            ("do IBS do estado", "W41-10", t.IbsUf, i => i.IbsUf?.Valor),
            ("do diferimento do IBS do município", "W43-10", t.IbsMunDiferido, i => i.IbsMun?.Diferido),
            ("do IBS do município devolvido", "W44-10", t.IbsMunDevolvido, i => i.IbsMun?.Devolvido),
            ("do IBS do município", "W46-10", t.IbsMun, i => i.IbsMun?.Valor),
            ("do IBS", "W47-10", t.Ibs, i => i.Ibs),
            ("do diferimento da CBS", "W53-10", t.CbsDiferido, i => i.Cbs?.Diferido),
            ("da CBS devolvida", "W54-10", t.CbsDevolvido, i => i.Cbs?.Devolvido),
            ("da CBS", "W56-10", t.Cbs, i => i.Cbs?.Valor),
        ];
        foreach (var (nome, regra, escrito, doItem) in totais)
        {
            var soma = itens.Sum(i => doItem(i) ?? 0);
            if (escrito is { } total && Math.Abs(total - soma) > 0.01m)
            {
                // A regra W35-10 foi retirada da NT: o total da base é opcional, mas continua sendo a soma.
                var norma = regra == "W35" ? NormaDoLeiaute : $"{NormaDoLeiaute}, regra {regra}";
                yield return new(Gravidade.Difere, $"Total {nome}", FormatoBr.Reais(total), FormatoBr.Reais(soma), norma, "É a soma do mesmo campo nos itens.");
            }
        }
    }

    private static Achado? DoCodigo(ItemDaNota item, IbsCbsDaNota r, Classificacao? classe, TabelasEmbutidas tabelas)
    {
        var escrito = r.Classificacao;
        if (!tabelas.Ncm.ContainsKey(item.Ncm))
        {
            return new(Gravidade.Confira, Codigo, escrito, "Não conferido", NormaDoLeiaute, $"O NCM {item.Ncm} não está na tabela do programa.");
        }
        var possiveis = tabelas.Busca.Tributacoes(item.Ncm);
        var sugerida = possiveis[0];
        if (escrito == sugerida.Codigo)
        {
            return null;
        }
        var codigos = possiveis.Concat(tabelas.ClassificacoesDoProduto(item.Ncm)).Select(c => c.Codigo).Distinct().ToList();
        var umaSo = tabelas.SoUmaRegra(item.Ncm) && sugerida.TemConta;
        var norma = sugerida.Fontes[0].Norma;
        if (escrito.Length == 0)
        {
            return new(Gravidade.Difere, Codigo, "vazio", sugerida.Codigo, NormaDoLeiaute, "O grupo do IBS e da CBS veio sem o cClassTrib.");
        }
        if (classe is null)
        {
            return new(Gravidade.Confira, Codigo, escrito, sugerida.Codigo, norma, $"O código {escrito} não está na tabela oficial de códigos que o programa usa.");
        }
        if (!codigos.Contains(escrito) && !tabelas.ValeSoParaProdutos(escrito))
        {
            return new(Gravidade.Confira, Codigo, escrito, sugerida.Codigo, classe.Fontes[0].Norma,
                $"O código {escrito} depende da operação, e não do NCM: o programa sugere o {sugerida.Codigo} pelo produto.");
        }
        // O código escrito é uma regra da lei para este NCM: vale conforme a condição dela, que o XML não diz.
        if (escrito != RegraGeral && codigos.Contains(escrito))
        {
            return new(Gravidade.Confira, Codigo, escrito, string.Join(", ", codigos), classe.Fontes[0].Norma,
                $"O {escrito} é uma regra da lei para este NCM e vale conforme a condição dela. Confira se é o caso.");
        }
        // Sugerir o geral quando há outra regra para o NCM não é dizer que se paga o imposto cheio.
        var geralComOutra = sugerida.Codigo == RegraGeral && codigos.Count > 1;
        var valor = geralComOutra ? "" : Diferenca(r, sugerida);
        return umaSo && !geralComOutra
            ? new(Gravidade.Difere, Codigo, escrito, sugerida.Codigo, norma, valor)
            : new(Gravidade.Confira, Codigo, escrito, string.Join(", ", codigos), norma,
                $"O NCM tem mais de uma regra. O programa sugere o {sugerida.Codigo}. {valor}".TrimEnd());
    }

    /// <summary>Quanto de CBS e IBS o item teria com o código sugerido. Vazio quando não muda ou não há como comparar.</summary>
    private static string Diferenca(IbsCbsDaNota r, Classificacao sugerida)
    {
        if (r is not { Base: { } baseDaConta } || !sugerida.TemConta)
        {
            return "";
        }
        (TributoDaNota? Lido, decimal Reducao)[] tributos = [(r.IbsUf, sugerida.ReducaoIbs), (r.IbsMun, sugerida.ReducaoIbs), (r.Cbs, sugerida.ReducaoCbs)];
        var lidos = tributos.Where(t => t.Lido is not null).ToList();
        if (lidos.Any(t => t.Lido!.Diferido != 0 || t.Lido.Devolvido != 0))
        {
            return "";
        }
        var seria = lidos.Sum(t => Sobre(baseDaConta, t.Lido!.Aliquota * (100 - t.Reducao) / 100));
        var traz = lidos.Sum(t => t.Lido!.Valor);
        return seria == traz ? "" : $"Com o {sugerida.Codigo}, a CBS e o IBS do item seriam {FormatoBr.Reais(seria)}; a nota traz {FormatoBr.Reais(traz)}.";
    }

    private static decimal Sobre(decimal baseDaConta, decimal aliquota) => decimal.Round(baseDaConta * aliquota / 100, 2, MidpointRounding.AwayFromZero);

    // Fora dos períodos de teste, o programa não sabe que alíquota a nota deveria trazer.
    private static AliquotasDoPeriodo? Teste(TabelasEmbutidas tabelas, DateOnly emissao) =>
        tabelas.Periodos(Hipoteses.Marco).FirstOrDefault(p => p.EhTeste && p.Inicio <= emissao && emissao <= p.Fim) is { } periodo
            ? tabelas.Aliquotas(periodo, new Hipoteses())
            : null;

    private static string Percentual(decimal valor) => FormatoBr.Aliquota(valor) + "%";
}
