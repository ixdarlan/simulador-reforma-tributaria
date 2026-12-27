namespace Simulador.Sped;

/// <summary>Uma venda ou compra de um código, na média do mês. <see cref="DoSimples"/> só vale na compra.</summary>
internal sealed record ProdutoDoMes(string Ncm, string Nome, decimal Valor, PisCofinsDoProduto PisCofins = PisCofinsDoProduto.Normal, decimal Pis = 0, decimal Cofins = 0, bool DoSimples = false, string Motivo = "");

/// <summary>As EFD somadas e divididas pelos meses que vieram: filiais do mesmo mês contam um mês só.</summary>
internal sealed class DetalheDasEfd
{
    // A faixa de ICMS que o Simples passa adiante, pelos anexos I e II.
    private const decimal MenorIndicio = 1.36m, MaiorIndicio = 3.98m;

    private readonly IReadOnlyList<EfdContribuicoes> _contribuicoes;
    private readonly IReadOnlyList<EfdIcmsIpi> _icms;
    private readonly int _mesesDeContribuicoes, _mesesDeIcms;

    public DetalheDasEfd(ArquivosLidos a)
    {
        (_contribuicoes, _icms) = (a.Contribuicoes, a.IcmsIpi);
        _mesesDeContribuicoes = Math.Max(1, _contribuicoes.Select(e => e.Inicio).Distinct().Count());
        _mesesDeIcms = Math.Max(1, _icms.Select(e => e.Inicio).Distinct().Count());

        PelasContribuicoes = _contribuicoes.Any(e => e.VendaTotal > 0);
        var vendas = _contribuicoes.SelectMany(e => e.Vendas).ToList();
        Produtos =
        [
            .. vendas.Where(v => !v.TemSt).GroupBy(v => (v.Ncm, v.PisCofins, v.Pis, v.Cofins, v.Motivo))
                .Select(g => new ProdutoDoMes(g.Key.Ncm, g.MaxBy(v => v.Valor)!.Nome, g.Sum(v => v.Valor) / _mesesDeContribuicoes, g.Key.PisCofins, g.Key.Pis, g.Key.Cofins, Motivo: g.Key.Motivo)).OrderByDescending(p => p.Valor),
        ];
        VendasComSt = PelasContribuicoes ? vendas.Where(v => v.TemSt).Sum(v => v.Valor) / _mesesDeContribuicoes : DoIcms(e => e.VendasComSt);
        VendasSemProduto = PelasContribuicoes ? DasContribuicoes(e => e.VendaSemProduto) : DoIcms(e => e.Vendas);

        var compras = _icms.SelectMany(e => e.Compras).ToList();
        var semSt = compras.Where(c => !c.TemSt).ToList();
        Suspeitos =
        [
            .. semSt.GroupBy(c => c.Fornecedor.Documento)
                .Where(f => f.Sum(c => c.Valor) > 0 && f.Sum(c => c.Icms) / f.Sum(c => c.Valor) * 100 is >= MenorIndicio and <= MaiorIndicio)
                .OrderByDescending(f => f.Sum(c => c.Valor)).Select(f => f.First().Fornecedor),
        ];
        var documentos = Suspeitos.Select(s => s.Documento).ToHashSet();
        Comprados =
        [
            .. semSt.GroupBy(c => (c.Ncm, Simples: documentos.Contains(c.Fornecedor.Documento)))
                .Select(g => new ProdutoDoMes(g.Key.Ncm, g.MaxBy(c => c.Valor)!.Nome, g.Sum(c => c.Valor) / _mesesDeIcms, DoSimples: g.Key.Simples)).OrderByDescending(p => p.Valor),
        ];
        ComprasComSt = compras.Where(c => c.TemSt).Sum(c => c.Valor) / _mesesDeIcms;
        ValorDosSuspeitos = Comprados.Where(c => c.DoSimples).Sum(c => c.Valor);
        var dosOutros = semSt.Where(c => !documentos.Contains(c.Fornecedor.Documento)).ToList();
        IcmsDasCompras = dosOutros.Sum(c => c.Valor) is > 0 and var total ? dosOutros.Sum(c => c.Icms) / total * 100 : null;
        IcmsDasVendas = _icms.Sum(e => e.Vendas) is > 0 and var vendido ? _icms.Sum(e => e.IcmsDasVendas) / vendido * 100 : null;
        var ultimo = _icms.Where(e => e.Inventario is not null).Select(e => e.Inventario!.Data).DefaultIfEmpty().Max();
        Inventarios = [.. _icms.Select(e => e.Inventario).OfType<Inventario>().Where(i => i.Data == ultimo).Distinct()];
    }

    /// <summary>Falso quando as vendas vêm do resumo da EFD ICMS/IPI, que não tem produto.</summary>
    public bool PelasContribuicoes { get; }

    /// <summary>Do maior para o menor, sem os que têm ICMS-ST.</summary>
    public IReadOnlyList<ProdutoDoMes> Produtos { get; }
    public decimal VendasSemProduto { get; }
    public decimal VendasComSt { get; }

    /// <summary>Tudo o que a empresa vendeu no estado e no país.</summary>
    public decimal Vendas => Produtos.Sum(p => p.Valor) + VendasSemProduto + VendasComSt;

    public IReadOnlyList<ProdutoDoMes> Comprados { get; }
    public decimal ComprasComSt { get; }

    /// <summary>Sem o que voltou ao fornecedor.</summary>
    public decimal Compras => Math.Max(0, Comprados.Sum(p => p.Valor) + ComprasComSt - DoIcms(e => e.DevolucoesDeCompra));

    /// <summary>Quem passa um crédito de ICMS do tamanho do que o Simples passa.</summary>
    public IReadOnlyList<FornecedorLido> Suspeitos { get; }
    public decimal ValorDosSuspeitos { get; }

    /// <summary>Em porcentagem. Nulo quando não há compra, ou só do Simples.</summary>
    public decimal? IcmsDasCompras { get; }
    public decimal? IcmsDasVendas { get; }

    /// <summary>O mais novo, um para cada filial.</summary>
    public IReadOnlyList<Inventario> Inventarios { get; }

    /// <summary>
    /// Os códigos que a empresa vende só com PIS e Cofins zerados pelo que o produto é: CST 04, 06 ou 07. A venda zerada
    /// por causa da operação, como a exportação, não diz como o item foi comprado.
    /// </summary>
    public IReadOnlySet<string> SemPisCofins => _contribuicoes.SelectMany(e => e.Vendas).Where(v => v.Ncm.Length > 0).GroupBy(v => v.Ncm)
        .Where(g => g.All(v => v.PisCofins == PisCofinsDoProduto.Zero) && g.Any(v => v.Motivo is "" or "07")).Select(g => g.Key).ToHashSet();

    public bool TemIcms => _icms.Count > 0;
    public bool TemContribuicoes => _contribuicoes.Count > 0;
    public bool Industria => _icms.Any(e => e.Industria);
    public decimal Servicos => DasContribuicoes(e => e.ServicosPrestados);
    public decimal Iss => DasContribuicoes(e => e.Iss);
    public decimal OutrasReceitas => DasContribuicoes(e => e.OutrasReceitas);
    public decimal Exportacao => PelasContribuicoes ? DasContribuicoes(e => e.Exportacao) : DoIcms(e => e.Exportacao);
    public decimal Ativo => DoIcms(e => e.Ativo);
    public decimal UsoEConsumo => DoIcms(e => e.UsoEConsumo);
    public decimal Energia => DoIcms(e => e.Energia);
    public decimal Frete => DoIcms(e => e.Frete);
    public decimal IcmsARecolher => DoIcms(e => e.ARecolher);
    public decimal PisCofinsARecolher => DasContribuicoes(e => e.ARecolher);

    public decimal Natureza(params string[] codigos) => DasContribuicoes(e => codigos.Sum(c => e.Despesas.GetValueOrDefault(c)));

    /// <summary>O regime da última. Nulo quando o arquivo não diz.</summary>
    public int? Regime => _contribuicoes.Count == 0 ? null : _contribuicoes[^1].Regime;

    private decimal DasContribuicoes(Func<EfdContribuicoes, decimal> valor) => _contribuicoes.Sum(valor) / _mesesDeContribuicoes;

    private decimal DoIcms(Func<EfdIcmsIpi, decimal> valor) => _icms.Sum(valor) / _mesesDeIcms;
}
