using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Empresa.Notas;

/// <param name="Valor">Média de um mês.</param>
public sealed record ForaDoMes(Area Area, string Motivo, decimal Valor, int Itens);

/// <summary>O que as notas não dizem e a pessoa respondeu. Nulo: vale o que o programa supõe.</summary>
/// <param name="Regimes">Por fornecedor (<see cref="FornecedorDasNotas.Chave"/>): Lucro Real ou Presumido.</param>
public sealed record SemNasNotas(
    decimal? Receita12Meses = null,
    IReadOnlyDictionary<string, RegimeVendedor>? Regimes = null,
    IReadOnlyDictionary<string, AnexoSimples>? Anexos = null);

/// <summary>Um fornecedor das notas de compra. As notas não guardam o nome: ele é dito pelos números delas.</summary>
/// <param name="Chave">O resumo do CNPJ, que não sai da memória. Vazia para as linhas da planilha.</param>
/// <param name="Valor">A soma das notas dele, no período lido.</param>
/// <param name="Anexo">Só no Simples: o que o CFOP das notas indica.</param>
public sealed record FornecedorDasNotas(string Chave, IReadOnlyList<string> Notas, string Uf, decimal Valor, AnexoSimples? Anexo);

/// <summary>O mês da empresa que sai das notas.</summary>
/// <param name="Devolvido">Quanto das vendas foi abatido, em média de um mês.</param>
/// <param name="PerguntarRegime">As notas não dizem se é Lucro Real ou Presumido, e ninguém disse.</param>
/// <param name="NosItens">A soma dos itens das notas de venda, antes de abater. Ao lado de <paramref name="NasNotas"/>, mostra se fecha.</param>
public sealed record MesDasNotas(
    DadosDaEmpresa Empresa,
    IReadOnlyList<ForaDoMes> Fora,
    decimal Devolvido,
    decimal DevolvidoNasCompras,
    bool PerguntarRegime,
    decimal NosItens,
    decimal NasNotas,
    IReadOnlyList<string> Avisos)
{
    /// <summary>Fora do Simples e sem nenhuma nota com a alíquota de PIS e Cofins que diria o regime. Do maior para o menor.</summary>
    public IReadOnlyList<FornecedorDasNotas> SemRegime { get; init; } = [];

    public IReadOnlyList<FornecedorDasNotas> DoSimples { get; init; } = [];
}

/// <summary>
/// As notas de um mês como a empresa de sempre (decisão 12): o que é igual na conta vira um grupo, e as devoluções
/// abatem do mesmo produto. Não há outro motor.
/// </summary>
public static class SomaDasNotas
{
    /// <summary>A receita de 12 meses de quem vende no Simples, que a nota não diz. Na compra muda o crédito, e a tela diz que é suposta.</summary>
    public const decimal ReceitaDoFornecedor = 600_000;

    /// <summary>A chave dos fornecedores que o XML traz sem CNPJ.</summary>
    public const string SemCnpj = "sem-cnpj";

    public static MesDasNotas Montar(NotasSeparadas s, DadosDaEmpresa? aberta, RegimeVendedor? respondido, Hipoteses h, TabelasEmbutidas t, SemNasNotas? sem = null)
    {
        sem ??= new();
        List<FornecedorDasNotas> semRegime = [], doSimples = [];
        Dictionary<string, (RegimeVendedor? DaNota, AnexoSimples Anexo)> fornecedores = new(StringComparer.Ordinal);
        foreach (var dele in s.Compras.GroupBy(Fornecedor, StringComparer.Ordinal))
        {
            // De quem é pessoa não se pergunta o regime nem o anexo.
            var comRegime = dele.Where(n => !n.VendedorPessoa).ToList();
            var (noSimples, fora) = (comRegime.Where(DoSimplesNacional).ToList(), comRegime.Where(n => !DoSimplesNacional(n)).ToList());
            // Uma nota com a alíquota responde por todas do mesmo fornecedor.
            var daNota = fora.Select(n => RespostasDaNota.Sugeridas(n).Regime).FirstOrDefault(x => x is not null);
            var doCfop = noSimples.Any(n => RespostasDaNota.Sugeridas(n).Anexo == AnexoSimples.II) ? AnexoSimples.II : AnexoSimples.I;
            fornecedores[dele.Key] = (daNota, doCfop);
            FornecedorDasNotas Dele(List<NotaFiscal> notas, AnexoSimples? anexo) =>
                new(dele.Key, [.. notas.Select(n => n.Numero).Distinct()], MaisComum(notas.Select(n => n.UfDoEmitente)) ?? "", notas.Sum(n => n.Total), anexo);
            if (noSimples.Count > 0)
            {
                doSimples.Add(Dele(noSimples, doCfop));
            }
            if (daNota is null && fora.Count > 0)
            {
                semRegime.Add(Dele(fora, null));
            }
        }
        // A empresa aberta só ajuda se as notas puderem ser dela.
        var dela = aberta is not null && (aberta.Cnpj is null || s.Empresa is null || LeitorDaNfe.ResumoDaEmpresa(aberta.Cnpj) == s.Empresa) ? aberta : null;
        var (regime, perguntar) = Regime(s, dela, respondido);
        var uf = MaisComum(s.Vendas.Select(n => n.UfDoEmitente)) ?? MaisComum(s.Compras.Select(n => n.UfDoDestino)) ?? aberta?.Uf ?? t.Estados[0];
        var anexo = s.Vendas.SelectMany(n => n.Itens).Any(ContaDaNota.EhDeFabrica) ? AnexoSimples.II : AnexoSimples.I;
        var meses = Math.Max(1, s.Meses.Count);
        List<string> avisos = [];
        var todas = s.Vendas.Concat(s.Compras).Concat(s.Devolucoes).Concat(s.DevolucoesDeCompra).ToList();
        if (todas.Exists(n => n.DePlanilha) && todas.Exists(n => !n.DePlanilha))
        {
            avisos.Add("As notas em XML e as da planilha não são comparadas entre si: a mesma nota nas duas conta duas vezes.");
        }

        var deOutroMes = s.Compras.Concat(s.Devolucoes).Concat(s.DevolucoesDeCompra)
            .Any(n => n.Emissao is { } dia && !s.Meses.Contains(NotasDoMes.Mes(dia)));
        if (deOutroMes)
        {
            avisos.Add("Há compras ou devoluções de outro mês nestas notas: entraram no mês das vendas.");
        }

        var vendas = new Soma(Area.Vendas);
        foreach (var n in s.Vendas)
        {
            var sugeridas = RespostasDaNota.Sugeridas(n);
            var respostas = sugeridas with { Regime = regime, Anexo = anexo, Receita12Meses = ReceitaDoFornecedor };
            vendas.Juntar(n, respostas, compra: false, h, t);
        }
        var compras = new Soma(Area.Compras);
        foreach (var n in s.Compras)
        {
            var chave = Fornecedor(n);
            var (daNota, doCfop) = fornecedores[chave];
            var doVendedor = DoSimplesNacional(n) ? RegimeVendedor.SimplesNacional
                : RespostasDaNota.Sugeridas(n).Regime ?? daNota ?? sem.Regimes?.GetValueOrDefault(chave, RegimeVendedor.LucroReal) ?? RegimeVendedor.LucroReal;
            // Sem resposta, o anexo sai do CFOP: venda de produção própria é do II.
            var doAnexo = sem.Anexos is { } ditos && ditos.TryGetValue(chave, out var dito) ? dito : doCfop;
            // O que ninguém disse, nem a nota nem a resposta, fica marcado. De quem é pessoa não se supõe nada.
            var suposto = n.VendedorPessoa ? null
                : DoSimplesNacional(n)
                    ? sem.Anexos?.ContainsKey(chave) == true ? null : new SupostoNasNotas(Anexo: doAnexo, Receita: ReceitaDoFornecedor)
                    : RespostasDaNota.Sugeridas(n).Regime is null && daNota is null && sem.Regimes?.ContainsKey(chave) != true ? new SupostoNasNotas(Regime: doVendedor) : null;
            compras.Juntar(n, new(doVendedor, doAnexo, ReceitaDoFornecedor, TipoComprador.LucroReal, true), compra: true, h, t, suposto);
        }
        if (s.Compras.Any(n => n.VendedorPessoa))
        {
            avisos.Add(ContaDaNota.AvisoDoVendedorPessoa);
        }
        var devolvido = vendas.Devolver(s.Devolucoes, avisos, "venda");
        var devolvidoNasCompras = compras.Devolver(s.DevolucoesDeCompra, avisos, "compra");

        var deOnde = NotasDoMes.DeOnde(s.Vendas.Concat(s.Compras));
        var grupos = vendas.Grupos(meses).Concat(compras.Grupos(meses)).Select(g => g with { DeOnde = deOnde }).ToList();
        var noMes = grupos.Where(g => g.Area == Area.Vendas).Sum(g => g.Operacao.ValorDaOperacao);
        if (s.Meses.Count > 1)
        {
            avisos.Insert(0, $"As notas são de {s.Meses.Count} meses, de {s.Meses[0]:MM/yyyy} a {s.Meses[^1]:MM/yyyy}. Vale a média de um mês.");
        }
        // Sem a contabilidade, a receita de 12 meses é o mês vezes 12, até a pessoa dizer outra.
        var simples = regime == RegimeVendedor.SimplesNacional
            ? dela?.Simples ?? new(anexo, sem.Receita12Meses ?? Math.Min(noMes * 12, Validador.LimiteDoSimples), Math.Min(noMes, Validador.LimiteDoSimples / 12))
            : null;
        // A receita emprestada da empresa aberta leva a marca que tinha.
        var receitaSuposta = dela?.Simples is not null ? dela.ReceitaSupostaNasNotas : sem.Receita12Meses is null ? simples?.Receita12Meses : null;
        var empresa = new DadosDaEmpresa
        {
            Nome = dela?.Nome ?? "Empresa das notas",
            Cnpj = dela?.Cnpj,
            Regime = regime,
            Uf = uf,
            AnoDosDados = s.Meses.Count > 0 ? s.Meses[^1].Year : null,
            Simples = simples,
            ReceitaSupostaNasNotas = simples is not null && receitaSuposta > 0 ? receitaSuposta : null,
            VendasComStFora = s.Vendas.Count > 0 ? vendas.ComSt(meses) : null,
            ComprasComStFora = s.Compras.Count > 0 ? compras.ComSt(meses) : null,
            Grupos = grupos,
        };
        return new(empresa, [.. vendas.Fora(meses), .. compras.Fora(meses)], Centavos(devolvido / meses), Centavos(devolvidoNasCompras / meses), perguntar,
            s.Vendas.Sum(n => n.Itens.Where(i => i.NoTotal).Sum(i => i.NaNota)), s.Vendas.Sum(n => n.Total), avisos)
        {
            SemRegime = [.. semRegime.OrderByDescending(f => f.Valor)],
            DoSimples = [.. doSimples.OrderByDescending(f => f.Valor)],
        };
    }

    private static (RegimeVendedor, bool Perguntar) Regime(NotasSeparadas s, DadosDaEmpresa? dela, RegimeVendedor? respondido)
    {
        if (s.Vendas.Any(n => n.Crt is 1 or 2))
        {
            return (RegimeVendedor.SimplesNacional, false);
        }
        var itens = s.Vendas.SelectMany(n => n.Itens).ToList();
        // As alíquotas de cada regime aparecem nas vendas de produto comum.
        var real = itens.Count(i => i is { Pis: 1.65m, Cofins: 7.6m });
        var presumido = itens.Count(i => i is { Pis: 0.65m, Cofins: 3 });
        if (respondido is { } r)
        {
            return (r, false);
        }
        if (dela is { Regime: RegimeVendedor.LucroReal or RegimeVendedor.LucroPresumido })
        {
            return (dela.Regime, false);
        }
        return real > presumido ? (RegimeVendedor.LucroReal, false) : presumido > real ? (RegimeVendedor.LucroPresumido, false) : (RegimeVendedor.LucroPresumido, true);
    }

    // Sem CNPJ no XML (produtor rural com CPF) não há como separar um do outro, e não são os da planilha.
    private static string Fornecedor(NotaFiscal n) => n.Emitente ?? (n.DePlanilha ? "" : SemCnpj);

    private static bool DoSimplesNacional(NotaFiscal n) => n.Crt is 1 or 2;

    private static string? MaisComum(IEnumerable<string> ufs) =>
        ufs.Where(u => u is { Length: 2 } && u != "EX").GroupBy(u => u).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key;

    private static decimal Centavos(decimal valor) => decimal.Round(valor, 2, MidpointRounding.ToEven);

    /// <summary>Os itens que dão a mesma conta, somados.</summary>
    private sealed class Linha(Operacao modelo, string ncm)
    {
        public Operacao Modelo { get; } = modelo;
        public string Ncm { get; } = ncm;
        public decimal Valor, Frete, Seguro, Outras, Desconto, Ipi, NaNota;

        /// <summary>A parte que sobra depois das devoluções, de 0 a 1.</summary>
        public decimal Fica = 1;

        public Dictionary<string, decimal> Nomes { get; } = new(StringComparer.Ordinal);

        /// <summary>Basta uma nota suposta para marcar o grupo.</summary>
        public SupostoNasNotas? Suposto;
    }

    private sealed class Soma(Area area)
    {
        private readonly Dictionary<Operacao, Linha> _linhas = [];
        private readonly Dictionary<string, (decimal Valor, int Itens)> _fora = new(StringComparer.Ordinal);
        private decimal _comSt;

        public void Juntar(NotaFiscal n, RespostasDaNota r, bool compra, Hipoteses h, TabelasEmbutidas t, SupostoNasNotas? suposto = null)
        {
            foreach (var i in n.Itens.Where(i => i.NoTotal))
            {
                if (ContaDaNota.PorQueFora(n, i, compra) is { } motivo)
                {
                    DeFora(motivo, i);
                    continue;
                }
                var op = ContaDaNota.Operacao(n, i, r, t);
                if (Validador.Validar(op, h) is [var erro, ..])
                {
                    DeFora(erro.Texto, i);
                    continue;
                }
                var chave = op with { Valor = 0, Frete = 0, Seguro = 0, Outras = 0, Desconto = 0, Hoje = op.Hoje with { Ipi = 0 } };
                if (!_linhas.TryGetValue(chave, out var linha))
                {
                    _linhas[chave] = linha = new(chave, i.Ncm);
                }
                // Na mesma linha a conta é a mesma, e o valor suposto também.
                if (suposto is not null)
                {
                    linha.Suposto = new(suposto.Regime ?? linha.Suposto?.Regime, suposto.Anexo ?? linha.Suposto?.Anexo, suposto.Receita ?? linha.Suposto?.Receita);
                }
                linha.Valor += i.Valor;
                linha.Frete += i.Frete;
                linha.Seguro += i.Seguro;
                linha.Outras += i.Outras;
                linha.Desconto += i.Desconto;
                linha.Ipi += i.Ipi;
                linha.NaNota += i.NaNota;
                linha.Nomes[i.Nome] = linha.Nomes.GetValueOrDefault(i.Nome) + i.NaNota;
            }
        }

        private void DeFora(string motivo, ItemDaNota i)
        {
            var (valor, itens) = _fora.GetValueOrDefault(motivo);
            _fora[motivo] = (valor + i.NaNota, itens + 1);
            if (ContaDaNota.TemSt(i))
            {
                _comSt += i.NaNota;
            }
        }

        /// <returns>Quanto foi abatido.</returns>
        public decimal Devolver(IReadOnlyList<NotaFiscal> notas, List<string> avisos, string oQue)
        {
            var abatido = 0m;
            Dictionary<string, decimal> porProduto = new(StringComparer.Ordinal);
            foreach (var n in notas)
            {
                foreach (var i in n.Itens.Where(i => i.NoTotal))
                {
                    if (ContaDaNota.PorQueOProdutoFicaFora(n, i) is { } motivo)
                    {
                        // O que ficou fora da conta na ida também não abate dela na volta.
                        var (valor, itens) = _fora.GetValueOrDefault(motivo);
                        if (itens > 0)
                        {
                            _fora[motivo] = (Math.Max(0, valor - i.NaNota), itens);
                        }
                        if (ContaDaNota.TemSt(i))
                        {
                            _comSt = Math.Max(0, _comSt - i.NaNota);
                        }
                        continue;
                    }
                    porProduto[i.Ncm] = porProduto.GetValueOrDefault(i.Ncm) + i.NaNota;
                }
            }
            var semPar = 0m;
            foreach (var (ncm, devolvido) in porProduto)
            {
                var doProduto = _linhas.Values.Where(l => l.Ncm == ncm).ToList();
                var total = doProduto.Sum(l => l.NaNota);
                var daqui = Math.Min(devolvido, total);
                foreach (var l in doProduto)
                {
                    l.Fica = total == 0 ? l.Fica : (total - daqui) / total;
                }
                abatido += daqui;
                semPar += devolvido - daqui;
            }
            if (semPar == 0)
            {
                return abatido;
            }
            var resto = _linhas.Values.Sum(l => l.NaNota * l.Fica);
            var doResto = Math.Min(semPar, resto);
            foreach (var l in _linhas.Values)
            {
                l.Fica = resto == 0 ? l.Fica : l.Fica * (resto - doResto) / resto;
            }
            avisos.Add($"Há devolução de {oQue} de {Relatorio.FormatoBr.Reais(semPar)} sem {oQue} do mesmo produto nestas notas: "
                + (semPar > doResto ? "o que passou do total das outras não foi abatido." : "foi abatida dos outros produtos."));
            return abatido + doResto;
        }

        public decimal ComSt(int meses) => Centavos(_comSt / meses);

        public IEnumerable<ForaDoMes> Fora(int meses) =>
            _fora.Where(f => f.Value.Valor > 0).OrderByDescending(f => f.Value.Valor).Select(f => new ForaDoMes(area, f.Key, Centavos(f.Value.Valor / meses), f.Value.Itens));

        public IEnumerable<Grupo> Grupos(int meses)
        {
            var repetidos = _linhas.Values.GroupBy(l => (l.Ncm, Outro(l.Modelo))).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
            HashSet<string> usados = new(StringComparer.Ordinal);
            foreach (var l in _linhas.Values.OrderByDescending(l => l.NaNota))
            {
                decimal NoMes(decimal valor) => Centavos(valor * l.Fica / meses);
                var basico = l.Valor + l.Frete + l.Seguro + l.Outras - l.Desconto;
                var op = l.Modelo with
                {
                    Valor = NoMes(l.Valor),
                    Frete = NoMes(l.Frete),
                    Seguro = NoMes(l.Seguro),
                    Outras = NoMes(l.Outras),
                    Desconto = NoMes(l.Desconto),
                    Hoje = l.Modelo.Hoje with { Ipi = basico > 0 ? decimal.Round(l.Ipi / basico * 100, 6) : 0 },
                };
                // Sem o valor do produto, o arquivo da empresa não reabre, mesmo com frete.
                if (op.Valor <= 0 || op.ValorDaOperacao <= 0)
                {
                    continue;
                }
                var outro = Outro(l.Modelo);
                var h = l.Modelo.Hoje;
                // O mesmo código com duas contas: o que as separa entra no nome de dentro, que volta igual na próxima leitura.
                var diferenca = repetidos.Contains((l.Ncm, outro))
                    ? FormattableString.Invariant($":{l.Modelo.Origem}-{l.Modelo.Destino}-{(int)l.Modelo.Papel}-{(int)l.Modelo.Comprador}-{(l.Modelo.CompradorRevende ? 1 : 0)}")
                        + FormattableString.Invariant($"-{h.Icms}-{h.IcmsInterestadual}-{h.Fcp}-{h.ReducaoDaBase}-{(int)h.PisCofins}-{h.PisInformado}-{h.CofinsInformado}")
                    : "";
                // A compra de pessoa é outra conta do mesmo produto.
                diferenca += l.Modelo.VendedorNaoContribuinte ? "-pf" : "";
                var (letra, complemento) = area == Area.Vendas ? ("v", outro ? Reajuste.ParaEmpresas : "") : ("c", outro ? Reajuste.DoSimples : "");
                var fim = outro ? area == Area.Vendas ? ":e" : ":s" : "";
                var id = $"nfe:{letra}:{(l.Ncm.Length > 0 ? l.Ncm : "sem")}{diferenca}{fim}";
                // Sobrando duas iguais nisso, um número as separa: a tela e a atualização contam com nomes de dentro diferentes.
                for (var n = 2; !usados.Add(id); n++)
                {
                    id = $"nfe:{letra}:{(l.Ncm.Length > 0 ? l.Ncm : "sem")}{diferenca}-{n}{fim}";
                }
                var nome = l.Nomes.OrderByDescending(x => x.Value).First().Key;
                yield return new(id,
                    $"{(nome.Length > 0 ? nome : "Produto sem nome")}{(l.Nomes.Count > 1 ? $" e mais {l.Nomes.Count - 1}" : "")}{complemento}", area, op)
                {
                    Origem = OrigemDoDado.Lido,
                    SupostoNasNotas = l.Suposto,
                };
            }
        }

        // Na venda, o que é para empresa; na compra, o que vem do Simples.
        private bool Outro(Operacao op) => area == Area.Vendas ? op.Comprador != TipoComprador.ConsumidorFinal : op.Vendedor == RegimeVendedor.SimplesNacional;
    }
}
