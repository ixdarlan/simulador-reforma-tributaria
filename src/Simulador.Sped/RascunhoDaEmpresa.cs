using System.Globalization;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.Sped;

/// <summary>
/// Monta um mês médio da empresa com os arquivos que vieram: a ECD dá o tamanho, e as EFD, a divisão por produto.
/// Sem resposta, vale o lado prudente: menos crédito.
/// </summary>
public static class RascunhoDaEmpresa
{
    public const string ServicosDeEmpresa = "servicos", DoSimples = "simples", ParaEmpresas = "empresas", Material = "material", Crescimento = "crescimento", Tamanho = "tamanho", FornecedoresDoSimples = "fornecedores";

    /// <summary>A resposta de uma conta sem área: 100 dá crédito, 0 não dá.</summary>
    public const string DaConta = "conta:";

    private const string DaDespesa = "ecd:d:", DoSimplesNoId = ":s";

    /// <summary>Acima disto, os menores viram uma linha só: ninguém confere mais que isto na tela.</summary>
    public const int MaximoDeProdutos = 200;

    /// <summary>O mesmo limite da lista colada do Excel.</summary>
    public const int MaximoDoInventario = 5000;

    /// <summary>Até aqui, dois arquivos dizem a mesma coisa.</summary>
    private const decimal Folga = 0.02m;

    private const int MaximoDePerguntas = 5, DiasDoAno = 365, PrazoEstranho = 180;
    private const decimal Tudo = 100, MaiorCrescimento = 1000;
    private const string PeriodoDoEfeito = "2027-03";

    // Entre 3,65% e 9,25%, o meio do caminho.
    private const decimal MeioDoPisCofins = 6.45m;

    // ISS e ICMS de frete quando a contabilidade não diz: os mais comuns.
    private const decimal IssComum = 5, IcmsDoFrete = 12;

    private const string NbsDeInternet = "117022200", NbsDeFrete = "105011210", NbsDeAluguel = "110022000", NcmDeEnergia = "27160000", Aluguel = "200027";

    /// <summary>A resposta à pergunta, de 0 a 100. No crescimento, até 1.000, e pode ser negativa.</summary>
    public static bool Aceita(string pergunta, decimal resposta) =>
        pergunta == Crescimento ? resposta is > -Tudo and <= MaiorCrescimento : resposta is >= 0 and <= Tudo;

    public static Rascunho Montar(ArquivosLidos arquivos, IReadOnlyDictionary<string, decimal> respostas, Hipoteses h, TabelasEmbutidas t, ClassificadorDeContas classificador)
    {
        var leitura = new Leitura(arquivos, classificador, t);
        var empresa = leitura.Empresa(respostas);
        return new(empresa, leitura.Itens(respostas), Perguntar(leitura, respostas, h, t), Conferir(leitura, respostas, h, t), leitura.Avisos);
    }

    private static List<Pergunta> Perguntar(Leitura l, IReadOnlyDictionary<string, decimal> respostas, Hipoteses h, ITabelas t)
    {
        MesDaEmpresa Mes(string pergunta, decimal? resposta)
        {
            var com = new Dictionary<string, decimal>(respostas);
            com.Remove(pergunta);
            if (resposta is { } r)
            {
                com[pergunta] = r;
            }
            var meses = CalculoDaEmpresa.Calcular(l.Empresa(com), h, t).Periodos;
            return meses.FirstOrDefault(m => m.Periodo == PeriodoDoEfeito) ?? meses.First(m => m.Periodo.StartsWith("2027", StringComparison.Ordinal));
        }
        List<Pergunta> perguntas = [];
        void Por(string id, decimal exemplo, string texto, string porQue, Func<MesDaEmpresa, decimal> medida, params Opcao[] opcoes)
        {
            var efeito = medida(Mes(id, exemplo)) - medida(Mes(id, null));
            if (efeito != 0)
            {
                perguntas.Add(new(id, texto, porQue, Math.Abs(efeito), exemplo, opcoes.Length == 0 ? null : opcoes));
            }
        }
        if (l.TamanhosDiferentes)
        {
            Por(Tamanho, Tudo, $"A ECD tem {FormatoBr.Reais(l.PelaEcd)} de vendas por mês, e as EFD, {FormatoBr.Reais(l.PelasEfd)}. Qual usar?",
                $"A ECD é de {l.AnoDaEcd}, e as EFD, de {l.AnoDasEfd}.", m => m.SobraComSaldo, new($"ECD, {l.AnoDaEcd}", 0), new($"EFD, {l.AnoDasEfd}", Tudo));
        }
        if (l.Suspeitos.Count > 0)
        {
            var nomes = string.Join(", ", l.Suspeitos.Take(3).Select(s => s.Nome)) + (l.Suspeitos.Count > 3 ? $" e mais {l.Suspeitos.Count - 3}" : "");
            Por(FornecedoresDoSimples, 0, l.Suspeitos.Count == 1 ? $"{nomes} é do Simples?" : $"Estes fornecedores são do Simples: {nomes}?",
                "O ICMS nas notas é do tamanho do que o Simples passa. O crédito de CBS e IBS também é menor.", m => m.SobraComSaldo, new("Sim", Tudo), new("Não", 0));
        }
        if (l.Servicos > 0)
        {
            Por(ServicosDeEmpresa, Tudo, $"Dos {FormatoBr.Reais(l.Servicos)} de serviços por mês, quanto é de empresa?",
                "A conta da ECD junta empresa e pessoa física. Só o serviço de empresa dá crédito.", m => m.SobraComSaldo);
        }
        if (l.CustoDeProducao > 0)
        {
            Por(Material, Tudo, $"Do custo de {FormatoBr.Reais(l.CustoDeProducao)} por mês, quanto é compra de material?",
                "Esse custo tem salário no meio, e salário não dá crédito.", m => m.SobraComSaldo);
        }
        if (l.Compras(respostas) > 0 && l.Suspeitos.Count == 0)
        {
            Por(DoSimples, 10, "Quanto das compras vem de fornecedor do Simples?", "O arquivo não diz o regime de quem vende. O crédito que o Simples passa é bem menor.", m => m.SobraComSaldo);
        }
        if (l.VendeAlgo)
        {
            Por(ParaEmpresas, Tudo, "Quanto você vende para empresas?", "Não muda o seu imposto. Mostra o crédito que o cliente ganha.", m => m.Valor("clientes.credito"));
            Por(Crescimento, 10, $"Os números são de {l.Ano(respostas)}. Quanto as vendas cresceram de lá para cá?", "As compras andam junto. As despesas ficam como estavam.", m => m.SobraComSaldo);
        }
        // O crédito do cliente não é dinheiro da empresa: vem depois do que é.
        return [.. perguntas.OrderBy(p => p.Id == ParaEmpresas).ThenByDescending(p => p.EfeitoEmReais).Take(MaximoDePerguntas)];
    }

    /// <summary>Sem o crescimento, que é de outro ano que não o do arquivo.</summary>
    private static List<Conferencia> Conferir(Leitura l, IReadOnlyDictionary<string, decimal> respostas, Hipoteses h, ITabelas t)
    {
        if (!l.VendeAlgo)
        {
            return [];
        }
        var hoje = CalculoDaEmpresa.Calcular(l.Empresa(respostas.Where(r => r.Key != Crescimento).ToDictionary()), h, t).Hoje;
        decimal ARecolher(Imposto i) => hoje.Impostos.TryGetValue(i, out var x) ? x.Debito - x.Credito : 0;
        const string Causas = "As causas mais comuns são substituição tributária, produtos com alíquotas diferentes, fornecedor do Simples e crédito que a empresa não tomou.";
        List<Conferencia> conferencias = [];
        void Por(string nome, decimal naConta, decimal noArquivo, string seNao)
        {
            if (naConta != 0 || noArquivo != 0)
            {
                conferencias.Add(new(nome, naConta, noArquivo, seNao));
            }
        }
        if (l.TemResultado)
        {
            Por("ICMS a recolher", ARecolher(Imposto.Icms), l.IcmsDaVenda - l.IcmsRecuperado, Causas);
            Por("PIS e Cofins a recolher", ARecolher(Imposto.PisCofins), l.PisCofinsDaVenda - l.PisCofinsRecuperado, "Produto com alíquota zero ou de tributação concentrada muda este número.");
            Por("ISS a recolher", ARecolher(Imposto.Iss), l.IssDaVenda, "Serviço para outra cidade pode ter outra alíquota.");
            Por("Resultado antes de IRPJ e CSLL", hoje.Valor("antesDoIrpj") is var r && r != 0 ? r : hoje.SobraComSaldo, l.AntesDoIrpj, "Receita ou custo que ficou fora da conta explica a diferença.");
        }
        // Só com o mesmo tamanho: o imposto de um mês maior não se compara com o de um menor.
        if (l.NoTamanhoDasEfd(respostas))
        {
            if (l.Detalhe.TemIcms)
            {
                Por("ICMS a recolher, pela EFD", ARecolher(Imposto.Icms), l.Detalhe.IcmsARecolher, Causas);
            }
            if (l.Detalhe.TemContribuicoes)
            {
                Por("PIS e Cofins a recolher, pela EFD", ARecolher(Imposto.PisCofins), l.Detalhe.PisCofinsARecolher, "Produto com alíquota zero ou de tributação concentrada muda este número.");
            }
        }
        return conferencias;
    }

    /// <summary>As contas somadas por papel, em média de um mês.</summary>
    private sealed class Leitura
    {
        private readonly Ecd _ecd;
        private readonly TabelasEmbutidas _t;
        private readonly List<(ContaDaEcd Conta, PapelDaConta Papel)> _contas;
        private readonly decimal _icmsDoEstado;
        private readonly bool _temEcd;

        public Leitura(ArquivosLidos arquivos, ClassificadorDeContas classificador, TabelasEmbutidas t)
        {
            Detalhe = new(arquivos);
            var ecd = arquivos.Ecd ?? SemEcd(arquivos);
            (_ecd, _t, _temEcd) = (ecd, t, arquivos.Ecd is not null);
            AnoDasEfd = arquivos.Contribuicoes.Select(e => e.Inicio.Year).Concat(arquivos.IcmsIpi.Select(e => e.Inicio.Year)).DefaultIfEmpty(ecd.Fim.Year).Max();
            _contas = [.. ecd.Contas.Select(c => (c, classificador.Classificar(c)))];
            Uf = t.Estados.Contains(ecd.Uf) ? ecd.Uf : t.Estados[0];
            _icmsDoEstado = t.IcmsInterno(Uf).Valor;
            Avisos = [.. ecd.Avisos.Concat(arquivos.Contribuicoes.SelectMany(e => e.Avisos)).Concat(arquivos.IcmsIpi.SelectMany(e => e.Avisos)).DistinctBy(a => a.Texto)];
            Bruta = Credito(Papel.VendaDeProduto, Papel.VendaDeMercadoria, Papel.VendaDeServico, Papel.VendaDeAluguel);
            Vendas = Math.Max(0, Bruta - Math.Max(0, Debito(Papel.Devolucao)));
            Regime = DizerRegime();
            // A ECD do ano passado com as EFD deste ano é o normal: ela só sai em junho.
            if (_temEcd && arquivos.Quantos > 1 && (AnoDasEfd - AnoDaEcd) is < 0 or > 1)
            {
                Avisos.Add(new("anos", $"A ECD é de {AnoDaEcd}, e as EFD, de {AnoDasEfd}: os produtos de um ano dividem as vendas do outro."));
            }
            if (!VendeAlgo)
            {
                Avisos.Add(new("movimento", arquivos.Quantos == 1 ? "Este arquivo não tem vendas." : "Estes arquivos não têm vendas."));
            }
            if (Uf != ecd.Uf)
            {
                Avisos.Add(new("uf", $"O arquivo não diz um estado que eu conheça. Usei {Uf}: troque na Visão geral."));
            }
            if (Dias(Papel.Clientes, Bruta) > PrazoEstranho || Dias(Papel.Fornecedores, Compras(new Dictionary<string, decimal>())) > PrazoEstranho)
            {
                Avisos.Add(new("prazo", $"Pelo arquivo, o prazo de receber ou de pagar passa de {PrazoEstranho} dias. Confira: pode haver conta antiga no saldo."));
            }
        }

        public List<Aviso> Avisos { get; }
        public DetalheDasEfd Detalhe { get; }
        public int AnoDaEcd => _ecd.Fim.Year;
        public int AnoDasEfd { get; }
        public bool TemResultado => _temEcd && _ecd.TemResultado;
        public IReadOnlyList<FornecedorLido> Suspeitos => Detalhe.Suspeitos;

        /// <summary>As mercadorias vendidas por mês em cada arquivo.</summary>
        public decimal PelaEcd => Credito(Papel.VendaDeProduto, Papel.VendaDeMercadoria) * Liquido;
        public decimal PelasEfd => Detalhe.Vendas;
        public bool TamanhosDiferentes => PelaEcd > 0 && PelasEfd > 0 && Math.Abs(PelasEfd - PelaEcd) > PelaEcd * Folga;
        public bool VendeAlgo => Vendas > 0 || PelasEfd > 0 || Detalhe.Servicos > 0;

        private bool UsaAsEfd(IReadOnlyDictionary<string, decimal> r) => PelasEfd > 0 && (PelaEcd <= 0 || (TamanhosDiferentes && r.GetValueOrDefault(Tamanho) > 0));

        public bool NoTamanhoDasEfd(IReadOnlyDictionary<string, decimal> r) => PelasEfd > 0 && (UsaAsEfd(r) || !TamanhosDiferentes);

        public int Ano(IReadOnlyDictionary<string, decimal> r) => UsaAsEfd(r) || !_temEcd ? AnoDasEfd : AnoDaEcd;

        private decimal Mercadorias(IReadOnlyDictionary<string, decimal> r) => UsaAsEfd(r) ? PelasEfd : PelaEcd;

        /// <summary>A parte das vendas que não tem ICMS-ST: só ela entra na conta.</summary>
        private decimal VendaSemSt => PelasEfd <= 0 ? 1 : 1 - Detalhe.VendasComSt / PelasEfd;

        /// <summary>Quem é a empresa, quando só vieram as EFD.</summary>
        private static Ecd SemEcd(ArquivosLidos a)
        {
            var (nome, uf) = a.Contribuicoes.Select(e => (e.Nome, e.Uf)).Concat(a.IcmsIpi.Select(e => (e.Nome, e.Uf))).First();
            var meses = a.Contribuicoes.Select(e => e.Inicio).Concat(a.IcmsIpi.Select(e => e.Inicio)).ToList();
            return new() { Nome = nome, Cnpj = a.Cnpj, Uf = uf, Inicio = meses.Min(), Fim = meses.Max().AddMonths(1).AddDays(-1), Contas = [], Avisos = [] };
        }
        public string Uf { get; }
        public RegimeVendedor Regime { get; }
        public decimal Bruta { get; }
        public decimal Vendas { get; }
        public decimal Servicos => Debito(Papel.ServicosDeTerceiros);
        public decimal CustoDeProducao => Math.Max(0, Debito(Papel.CustoDeProducao));
        public decimal IcmsDaVenda => Debito(Papel.IcmsDaVenda);
        public decimal PisCofinsDaVenda => Debito(Papel.PisCofinsDaVenda);
        public decimal IssDaVenda => Debito(Papel.IssDaVenda);
        public decimal IcmsRecuperado => PorMes(De(Papel.IcmsARecuperar).Sum(c => c.Debitos));
        public decimal PisCofinsRecuperado => PorMes(De(Papel.PisCofinsARecuperar).Sum(c => c.Debitos));
        public decimal AntesDoIrpj => -PorMes(_ecd.Contas.Sum(c => c.Resultado)) + Debito(Papel.Lucro);
        private decimal Estoque => Math.Max(0, De(Papel.Estoque).Sum(c => c.SaldoFinal));
        private decimal EstoqueAntes => Math.Max(0, De(Papel.Estoque).Sum(c => c.SaldoInicial));

        /// <summary>O que saiu do estoque, mais o que ele cresceu, mais os impostos que a empresa recuperou.</summary>
        public decimal Compras(IReadOnlyDictionary<string, decimal> r)
        {
            var custo = Debito(Papel.CustoDeMercadoria) + CustoDeProducao * r.GetValueOrDefault(Material) / Tudo;
            if (Detalhe.Compras > 0 && (custo <= 0 || UsaAsEfd(r)))
            {
                return Centavos(Detalhe.Compras);
            }
            // Vendas da EFD sem as compras dela: as da ECD acompanham o tamanho.
            var tamanho = UsaAsEfd(r) && PelaEcd > 0 ? PelasEfd / PelaEcd : 1;
            return custo <= 0 ? 0 : tamanho * Math.Max(0, Centavos(custo + PorMes(Estoque - EstoqueAntes) + IcmsRecuperado + PisCofinsRecuperado));
        }

        public DadosDaEmpresa Empresa(IReadOnlyDictionary<string, decimal> r)
        {
            var cresceu = 1 + r.GetValueOrDefault(Crescimento) / Tudo;
            return new()
            {
                Nome = _ecd.Nome.Length > 0 ? _ecd.Nome : "Empresa",
                Cnpj = _ecd.Cnpj.Length > 0 ? _ecd.Cnpj : null,
                Regime = Regime,
                Uf = Uf,
                AnoDosDados = Ano(r),
                Estoque = Centavos(DoInventario ?? Estoque),
                Inventario = ItemPorItem,
                DiasParaReceber = Dias(Papel.Clientes, Bruta),
                DiasParaPagar = Dias(Papel.Fornecedores, Compras(r)),
                OutrasDespesas = Math.Max(0, Outras(r)),
                // Cresce junto com os grupos, ou o percentual compararia tamanhos diferentes.
                VendasComStFora = PelasEfd > 0 ? Centavos(VendasComSt(r) * cresceu) : null,
                ComprasComStFora = Detalhe.Compras > 0 ? Centavos(ComprasComSt(r) * cresceu) : null,
                Grupos = [.. DasVendas(r, cresceu), .. DasCompras(r, cresceu), .. DasDespesas(r)],
            };
        }

        /// <summary>Por mês, o que tem ICMS-ST e por isso fica fora da conta. Sem a EFD, zero.</summary>
        private decimal VendasComSt(IReadOnlyDictionary<string, decimal> r) => PelasEfd <= 0 ? 0 : Mercadorias(r) * (1 - VendaSemSt);

        private decimal ComprasComSt(IReadOnlyDictionary<string, decimal> r) =>
            Detalhe.Compras <= 0 ? 0 : Compras(r) * Detalhe.ComprasComSt / (Detalhe.Comprados.Sum(p => p.Valor) + Detalhe.ComprasComSt);

        /// <summary>O inventário de 31/12, se não for mais velho que a ECD.</summary>
        private decimal? DoInventario => Detalhe.Inventarios is [{ Data: { Month: 12, Day: 31 } dia }, ..] todos && (!_temEcd || dia >= _ecd.Fim) ? todos.Sum(i => i.Valor) : null;

        /// <summary>O estoque de cada produto. O que as notas de venda já trazem sem PIS e Cofins não dá o crédito de abertura.</summary>
        private IReadOnlyList<Empresa.ItemDoInventario> ItemPorItem
        {
            get
            {
                if (DoInventario is null)
                {
                    return [];
                }
                var semPisCofins = Detalhe.SemPisCofins;
                var itens = Detalhe.Inventarios.SelectMany(i => i.Itens).GroupBy(i => i.Codigo).Select(g => g.First() with { Valor = Centavos(g.Sum(i => i.Valor)) })
                    .Where(i => i.Valor > 0).OrderByDescending(i => i.Valor).ToList();
                // Pela metade, a lista daria um crédito menor: acima do limite, fica só o total.
                return itens.Count > MaximoDoInventario ? [] : [.. itens.Select(i => new Empresa.ItemDoInventario(i.Nome.Length > 0 ? i.Nome : i.Codigo, i.Ncm.Length > 0 ? i.Ncm : null, i.Valor, SemCredito(i.Ncm, semPisCofins)))];
            }
        }

        // LC 214, art. 381: o monofásico dá o crédito do estoque (II), mesmo revendido em zero; o que foi comprado com
        // alíquota zero não dá (§ 1º, II). Pelo CST da venda só se tira o que o NCM não resolve.
        private bool SemCredito(string ncm, IReadOnlySet<string> semPisCofins) => EstoqueDeAbertura.Compra(ncm, _t) switch
        {
            CompraDoItem.SemImposto or CompraDoItem.BebidaFria or CompraDoItem.TalvezBebidaFria => true,
            CompraDoItem.Monofasica => false,
            _ => _t.RegraDoPisCofins(ncm)?.Tipo is not ("remedios" or "perfumaria" or "autopecas" or "pneus") && semPisCofins.Contains(ncm),
        };

        /// <summary>O que não dá crédito, mais o que ninguém respondeu, menos as outras receitas. IRPJ e CSLL ficam de fora.</summary>
        private decimal Outras(IReadOnlyDictionary<string, decimal> r) => Centavos(
            Debito(Papel.Pessoal, Papel.Fora)
            + CustoDeProducao * (Tudo - r.GetValueOrDefault(Material)) / Tudo
            + _contas.Where(c => c.Papel.Papel == Papel.Pergunta && !DaCredito(c.Conta, r)).Sum(c => PorMes(c.Conta.Resultado)));

        private static bool DaCredito(ContaDaEcd c, IReadOnlyDictionary<string, decimal> r) => r.GetValueOrDefault(DaConta + c.Codigo) > 0;

        private IEnumerable<Grupo> DasVendas(IReadOnlyDictionary<string, decimal> r, decimal cresceu)
        {
            var paraEmpresas = r.GetValueOrDefault(ParaEmpresas);
            var servicos = Credito(Papel.VendaDeServico) * Liquido;
            var icms = IcmsDasVendas;
            var iss = Aliquota(IssDaVenda, servicos);
            if (PelasEfd > 0)
            {
                foreach (var g in PorProduto(r, cresceu, icms))
                {
                    yield return g;
                }
            }
            if (Detalhe.Servicos > 0 && servicos <= 0)
            {
                foreach (var g in Partir("efd:v:servicos", "Serviços prestados", Detalhe.Servicos * cresceu, Servico(Aliquota(Detalhe.Iss, Detalhe.Servicos)), OrigemDoDado.Lido, "EFD-Contribuições, A100", paraEmpresas))
                {
                    yield return g;
                }
            }
            foreach (var (papel, id, nome, modelo) in new (Papel, string, string, Operacao)[]
            {
                (Papel.VendaDeMercadoria, "mercadorias", "Revenda de mercadorias", Mercadoria(icms)),
                (Papel.VendaDeProduto, "produtos", "Produtos de fabricação própria", Mercadoria(icms) with { Papel = PapelDoVendedor.Fabrica }),
                (Papel.VendaDeServico, "servicos", "Serviços prestados", Servico(iss)),
                (Papel.VendaDeAluguel, "alugueis", "Aluguéis recebidos", DeAluguel()),
            })
            {
                if (PelasEfd > 0 && papel is Papel.VendaDeMercadoria or Papel.VendaDeProduto)
                {
                    continue;
                }
                foreach (var g in Partir($"ecd:v:{id}", nome, Credito(papel) * Liquido * cresceu, modelo, OrigemDoDado.Lido, Onde(papel), paraEmpresas))
                {
                    yield return g;
                }
            }
        }

        /// <summary>A mesma venda em duas: para quem consome e para empresas, que tomam o crédito.</summary>
        private static IEnumerable<Grupo> Partir(string id, string nome, decimal valor, Operacao modelo, OrigemDoDado origem, string deOnde, decimal paraEmpresas)
        {
            var deEmpresas = Centavos(valor * paraEmpresas / Tudo);
            Grupo Um(string sufixo, string complemento, decimal quanto, TipoComprador comprador) => new($"{id}{sufixo}", nome + complemento, Area.Vendas,
                modelo with { Valor = quanto, Comprador = comprador, CompradorRevende = comprador != TipoComprador.ConsumidorFinal })
            { Origem = origem, DeOnde = deOnde };
            if (Centavos(valor) - deEmpresas > 0)
            {
                yield return Um("", "", Centavos(valor) - deEmpresas, TipoComprador.ConsumidorFinal);
            }
            if (deEmpresas > 0)
            {
                yield return Um(":e", Reajuste.ParaEmpresas, deEmpresas, TipoComprador.LucroReal);
            }
        }

        /// <summary>O tamanho das mercadorias, dividido como nas EFD.</summary>
        private IEnumerable<Grupo> PorProduto(IReadOnlyDictionary<string, decimal> r, decimal cresceu, decimal icms)
        {
            var escala = Mercadorias(r) / PelasEfd * cresceu;
            var arquivo = Detalhe.PelasContribuicoes ? "EFD-Contribuições" : "EFD ICMS/IPI";
            var (origem, deOnde) = UsaAsEfd(r) ? (OrigemDoDado.Lido, arquivo) : (OrigemDoDado.Deduzido, $"ECD, dividida pela {arquivo}");
            var fabrica = Detalhe.Industria || Credito(Papel.VendaDeProduto) > Credito(Papel.VendaDeMercadoria);
            var modelo = Mercadoria(icms) with { Papel = fabrica ? PapelDoVendedor.Fabrica : default };
            var (maiores, resto) = Cortar(Detalhe.Produtos);
            var repetidos = maiores.GroupBy(p => p.Ncm).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
            foreach (var p in maiores)
            {
                // O mesmo código com dois PIS e Cofins: cada um é uma linha.
                var id = $"efd:v:{p.Ncm}{(repetidos.Contains(p.Ncm) ? $":{p.PisCofins}{(p.PisCofins == PisCofinsDoProduto.Informado ? FormatoBr.Aliquota(p.Pis) : "")}".ToLowerInvariant() : "")}{(repetidos.Contains(p.Ncm) && p.Motivo.Length > 0 ? $":{p.Motivo}" : "")}";
                var hoje = modelo.Hoje with
                {
                    PisCofins = p.PisCofins switch { PisCofinsDoProduto.Zero => PisCofinsHoje.Zero, PisCofinsDoProduto.Informado => PisCofinsHoje.Informado, _ => PisCofinsHoje.Normal },
                    PisInformado = p.Pis,
                    CofinsInformado = p.Cofins,
                    RegraDoPisCofins = p.Motivo switch
                    {
                        "" => "declarado",
                        "05" => "declarado.05",
                        "08" => "operacao",
                        _ => $"operacao.{p.Motivo}",
                    },
                };
                foreach (var g in Partir(id, NomeDo(p), p.Valor * escala, ComProduto(modelo with { Hoje = hoje }, p.Ncm), origem, deOnde, r.GetValueOrDefault(ParaEmpresas)))
                {
                    yield return g;
                }
            }
            var outros = resto.Sum(p => p.Valor) + Detalhe.VendasSemProduto;
            var nome = maiores.Count == 0 ? fabrica ? "Produtos de fabricação própria" : "Revenda de mercadorias" : resto.Count > 0 ? $"Outros {resto.Count} produtos" : "Vendas sem produto no arquivo";
            foreach (var g in Partir("efd:v:outros", nome, outros * escala, modelo, origem, deOnde, r.GetValueOrDefault(ParaEmpresas)))
            {
                yield return g;
            }
        }

        private static (IReadOnlyList<ProdutoDoMes> Maiores, IReadOnlyList<ProdutoDoMes> Resto) Cortar(IReadOnlyList<ProdutoDoMes> produtos) =>
            produtos.Count <= MaximoDeProdutos ? (produtos, []) : ([.. produtos.Take(MaximoDeProdutos)], [.. produtos.Skip(MaximoDeProdutos)]);

        private static string NomeDo(ProdutoDoMes p) => p.Nome.Length > 0 ? p.Nome : p.Ncm.Length > 0 ? $"NCM {p.Ncm}" : "Produto sem código";

        /// <summary>Com a regra que a lei dá ao código. Código que as tabelas não têm fica com a regra geral.</summary>
        private Operacao ComProduto(Operacao op, string ncm) => ncm.Length > 0 && _t.Busca.PorCodigo(ncm, null) is { Servico: false } p
            ? op with { Produto = p.Codigo, Classificacao = p.Classificacao.Codigo, CategoriaDoSeletivo = p.Seletivo?.Id } : op;

        private IEnumerable<Grupo> DasCompras(IReadOnlyDictionary<string, decimal> r, decimal cresceu)
        {
            if (Detalhe.Compras > 0)
            {
                foreach (var g in CompradoPorProduto(r, cresceu))
                {
                    yield return g;
                }
                yield break;
            }
            var compras = Centavos(Compras(r) * cresceu);
            var doSimples = Centavos(compras * r.GetValueOrDefault(DoSimples) / Tudo);
            var modelo = Mercadoria(IcmsDasCompras(r)) with { CompradorRevende = true };
            if (compras - doSimples > 0)
            {
                yield return new("ecd:c:mercadorias", "Compras de mercadorias", Area.Compras, modelo with { Valor = compras - doSimples })
                { Origem = OrigemDoDado.Deduzido, DeOnde = "ECD, custo e estoque" };
            }
            if (doSimples > 0)
            {
                yield return new("ecd:c:simples", "Compras de fornecedor do Simples", Area.Compras,
                    modelo with { Valor = doSimples, Vendedor = RegimeVendedor.SimplesNacional, Simples = SimplesComum })
                { Origem = OrigemDoDado.Deduzido, DeOnde = "ECD, custo e estoque" };
            }
        }

        private IEnumerable<Grupo> CompradoPorProduto(IReadOnlyDictionary<string, decimal> r, decimal cresceu)
        {
            var escala = Compras(r) * cresceu / (Detalhe.Comprados.Sum(p => p.Valor) + Detalhe.ComprasComSt);
            var (origem, deOnde) = UsaAsEfd(r) || Debito(Papel.CustoDeMercadoria) + CustoDeProducao <= 0
                ? (OrigemDoDado.Lido, "EFD ICMS/IPI, C170") : (OrigemDoDado.Deduzido, "ECD, dividida pela EFD ICMS/IPI");
            var modelo = Mercadoria(IcmsDasCompras(r)) with { CompradorRevende = true };
            var saoDoSimples = r.GetValueOrDefault(FornecedoresDoSimples, Tudo) > 0;
            var parteDoSimples = Suspeitos.Count > 0 ? 0 : r.GetValueOrDefault(DoSimples) / Tudo;
            var produtos = Detalhe.Comprados.Select(p => p with { DoSimples = p.DoSimples && saoDoSimples })
                .GroupBy(p => (p.Ncm, p.DoSimples)).Select(g => g.First() with { Valor = g.Sum(p => p.Valor) }).OrderByDescending(p => p.Valor).ToList();
            var (maiores, resto) = Cortar(produtos);
            Grupo Um(string id, string nome, decimal valor, Operacao op, bool simples) => new($"efd:c:{id}{(simples ? DoSimplesNoId : "")}", nome + (simples ? Reajuste.DoSimples : ""), Area.Compras,
                (simples ? op with { Vendedor = RegimeVendedor.SimplesNacional, Simples = SimplesComum } : op) with { Valor = valor })
            { Origem = origem, DeOnde = deOnde };
            IEnumerable<Grupo> Partes(string id, string nome, decimal valor, Operacao op, bool simples)
            {
                var doSimples = simples ? Centavos(valor) : Centavos(valor * parteDoSimples);
                if (Centavos(valor) - doSimples > 0)
                {
                    yield return Um(id, nome, Centavos(valor) - doSimples, op, false);
                }
                if (doSimples > 0)
                {
                    yield return Um(id, nome, doSimples, op, true);
                }
            }
            foreach (var g in maiores.SelectMany(p => Partes(p.Ncm.Length > 0 ? p.Ncm : "sem", NomeDo(p), p.Valor * escala, ComProduto(modelo, p.Ncm), p.DoSimples))
                .Concat(resto.GroupBy(p => p.DoSimples).SelectMany(p => Partes("outros", $"Outros {p.Count()} produtos", p.Sum(x => x.Valor) * escala, modelo, p.Key))))
            {
                yield return g;
            }
        }

        /// <summary>Sem a contabilidade, as despesas que as EFD trazem porque dão crédito.</summary>
        private IEnumerable<Grupo> DespesasDasEfd()
        {
            Grupo Um(string id, string nome, decimal valor, TipoDeCompra tipo, string deOnde) =>
                new($"efd:d:{id}", nome, Area.Despesas, DaCompra(tipo) with { Valor = Centavos(valor) }) { Origem = OrigemDoDado.Lido, DeOnde = deOnde };
            var d = Detalhe;
            const string Contribuicoes = "EFD-Contribuições, natureza ";
            Grupo[] todas =
            [
                d.Energia > 0 ? Um("energia", "Energia elétrica", d.Energia, TipoDeCompra.Energia, "EFD ICMS/IPI, C500") : Um("energia", "Energia elétrica", d.Natureza("04"), TipoDeCompra.Energia, Contribuicoes + "04"),
                d.Frete > 0 ? Um("frete", "Fretes", d.Frete, TipoDeCompra.Frete, "EFD ICMS/IPI, D100") : Um("frete", "Armazenagem e frete", d.Natureza("07"), TipoDeCompra.Frete, Contribuicoes + "07"),
                Um("aluguel", "Aluguéis", d.Natureza("05", "06"), TipoDeCompra.Aluguel, Contribuicoes + "05 e 06"),
                Um("servicos", "Serviços de empresas", d.Natureza("03", "13", "14", "15", "16", "17"), TipoDeCompra.Servico, Contribuicoes + "03 e 13 a 17"),
                Um("material", "Material de uso e consumo", d.UsoEConsumo, TipoDeCompra.Material, "EFD ICMS/IPI, C190"),
            ];
            return todas.Where(g => g.Operacao.Valor > 0);
        }

        private IEnumerable<Grupo> DasDespesas(IReadOnlyDictionary<string, decimal> r)
        {
            if (!TemResultado)
            {
                foreach (var g in DespesasDasEfd())
                {
                    yield return g;
                }
                yield break;
            }
            foreach (var (conta, papel) in _contas)
            {
                var valor = Centavos(PorMes(conta.Resultado));
                if (valor <= 0)
                {
                    continue;
                }
                Grupo Um(string sufixo, string complemento, decimal quanto, Operacao op) =>
                    new($"{DaDespesa}{conta.Codigo}{sufixo}", conta.Nome + complemento, Area.Despesas, op with { Valor = quanto }) { Origem = OrigemDoDado.Lido, DeOnde = Onde(conta) };
                switch (papel.Papel)
                {
                    case Papel.Despesa:
                        yield return Um("", "", valor, DaCompra(papel.Compra!.Value));
                        break;
                    case Papel.Pergunta when DaCredito(conta, r):
                        yield return Um("", "", valor, Servico(IssComum));
                        break;
                    case Papel.ServicosDeTerceiros:
                        var respondeu = r.TryGetValue(ServicosDeEmpresa, out var parte);
                        var deEmpresa = Centavos(valor * parte / Tudo);
                        if (deEmpresa > 0)
                        {
                            yield return Um("", "", deEmpresa, Servico(IssComum));
                        }
                        if (valor - deEmpresa > 0)
                        {
                            yield return Um(":pf", deEmpresa > 0 ? ", de pessoa física" : "", valor - deEmpresa, Servico(IssComum) with { Creditos = new(false, false, false) }) with { FaltaResponder = !respondeu };
                        }
                        break;
                }
            }
        }

        public IReadOnlyList<ItemLido> Itens(IReadOnlyDictionary<string, decimal> r)
        {
            List<ItemLido> itens = [];
            void Por(string id, GrupoDeItens grupo, string nome, string valor, Como como, string deOnde, string? motivo = null, string? conta = null) =>
                itens.Add(new(id, grupo, nome, valor, como, deOnde, motivo, conta));
            var final = _ecd.Cnpj.Length == 14 ? $"final {_ecd.Cnpj[8..12]}-{_ecd.Cnpj[12..]}" : "";
            Por("nome", GrupoDeItens.Empresa, "Empresa", _ecd.Nome, Como.Lido, $"Registro 0000{(final.Length > 0 ? $", CNPJ {final}" : "")}");
            Por("regime", GrupoDeItens.Empresa, "Regime", Regime == RegimeVendedor.LucroReal ? "Lucro Real" : "Lucro Presumido", Como.Deduzido, _regimeDeOnde);
            Por("uf", GrupoDeItens.Empresa, "Estado", Uf, Como.Lido, "Registro 0000");
            Por("ano", GrupoDeItens.Empresa, "Período", $"{_ecd.Inicio.ToString("MM'/'yyyy", CultureInfo.InvariantCulture)} a {_ecd.Fim.ToString("MM'/'yyyy", CultureInfo.InvariantCulture)}", Como.Lido, "Registro 0000");

            var e = Empresa(r);
            foreach (var g in e.Grupos)
            {
                var como = g.FaltaResponder ? Como.FaltaResponder : g.Origem == OrigemDoDado.Lido ? Como.Lido : Como.Deduzido;
                // A conta que a pessoa disse que dá crédito: dá para mudar a resposta.
                var respondida = _contas.Find(c => c.Papel.Papel == Papel.Pergunta && g.Id == DaDespesa + c.Conta.Codigo).Conta?.Codigo;
                Por(g.Id, g.Area == Area.Vendas ? GrupoDeItens.Vendas : GrupoDeItens.Compras, g.Nome, FormatoBr.Numero(g.Operacao.Valor), como, g.DeOnde!,
                    g.FaltaResponder ? "Entrou sem crédito" : null, respondida);
            }
            if (IcmsDaVenda > 0 || PelasEfd > 0)
            {
                Por("icmsDaVenda", GrupoDeItens.Vendas, "ICMS médio das vendas", $"{FormatoBr.Aliquota(IcmsDasVendas)}%", Como.Deduzido,
                    Detalhe.IcmsDasVendas is not null ? "EFD ICMS/IPI, C190" : IcmsDaVenda > 0 ? "ICMS sobre vendas ÷ vendas" : "Padrão do estado: os arquivos não dizem");
            }
            if (Compras(r) > 0)
            {
                Por("icmsDasCompras", GrupoDeItens.Compras, "ICMS médio das compras", $"{FormatoBr.Aliquota(IcmsDasCompras(r))}%", Como.Deduzido,
                    Detalhe.IcmsDasCompras is not null ? "EFD ICMS/IPI, C170" : IcmsRecuperado > 0 ? "ICMS a recuperar ÷ compras" : "Padrão do estado: os arquivos não têm ICMS a recuperar");
            }
            if (_temEcd || DoInventario is not null)
            {
                Por("estoque", GrupoDeItens.EstoqueEPrazos, "Estoque no fim do período", FormatoBr.Numero(e.Estoque), Como.Lido, DoInventario is null ? Onde(Papel.Estoque) : $"EFD ICMS/IPI, inventário de {FormatoBr.Data(Detalhe.Inventarios[0].Data)}");
            }
            if (_temEcd)
            {
                Por("receber", GrupoDeItens.EstoqueEPrazos, "Prazo para receber", $"{e.DiasParaReceber} dias", Como.Deduzido, "Clientes ÷ vendas do ano");
                Por("pagar", GrupoDeItens.EstoqueEPrazos, "Prazo para pagar", $"{e.DiasParaPagar} dias", Como.Deduzido, "Fornecedores ÷ compras do ano");
            }
            foreach (var (id, nome, valor, deOnde, motivo) in new[]
            {
                ("st", "Vendas com ICMS-ST", VendasComSt(r), Detalhe.PelasContribuicoes ? "EFD-Contribuições" : "EFD ICMS/IPI", "O programa ainda não faz a conta da substituição tributária"),
                ("st:c", "Compras com ICMS-ST", ComprasComSt(r), "EFD ICMS/IPI, C170", "O programa ainda não faz a conta da substituição tributária"),
                ("exportacao", "Exportação", Detalhe.Exportacao, Detalhe.PelasContribuicoes ? "EFD-Contribuições" : "EFD ICMS/IPI", "Não paga imposto na venda, hoje nem na reforma"),
                ("outrasReceitas", "Outras receitas", TemResultado ? 0 : Detalhe.OutrasReceitas, "EFD-Contribuições, F100", "Aluguel, comissão ou outra: o arquivo não diz qual. Inclua em Vendas"),
                ("ativo", "Máquinas e outros bens", Detalhe.Ativo, "EFD ICMS/IPI, C190", "Não se repete todo mês"),
            })
            {
                if (Centavos(valor) > 0)
                {
                    Por(id, GrupoDeItens.ForaDaConta, nome, FormatoBr.Numero(Centavos(valor)), Como.ForaDaConta, deOnde, motivo);
                }
            }

            foreach (var (conta, papel) in _contas.Where(c => c.Papel.Papel == Papel.Pergunta && c.Conta.Resultado != 0))
            {
                var receita = conta.Resultado < 0;
                var respondida = r.ContainsKey(DaConta + conta.Codigo);
                if (!DaCredito(conta, r))
                {
                    Por($"conta:{conta.Codigo}", receita ? GrupoDeItens.ForaDaConta : GrupoDeItens.Compras, conta.Nome, FormatoBr.Numero(Math.Abs(PorMes(conta.Resultado))),
                        respondida || receita ? Como.ForaDaConta : Como.FaltaResponder, Onde(conta),
                        receita ? "Receita que o programa não sabe classificar" : respondida ? "Não dá crédito" : "Dá crédito de CBS e IBS?", receita ? null : conta.Codigo);
                }
            }
            // Folha só no total, sem o nome de ninguém.
            if (Debito(Papel.Pessoal) != 0)
            {
                Por("pessoal", GrupoDeItens.ForaDaConta, "Pessoal e encargos", FormatoBr.Numero(Debito(Papel.Pessoal)), Como.ForaDaConta, "ECD, I355", _contas.First(c => c.Papel.Papel == Papel.Pessoal).Papel.Motivo);
            }
            foreach (var (conta, papel) in _contas.Where(c => c.Papel.Papel is Papel.Fora or Papel.Lucro && c.Conta.Resultado != 0))
            {
                Por($"fora:{conta.Codigo}", GrupoDeItens.ForaDaConta, conta.Nome, FormatoBr.Numero(Math.Abs(PorMes(conta.Resultado))), Como.ForaDaConta, Onde(conta), papel.Motivo);
            }
            if (CustoDeProducao > 0 && r.GetValueOrDefault(Material) < Tudo)
            {
                Por("producao", GrupoDeItens.Compras, "Custo de produção sem material", FormatoBr.Numero(CustoDeProducao * (Tudo - r.GetValueOrDefault(Material)) / Tudo),
                    r.ContainsKey(Material) ? Como.ForaDaConta : Como.FaltaResponder, Onde(Papel.CustoDeProducao), "Salário e outros gastos da produção");
            }
            return itens;
        }

        private string _regimeDeOnde = "";

        private RegimeVendedor DizerRegime()
        {
            var doPlano = _ecd.PlanoReferencial switch { 1 => RegimeVendedor.LucroReal, 2 => RegimeVendedor.LucroPresumido, _ => (RegimeVendedor?)null };
            RegimeVendedor? daEfd = Detalhe.Regime switch { 1 or 3 => RegimeVendedor.LucroReal, 2 => RegimeVendedor.LucroPresumido, _ => null };
            if (doPlano is null && daEfd is { } peloArquivo)
            {
                _regimeDeOnde = "EFD-Contribuições, registro 0110";
                return peloArquivo;
            }
            if (doPlano is { } naEcd && daEfd is { } naEfd && naEcd != naEfd)
            {
                Avisos.Add(new("regime-efd", $"A ECD diz {Dizer(naEcd)}, e a EFD-Contribuições, {Dizer(naEfd)}. Usei o da ECD: confira na Visão geral."));
            }
            var baseDoPis = Vendas - IcmsDaVenda;
            var peloPis = PisCofinsDaVenda <= 0 || baseDoPis <= 0 ? (RegimeVendedor?)null
                : PisCofinsDaVenda / baseDoPis * Tudo > MeioDoPisCofins ? RegimeVendedor.LucroReal : RegimeVendedor.LucroPresumido;
            _regimeDeOnde = doPlano is not null ? "Plano de contas oficial, no registro 0000" : peloPis is not null ? "PIS e Cofins sobre as vendas" : "Suposto: o arquivo não diz";
            if (doPlano is { } plano && peloPis is { } pis && plano != pis)
            {
                Avisos.Add(new("regime", plano == RegimeVendedor.LucroPresumido
                    ? "O arquivo diz Lucro Presumido, mas o PIS e a Cofins são de quem está no Lucro Real. Confira o regime na Visão geral."
                    : "O arquivo diz Lucro Real, mas o PIS e a Cofins são de quem está no Presumido. Confira o regime na Visão geral."));
            }
            else if (doPlano is null)
            {
                Avisos.Add(new("regime", $"O arquivo não diz o regime. Usei {(peloPis == RegimeVendedor.LucroReal ? "Lucro Real" : "Lucro Presumido")}: troque na Visão geral, se for outro."));
            }
            return doPlano ?? peloPis ?? RegimeVendedor.LucroPresumido;
        }

        private static string Dizer(RegimeVendedor regime) => regime == RegimeVendedor.LucroReal ? "Lucro Real" : "Lucro Presumido";

        /// <summary>Quanto da receita bruta fica depois das devoluções.</summary>
        private decimal Liquido => Bruta <= 0 ? 0 : Vendas / Bruta;

        /// <summary>Um tamanho comum de quem vende para lojas, no meio da tabela do anexo I.</summary>
        private static DadosDoSimples SimplesComum => new(AnexoSimples.I, 600_000, 50_000);

        private decimal IcmsDasVendas => Detalhe.IcmsDasVendas is { } lido ? Math.Clamp(decimal.Round(lido, 2), 0, 40)
            : PelaEcd > 0 ? Aliquota(IcmsDaVenda, PelaEcd * VendaSemSt) : _icmsDoEstado;

        private decimal IcmsDasCompras(IReadOnlyDictionary<string, decimal> r) => Detalhe.IcmsDasCompras is { } lido ? Math.Clamp(decimal.Round(lido, 2), 0, 40) : IcmsRecuperado > 0 ? Aliquota(IcmsRecuperado, Compras(r)) : _icmsDoEstado;

        private static decimal Aliquota(decimal imposto, decimal valor) => valor <= 0 ? 0 : Math.Clamp(decimal.Round(imposto / valor * Tudo, 2), 0, 40);

        /// <summary>Prazo = saldo no fim ÷ movimento do ano × 365.</summary>
        private int Dias(Papel papel, decimal porMes) =>
            porMes <= 0 ? 0 : (int)Math.Clamp(decimal.Round(Math.Abs(De(papel).Sum(c => c.SaldoFinal)) / (porMes * 12) * DiasDoAno), 0, 3650);

        private Operacao DaCompra(TipoDeCompra tipo) => tipo switch
        {
            // Loja e escritório não tomam o ICMS da luz nem o do que usam. PIS e Cofins da luz, no Lucro Real, tomam.
            TipoDeCompra.Energia => Mercadoria(_icmsDoEstado) with { Produto = NcmDeEnergia, Creditos = new(false, true, null) },
            TipoDeCompra.Material => Mercadoria(_icmsDoEstado) with { Creditos = new(false, null, null) },
            TipoDeCompra.Telefone => Servico(0) with { Vendedor = RegimeVendedor.LucroReal, SemIss = ServicoSemIss.Icms, Produto = NbsDeInternet, Hoje = new() { Icms = _icmsDoEstado, PisCofins = PisCofinsHoje.Cumulativo } },
            TipoDeCompra.Frete => Servico(0) with { Vendedor = RegimeVendedor.LucroReal, SemIss = ServicoSemIss.Icms, Produto = NbsDeFrete, Hoje = new() { Icms = IcmsDoFrete } },
            TipoDeCompra.Agua => Servico(0) with { Vendedor = RegimeVendedor.LucroReal, SemIss = ServicoSemIss.Nenhum },
            TipoDeCompra.Aluguel => DeAluguel(),
            _ => Servico(IssComum),
        };

        private Operacao Mercadoria(decimal icms) => new()
        {
            Tipo = TipoOperacao.Mercadoria,
            Valor = 0,
            Vendedor = RegimeVendedor.LucroReal,
            Comprador = TipoComprador.ConsumidorFinal,
            Origem = Uf,
            Destino = Uf,
            Hoje = new() { Icms = icms },
        };

        private Operacao Servico(decimal iss) => Mercadoria(0) with { Tipo = TipoOperacao.Servico, Vendedor = RegimeVendedor.LucroPresumido, Hoje = new() { Iss = iss } };

        private Operacao DeAluguel() => Servico(0) with { SemIss = ServicoSemIss.Nenhum, Produto = NbsDeAluguel, Classificacao = Aluguel };

        private IEnumerable<ContaDaEcd> De(params Papel[] papeis) => _contas.Where(c => papeis.Contains(c.Papel.Papel)).Select(c => c.Conta);

        private decimal Debito(params Papel[] papeis) => PorMes(De(papeis).Sum(c => c.Resultado));

        private decimal Credito(params Papel[] papeis) => Math.Max(0, -Debito(papeis));

        private decimal PorMes(decimal doPeriodo) => doPeriodo / _ecd.Meses;

        private static decimal Centavos(decimal valor) => decimal.Round(valor, 2, MidpointRounding.ToEven);

        private static string Onde(ContaDaEcd c) => $"ECD, conta {c.Codigo}";

        private string Onde(Papel papel) => De(papel).ToList() is var contas && contas.Count == 1 ? Onde(contas[0]) : contas.Count == 0 ? "ECD" : $"ECD, {contas.Count} contas";
    }
}
