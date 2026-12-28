using System.Globalization;
using Simulador.Empresa.Planilha;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.Empresa.Notas;

/// <summary>O que o relatório não diz e é da empresa que o abriu.</summary>
public sealed record EmpresaDaPlanilha(RegimeVendedor Regime, string Uf);

/// <param name="Erro">Por que nada entrou. Vazio quando a planilha foi lida.</param>
public sealed record LeituraDeNotas(IReadOnlyList<NotaFiscal> Notas, IReadOnlyList<string> Avisos, string Erro = "");

/// <summary>
/// Um relatório de notas exportado por outro sistema, uma linha por item ou por nota: as linhas do mesmo número viram
/// uma nota, e o CFOP diz o que ela é. Nome e CPF de cliente e de fornecedor não são lidos; do CNPJ fica só um resumo
/// que não volta atrás, na memória (decisão 14).
/// </summary>
public static class PlanilhaDeNotas
{
    private const int LinhasDeTitulo = 20;
    private const decimal MaiorValor = 999_999_999.99m, MaiorAliquota = 40;

    // Um arquivo ruim não pode encher a tela: os avisos por linha têm teto, e o que se cita dele é cortado.
    private const int MaiorAvisoPorLinha = 50, MaiorTrecho = 40, MaiorNumero = 60;

    private static readonly string[] FormatosDeData = ["d/M/yyyy", "d-M-yyyy", "yyyy-M-d"];

    private enum Coluna { Numero, Serie, Data, Cfop, Item, Ncm, Valor, ValorDaNota, Uf, Cst, Aliquota, ValorDoIcms, Icms, Situacao, Cnpj }

    /// <param name="DeQuem">O resumo do CNPJ. Vazio quando a planilha não tem.</param>
    private sealed record Linha(int Numero, string Nota, string Serie, string Cfop, string DeQuem, IReadOnlyList<string> Celulas)
    {
        public bool Entrada => Cfop[0] is '1' or '2' or '3';
    }

    /// <summary>O arquivo exportado: vale a primeira aba que é um relatório de notas. O que não abre vira o motivo.</summary>
    public static LeituraDeNotas Abrir(Stream arquivo, EmpresaDaPlanilha empresa, TabelasEmbutidas t, CancellationToken cancelar = default)
    {
        try
        {
            var planilha = ArquivoDePlanilha.Abrir(arquivo);
            LeituraDeNotas? primeira = null;
            for (var i = 0; i < planilha.Abas.Count; i++)
            {
                var aba = planilha.Ler(i, cancelar: cancelar);
                var lida = Ler(aba.Linhas, empresa, t);
                if (lida.Erro.Length == 0)
                {
                    List<string> avisos = [.. lida.Avisos];
                    if (planilha.Abas.Count > 1)
                    {
                        avisos.Add($"Li só a aba \"{Trecho(planilha.Abas[i])}\".");
                    }
                    if (aba.Cortada)
                    {
                        avisos.Add("A planilha é grande demais, e o fim dela ficou de fora.");
                    }
                    return lida with { Avisos = avisos };
                }
                primeira ??= lida;
            }
            return primeira ?? new([], [], "A planilha está vazia.");
        }
        catch (ErroDaPlanilha e)
        {
            return new([], [], e.Message);
        }
    }

    public static LeituraDeNotas Ler(IReadOnlyList<LinhaDaPlanilha> linhas, EmpresaDaPlanilha empresa, TabelasEmbutidas t)
    {
        var (titulo, colunas) = Titulos(linhas);
        if (Falta(colunas) is { Length: > 0 } erro)
        {
            return new([], [], erro);
        }
        List<string> avisos = [], porLinha = [];
        var temItens = colunas.ContainsKey(Coluna.Valor) && (colunas.ContainsKey(Coluna.Item) || colunas.ContainsKey(Coluna.Ncm));
        if (!temItens)
        {
            avisos.Add("O relatório não tem os produtos nem o NCM: falta a regra de cada produto.");
        }
        foreach (var naoUsada in linhas[titulo].Celulas.Where(c => Palpite.Palavras(c).Any(p => p is "desconto" or "descontos" or "frete" or "ipi")))
        {
            avisos.Add($"Não usei a coluna \"{Trecho(naoUsada)}\".");
        }
        if (!colunas.ContainsKey(Coluna.Data))
        {
            avisos.Add("Sem a coluna da data: tratei tudo como um mês só.");
        }
        var icms = DoIcms(linhas, titulo, colunas, avisos);
        var lidas = Separar(linhas.Skip(titulo + 1), colunas, avisos, porLinha);
        List<NotaFiscal> notas = [];
        // Só com o total, repetido em cada linha, outro valor no mesmo número é outra nota.
        string Total(Linha l) => !colunas.ContainsKey(Coluna.Valor) && colunas.TryGetValue(Coluna.ValorDaNota, out var i) && i < l.Celulas.Count ? l.Celulas[i] : "";
        foreach (var grupo in lidas.GroupBy(l => (l.Nota, l.Serie, l.Entrada, l.DeQuem, Total(l))))
        {
            if (Montar([.. grupo], colunas, icms, empresa, t, porLinha) is { } nota)
            {
                notas.Add(nota);
            }
        }
        avisos.AddRange(porLinha.Take(MaiorAvisoPorLinha));
        if (porLinha.Count > MaiorAvisoPorLinha)
        {
            avisos.Add($"E mais {porLinha.Count - MaiorAvisoPorLinha} avisos sobre linhas e notas.");
        }
        return new(notas, avisos);
    }

    private static string Trecho(string texto) => texto.Length > MaiorTrecho ? $"{texto[..MaiorTrecho]}…" : texto;

    private static string Falta(Dictionary<Coluna, int> colunas) =>
        !colunas.ContainsKey(Coluna.Numero) ? "Não achei a coluna do número da nota."
        : !colunas.ContainsKey(Coluna.Cfop) ? "Não achei a coluna do CFOP: sem ela não dá para separar venda de devolução, transferência e compra."
        : !colunas.ContainsKey(Coluna.Valor) && !colunas.ContainsKey(Coluna.ValorDaNota) ? "Não achei a coluna do valor."
        : "";

    // A linha dos títulos é a primeira que diz o número e mais alguma coisa que só um relatório de notas tem.
    private static (int, Dictionary<Coluna, int>) Titulos(IReadOnlyList<LinhaDaPlanilha> linhas)
    {
        var melhor = (0, new Dictionary<Coluna, int>());
        for (var i = 0; i < Math.Min(linhas.Count, LinhasDeTitulo); i++)
        {
            var colunas = Colunas(linhas[i]);
            if (colunas.Count > melhor.Item2.Count)
            {
                melhor = (i, colunas);
            }
        }
        return melhor;
    }

    private static Dictionary<Coluna, int> Colunas(LinhaDaPlanilha titulos)
    {
        var achadas = new Dictionary<Coluna, (int Indice, int Pontos)>();
        for (var i = 0; i < titulos.Celulas.Count; i++)
        {
            if (Que(Palpite.Palavras(titulos.Celulas[i])) is var (coluna, pontos) && (!achadas.TryGetValue(coluna, out var ja) || pontos > ja.Pontos))
            {
                achadas[coluna] = (i, pontos);
            }
        }
        return achadas.ToDictionary(a => a.Key, a => a.Value.Indice);
    }

    private static (Coluna, int)? Que(string[] p)
    {
        if (p.Length == 0)
        {
            return null;
        }
        bool Tem(params string[] quais) => p.Any(quais.Contains);
        bool Comeca(params string[] quais) => p.Any(x => quais.Any(q => x.StartsWith(q, StringComparison.Ordinal)));
        var dinheiro = Tem("valor", "vlr", "vl", "total", "r$", "preco");
        // A UF de quem emite ou vende não é a do destino.
        if (Tem("cnpj") && !Tem("chave"))
        {
            return (Coluna.Cnpj, 1);
        }
        if (Tem("cliente", "fornecedor", "destinatario", "emitente", "origem", "cpf", "chave", "pedido", "tipo"))
        {
            return Tem("uf") && Tem("cliente", "destinatario") ? (Coluna.Uf, 1) : null;
        }
        if (Tem("cfop"))
        {
            return dinheiro ? null : (Coluna.Cfop, 1);
        }
        if (Tem("icms"))
        {
            if (Tem("cst", "csosn"))
            {
                return (Coluna.Cst, 1);
            }
            if (Tem("st", "difal", "base", "bc"))
            {
                return null;
            }
            return Tem("%") || Comeca("aliq") ? (Coluna.Aliquota, 1) : dinheiro ? (Coluna.ValorDoIcms, 1) : (Coluna.Icms, 1);
        }
        if (Tem("cst", "csosn"))
        {
            return p.All(x => x is "cst" or "csosn" or "cod" or "codigo" or "do" or "da" or "de") ? (Coluna.Cst, 1) : null;
        }
        if (Tem("ncm"))
        {
            return (Coluna.Ncm, 1);
        }
        if (Tem("uf", "estado"))
        {
            return (Coluna.Uf, 2);
        }
        if (Tem("situacao", "status"))
        {
            return (Coluna.Situacao, 1);
        }
        if (Tem("serie"))
        {
            return (Coluna.Serie, 1);
        }
        if (Tem("data", "dt", "emissao"))
        {
            return (Coluna.Data, 1);
        }
        if (dinheiro)
        {
            if (Tem("pis", "cofins", "ipi", "iss", "fcp", "frete", "desconto", "descontos", "base", "bc", "medio") || Comeca("unit"))
            {
                return null;
            }
            return Tem("nota", "nf", "nfe") ? (Coluna.ValorDaNota, 1) : (Coluna.Valor, Tem("total") ? 2 : 1);
        }
        if (Tem("produto", "item", "mercadoria") || Comeca("descri"))
        {
            return Comeca("cod") || Tem("numero", "n", "num") ? null : (Coluna.Item, Comeca("descri") ? 2 : 1);
        }
        if (Tem("nota", "nf", "nfe"))
        {
            return (Coluna.Numero, 3);
        }
        return Tem("numero", "num", "nro", "n") ? (Coluna.Numero, 2) : Tem("documento", "doc") ? (Coluna.Numero, 1) : null;
    }

    // Que coluna dá a alíquota: a que diz a porcentagem ou a que dá o valor em reais. Só "ICMS" pode ser uma ou outra.
    private static (int Coluna, bool EmReais, bool EmFracao)? DoIcms(IReadOnlyList<LinhaDaPlanilha> linhas, int titulo, Dictionary<Coluna, int> colunas, List<string> avisos)
    {
        if (colunas.TryGetValue(Coluna.Aliquota, out var aliquota))
        {
            return (aliquota, false, EhFracao(aliquota));
        }
        if (colunas.TryGetValue(Coluna.ValorDoIcms, out var emReais))
        {
            return (emReais, true, false);
        }
        if (colunas.TryGetValue(Coluna.Icms, out var icms))
        {
            if (linhas.Skip(titulo + 1).Any(l => l.Na(icms).Contains('%', StringComparison.Ordinal)))
            {
                return (icms, false, false);
            }
            avisos.Add($"Não sei se a coluna \"{Trecho(linhas[titulo].Na(icms))}\" é valor ou alíquota: usei a alíquota do estado.");
        }
        return null;

        // O Excel guarda 18% como 0,18, e é assim que a coluna sai quando ninguém pôs o formato.
        bool EhFracao(int coluna) => linhas.Skip(titulo + 1).Select(l => l.Na(coluna)).Where(a => !a.Contains('%', StringComparison.Ordinal))
            .Select(FormatoBr.Ler).Where(a => a is not null and not 0).ToList() is { Count: > 0 } numeros && numeros.TrueForAll(a => a is > 0 and <= MaiorAliquota / 100);
    }

    private static List<Linha> Separar(IEnumerable<LinhaDaPlanilha> dados, Dictionary<Coluna, int> colunas, List<string> avisos, List<string> porLinha)
    {
        List<Linha> lidas = [];
        var (canceladas, ocultas) = (0, 0);
        foreach (var linha in dados.Where(l => !l.Vazia))
        {
            string Na(Coluna c) => colunas.TryGetValue(c, out var i) ? linha.Na(i) : "";
            var numero = Na(Coluna.Numero).Trim();
            if (EhTotal(numero.Length > 0 ? numero : linha.Celulas.FirstOrDefault(c => c.Length > 0) ?? ""))
            {
                continue;
            }
            if (linha.Oculta)
            {
                ocultas++;
                continue;
            }
            var situacao = Palpite.Palavras(Na(Coluna.Situacao));
            if (situacao.Any(s => s.StartsWith("cancel", StringComparison.Ordinal) || s.StartsWith("deneg", StringComparison.Ordinal) || s.StartsWith("inutiliz", StringComparison.Ordinal)))
            {
                canceladas++;
                continue;
            }
            if (numero.Length == 0)
            {
                porLinha.Add($"Linha {linha.Numero}: está sem o número da nota e ficou de fora.");
                continue;
            }
            if (numero.Length > MaiorNumero)
            {
                porLinha.Add($"Linha {linha.Numero}: \"{Trecho(numero)}\" não é um número de nota, e a linha ficou de fora.");
                continue;
            }
            var cfop = Conferidor.LerCfop(Na(Coluna.Cfop));
            if (cfop.Length == 0)
            {
                porLinha.Add($"Linha {linha.Numero}: não entendi o CFOP \"{Trecho(Na(Coluna.Cfop))}\" e ficou de fora.");
                continue;
            }
            lidas.Add(new(linha.Numero, SemZeros(numero), SemZeros(Na(Coluna.Serie).Trim()), cfop, LeitorDaNfe.ResumoDaEmpresa(Na(Coluna.Cnpj)) ?? "", linha.Celulas));
        }
        if (canceladas > 0)
        {
            avisos.Add(canceladas == 1 ? "1 linha de nota cancelada, denegada ou inutilizada ficou de fora." : $"{canceladas} linhas de nota cancelada, denegada ou inutilizada ficaram de fora.");
        }
        if (ocultas > 0)
        {
            avisos.Add(ocultas == 1 ? "1 linha escondida no Excel ficou de fora." : $"{ocultas} linhas escondidas no Excel ficaram de fora.");
        }
        return lidas;
    }

    /// <summary>
    /// 11 números com os dois dígitos verificadores certos. CNPJ que começa com zeros e foi salvo como número
    /// também pode ficar com 11.
    /// </summary>
    private static bool EhCpf(string documento)
    {
        if (!documento.Trim().All(c => char.IsAsciiDigit(c) || c is '.' or '-' or ' '))
        {
            return false;
        }
        int[] digitos = [.. documento.Where(char.IsAsciiDigit).Select(c => c - '0')];
        int Verificador(int quantos) => digitos.Take(quantos).Select((d, i) => d * (quantos + 1 - i)).Sum() * 10 % 11 % 10;
        return digitos.Length == 11 && digitos[9] == Verificador(9) && digitos[10] == Verificador(10);
    }

    private static NotaFiscal? Montar(
        IReadOnlyList<Linha> linhas, Dictionary<Coluna, int> colunas, (int Coluna, bool EmReais, bool EmFracao)? icms, EmpresaDaPlanilha empresa, TabelasEmbutidas t, List<string> avisos)
    {
        string Na(Linha l, Coluna c) => colunas.TryGetValue(c, out var i) && i < l.Celulas.Count ? l.Celulas[i] : "";
        var numero = linhas[0].Nota;
        var movimentos = linhas.Select(l => Movimentos.Ler(l.Cfop)).ToList();
        var devolucao = movimentos.TrueForAll(m => m is Movimento.DevolucaoDeVenda or Movimento.DevolucaoDeCompra);
        var primeiro = linhas[0].Cfop[0];
        var entrada = linhas[0].Entrada;
        // A UF da planilha é a do outro lado: do cliente na saída, do fornecedor na entrada.
        var doOutro = primeiro is '5' or '1' ? empresa.Uf
            : primeiro is '7' or '3' ? "EX"
            : linhas.Select(l => Na(l, Coluna.Uf).Trim().ToUpperInvariant()).FirstOrDefault(t.Estados.Contains) ?? "";
        var (origem, destino) = entrada ? (doOutro, empresa.Uf) : (empresa.Uf, doOutro);
        if (origem.Length == 0)
        {
            avisos.Add($"Compra de outro estado sem a UF do fornecedor: a nota {numero} ficou de fora.");
            return null;
        }
        if (destino.Length == 0)
        {
            avisos.Add($"Venda para outro estado sem a UF do cliente: a nota {numero} não tem como ser calculada.");
        }

        var totais = linhas.Select(l => Valor(Na(l, Coluna.ValorDaNota), devolucao)).OfType<decimal>().Distinct().ToList();
        var temItens = colunas.ContainsKey(Coluna.Valor) && (colunas.ContainsKey(Coluna.Item) || colunas.ContainsKey(Coluna.Ncm));
        List<ItemDaNota> itens = [];
        foreach (var l in colunas.ContainsKey(Coluna.Valor) ? linhas : [])
        {
            if (Valor(Na(l, Coluna.Valor), devolucao) is not { } valor)
            {
                avisos.Add($"Linha {l.Numero}: não entendi o valor \"{Trecho(Na(l, Coluna.Valor))}\" e ficou de fora.");
                continue;
            }
            var nome = Na(l, Coluna.Item).Trim();
            itens.Add(Item(l, itens.Count + 1, nome.Length > 0 ? nome : $"Nota {numero}", valor));
        }
        if (!colunas.ContainsKey(Coluna.Valor))
        {
            // Só há o total: ele não dá para dividir entre dois CFOP, e o relatório o repete em cada linha.
            if (totais.Count != 1 || linhas.Select(l => l.Cfop).Distinct().Count() > 1)
            {
                avisos.Add($"A nota {numero} tem mais de um valor ou de um CFOP e só o total: ficou de fora.");
                return null;
            }
            itens.Add(Item(linhas[0], 1, $"Nota {numero}", totais[0]));
        }
        if (itens.Count == 0)
        {
            return null;
        }
        DateOnly? emissao = DateOnly.TryParseExact(Na(linhas[0], Coluna.Data).Trim().Split(' ')[0], FormatosDeData, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data) ? data : null;
        var daNota = totais is [var total] ? total : itens.Sum(i => i.Valor);
        // Na compra, o regime é o do fornecedor: a planilha só o diz quando traz o CSOSN, que tem três números.
        var crt = entrada ? itens.Any(i => i.CstDoIcms.Length == 3) ? 1 : 3 : empresa.Regime == RegimeVendedor.SimplesNacional ? 1 : 3;
        return new()
        {
            Numero = numero,
            Serie = linhas[0].Serie,
            Emissao = emissao,
            Finalidade = devolucao ? 4 : 1,
            Entrada = entrada,
            // Na entrada, a coluna é a de quem vendeu. Sem ela não há prova, e nada muda.
            VendedorPessoa = entrada && EhCpf(Na(linhas[0], Coluna.Cnpj)),
            Crt = crt,
            UfDoEmitente = origem,
            UfDoDestino = destino,
            Total = daNota,
            Itens = itens,
            DePlanilha = true,
            Identidade = string.Join(':', "planilha", entrada ? "e" : "s", linhas[0].DeQuem, numero, linhas[0].Serie,
                emissao?.ToString("yyyyMMdd", CultureInfo.InvariantCulture), daNota.ToString(CultureInfo.InvariantCulture)),
        };

        ItemDaNota Item(Linha l, int ordem, string nome, decimal valor)
        {
            var cst = string.Concat(Na(l, Coluna.Cst).Trim().TakeWhile(char.IsAsciiDigit));
            var ncm = temItens ? string.Concat(Na(l, Coluna.Ncm).Where(char.IsAsciiDigit)) : "";
            return new()
            {
                Numero = ordem,
                Nome = nome,
                Ncm = ncm,
                // A planilha pode não trazer o CST: o NCM do regime monofásico dos combustíveis (classificação 620) já diz.
                Combustivel = t.Busca.PorCodigo(ncm, null) is { } produto && produto.Classificacao.Codigo.StartsWith("620", StringComparison.Ordinal),
                Cfop = l.Cfop,
                Valor = valor,
                // O Excel grava 02 como 2 numa coluna de número.
                CstDoIcms = cst.Length == 1 ? "0" + cst : cst,
                Icms = Aliquota(l, valor),
            };
        }

        decimal Aliquota(Linha l, decimal valor)
        {
            if (icms is var (coluna, emReais, emFracao) && coluna < l.Celulas.Count && FormatoBr.Ler(l.Celulas[coluna]) is { } escrito)
            {
                var aliquota = emReais ? decimal.Round(Math.Abs(escrito) / valor * 100, 2) : escrito * (emFracao ? 100 : 1);
                if (aliquota is >= 0 and <= MaiorAliquota)
                {
                    return aliquota;
                }
            }
            // Sem a alíquota, vale a da tabela: a interna na venda no estado, a interestadual para fora.
            return origem == destino ? t.IcmsInterno(empresa.Uf).Valor
                : origem != "EX" && destino is { Length: 2 } and not "EX" ? t.IcmsInterestadual(origem, destino, importado: false) : 0;
        }
    }

    // A devolução vem negativa em alguns relatórios: o CFOP já diz que é devolução.
    // Arredonda antes de conferir: 0,001 é zero.
    private static decimal? Valor(string escrito, bool devolucao) =>
        FormatoBr.Ler(escrito) is { } v && decimal.Round(devolucao ? Math.Abs(v) : v, 2, MidpointRounding.ToEven) is > 0 and <= MaiorValor and var certo ? certo : null;

    private static bool EhTotal(string texto) => Palpite.Palavras(texto) is [var primeira, ..] && primeira is "total" or "totais" or "subtotal" or "soma";

    private static string SemZeros(string numero) => numero.All(char.IsAsciiDigit) && numero.TrimStart('0') is { Length: > 0 } sem ? sem : numero;
}
