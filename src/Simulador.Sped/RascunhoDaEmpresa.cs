using System.Globalization;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.Sped;

/// <summary>Monta um mês médio da empresa com o que a ECD tem. Sem resposta, vale o lado prudente: sem crédito.</summary>
public static class RascunhoDaEmpresa
{
    public const string ServicosDeEmpresa = "servicos", DoSimples = "simples", ParaEmpresas = "empresas", Material = "material", Crescimento = "crescimento";

    /// <summary>A resposta de uma conta sem área: 100 dá crédito, 0 não dá.</summary>
    public const string DaConta = "conta:";

    private const string DaDespesa = "ecd:d:";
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

    public static Rascunho Montar(Ecd ecd, IReadOnlyDictionary<string, decimal> respostas, Hipoteses h, TabelasEmbutidas t, ClassificadorDeContas classificador)
    {
        var leitura = new Leitura(ecd, classificador, t);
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
        void Por(string id, decimal exemplo, string texto, string porQue, Func<MesDaEmpresa, decimal> medida)
        {
            var efeito = medida(Mes(id, exemplo)) - medida(Mes(id, null));
            if (efeito != 0)
            {
                perguntas.Add(new(id, texto, porQue, Math.Abs(efeito), exemplo));
            }
        }
        if (l.Servicos > 0)
        {
            Por(ServicosDeEmpresa, Tudo, $"Dos {FormatoBr.Reais(l.Servicos)} de serviços por mês, quanto é de empresa?",
                "A conta da ECD junta empresa e pessoa física. Só o serviço de empresa dá crédito.", m => m.Sobra);
        }
        if (l.CustoDeProducao > 0)
        {
            Por(Material, Tudo, $"Do custo de {FormatoBr.Reais(l.CustoDeProducao)} por mês, quanto é compra de material?",
                "Esse custo tem salário no meio, e salário não dá crédito.", m => m.Sobra);
        }
        if (l.Compras(respostas) > 0)
        {
            Por(DoSimples, 10, "Quanto das compras vem de fornecedor do Simples?", "A ECD não diz o regime de quem vende. O crédito que o Simples passa é bem menor.", m => m.Sobra);
        }
        if (l.Vendas > 0)
        {
            Por(ParaEmpresas, Tudo, "Quanto você vende para empresas?", "Não muda o seu imposto. Mostra o crédito que o cliente ganha.", m => m.Valor("clientes.credito"));
            Por(Crescimento, 10, $"Os números são de {l.Ano}. Quanto as vendas cresceram de lá para cá?", "As compras andam junto. As despesas ficam como estavam.", m => m.Sobra);
        }
        // O crédito do cliente não é dinheiro da empresa: vem depois do que é.
        return [.. perguntas.OrderBy(p => p.Id == ParaEmpresas).ThenByDescending(p => p.EfeitoEmReais).Take(MaximoDePerguntas)];
    }

    /// <summary>Sem o crescimento, que é de outro ano que não o do arquivo.</summary>
    private static List<Conferencia> Conferir(Leitura l, IReadOnlyDictionary<string, decimal> respostas, Hipoteses h, ITabelas t)
    {
        if (l.Vendas <= 0)
        {
            return [];
        }
        var hoje = CalculoDaEmpresa.Calcular(l.Empresa(respostas.Where(r => r.Key != Crescimento).ToDictionary()), h, t).Hoje;
        decimal ARecolher(Imposto i) => hoje.Impostos.TryGetValue(i, out var x) ? x.Debito - x.Credito : 0;
        const string Causas = "As causas mais comuns são substituição tributária, produtos com alíquotas diferentes e crédito que a empresa não tomou.";
        List<Conferencia> conferencias = [];
        void Por(string nome, decimal naConta, decimal noArquivo, string seNao)
        {
            if (naConta != 0 || noArquivo != 0)
            {
                conferencias.Add(new(nome, naConta, noArquivo, seNao));
            }
        }
        Por("ICMS a recolher", ARecolher(Imposto.Icms), l.IcmsDaVenda - l.IcmsRecuperado, Causas);
        Por("PIS e Cofins a recolher", ARecolher(Imposto.PisCofins), l.PisCofinsDaVenda - l.PisCofinsRecuperado, "Produto com alíquota zero ou de tributação concentrada muda este número.");
        Por("ISS a recolher", ARecolher(Imposto.Iss), l.IssDaVenda, "Serviço para outra cidade pode ter outra alíquota.");
        Por("Resultado antes de IRPJ e CSLL", hoje.Valor("antesDoIrpj") is var r && r != 0 ? r : hoje.Sobra, l.AntesDoIrpj, "Receita ou custo que ficou fora da conta explica a diferença.");
        return conferencias;
    }

    /// <summary>As contas somadas por papel, em média de um mês.</summary>
    private sealed class Leitura
    {
        private readonly Ecd _ecd;
        private readonly TabelasEmbutidas _t;
        private readonly List<(ContaDaEcd Conta, PapelDaConta Papel)> _contas;
        private readonly decimal _icmsDoEstado;

        public Leitura(Ecd ecd, ClassificadorDeContas classificador, TabelasEmbutidas t)
        {
            (_ecd, _t) = (ecd, t);
            _contas = [.. ecd.Contas.Select(c => (c, classificador.Classificar(c)))];
            Uf = t.Estados.Contains(ecd.Uf) ? ecd.Uf : t.Estados[0];
            _icmsDoEstado = t.IcmsInterno(Uf).Valor;
            Avisos = [.. ecd.Avisos];
            Bruta = Credito(Papel.VendaDeProduto, Papel.VendaDeMercadoria, Papel.VendaDeServico, Papel.VendaDeAluguel);
            Vendas = Math.Max(0, Bruta - Math.Max(0, Debito(Papel.Devolucao)));
            Regime = DizerRegime();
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
        public int Ano => _ecd.Fim.Year;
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
            return custo <= 0 ? 0 : Math.Max(0, Centavos(custo + PorMes(Estoque - EstoqueAntes) + IcmsRecuperado + PisCofinsRecuperado));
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
                AnoDosDados = Ano,
                Estoque = Centavos(Estoque),
                DiasParaReceber = Dias(Papel.Clientes, Bruta),
                DiasParaPagar = Dias(Papel.Fornecedores, Compras(r)),
                OutrasDespesas = Math.Max(0, Outras(r)),
                Grupos = [.. DasVendas(r, cresceu), .. DasCompras(r, cresceu), .. DasDespesas(r)],
            };
        }

        /// <summary>O que não dá crédito, mais o que ninguém respondeu, menos as outras receitas. IRPJ e CSLL ficam de fora.</summary>
        private decimal Outras(IReadOnlyDictionary<string, decimal> r) => Centavos(
            Debito(Papel.Pessoal, Papel.Fora)
            + CustoDeProducao * (Tudo - r.GetValueOrDefault(Material)) / Tudo
            + _contas.Where(c => c.Papel.Papel == Papel.Pergunta && !DaCredito(c.Conta, r)).Sum(c => PorMes(c.Conta.Resultado)));

        private static bool DaCredito(ContaDaEcd c, IReadOnlyDictionary<string, decimal> r) => r.GetValueOrDefault(DaConta + c.Codigo) > 0;

        private IEnumerable<Grupo> DasVendas(IReadOnlyDictionary<string, decimal> r, decimal cresceu)
        {
            var paraEmpresas = r.GetValueOrDefault(ParaEmpresas);
            var mercadorias = Credito(Papel.VendaDeProduto, Papel.VendaDeMercadoria) * Liquido;
            var servicos = Credito(Papel.VendaDeServico) * Liquido;
            var icms = Aliquota(IcmsDaVenda, mercadorias);
            var iss = Aliquota(IssDaVenda, servicos);
            foreach (var (papel, id, nome, modelo) in new (Papel, string, string, Operacao)[]
            {
                (Papel.VendaDeMercadoria, "mercadorias", "Revenda de mercadorias", Mercadoria(icms)),
                (Papel.VendaDeProduto, "produtos", "Produtos de fabricação própria", Mercadoria(icms) with { Papel = PapelDoVendedor.Fabrica }),
                (Papel.VendaDeServico, "servicos", "Serviços prestados", Servico(iss)),
                (Papel.VendaDeAluguel, "alugueis", "Aluguéis recebidos", DeAluguel()),
            })
            {
                var valor = Credito(papel) * Liquido * cresceu;
                var deEmpresas = Centavos(valor * paraEmpresas / Tudo);
                Grupo Um(string sufixo, string complemento, decimal quanto, TipoComprador comprador) => new($"ecd:v:{id}{sufixo}", nome + complemento, Area.Vendas,
                    modelo with { Valor = quanto, Comprador = comprador, CompradorRevende = comprador != TipoComprador.ConsumidorFinal })
                { Origem = OrigemDoDado.Lido, DeOnde = Onde(papel) };
                if (Centavos(valor) - deEmpresas > 0)
                {
                    yield return Um("", "", Centavos(valor) - deEmpresas, TipoComprador.ConsumidorFinal);
                }
                if (deEmpresas > 0)
                {
                    yield return Um(":e", ", para empresas", deEmpresas, TipoComprador.LucroReal);
                }
            }
        }

        private IEnumerable<Grupo> DasCompras(IReadOnlyDictionary<string, decimal> r, decimal cresceu)
        {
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
                    modelo with { Valor = doSimples, Vendedor = RegimeVendedor.SimplesNacional, Simples = new(AnexoSimples.I, 600_000, 50_000) })
                { Origem = OrigemDoDado.Deduzido, DeOnde = "ECD, custo e estoque" };
            }
        }

        private IEnumerable<Grupo> DasDespesas(IReadOnlyDictionary<string, decimal> r)
        {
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
            if (IcmsDaVenda > 0)
            {
                Por("icmsDaVenda", GrupoDeItens.Vendas, "ICMS médio das vendas", $"{FormatoBr.Aliquota(Aliquota(IcmsDaVenda, Credito(Papel.VendaDeProduto, Papel.VendaDeMercadoria) * Liquido))}%", Como.Deduzido, "ICMS sobre vendas ÷ vendas");
            }
            if (Compras(r) > 0)
            {
                Por("icmsDasCompras", GrupoDeItens.Compras, "ICMS médio das compras", $"{FormatoBr.Aliquota(IcmsDasCompras(r))}%", Como.Deduzido,
                    IcmsRecuperado > 0 ? "ICMS a recuperar ÷ compras" : "Padrão do estado: a ECD não tem ICMS a recuperar");
            }
            Por("estoque", GrupoDeItens.EstoqueEPrazos, "Estoque no fim do período", FormatoBr.Numero(e.Estoque), Como.Lido, Onde(Papel.Estoque));
            Por("receber", GrupoDeItens.EstoqueEPrazos, "Prazo para receber", $"{e.DiasParaReceber} dias", Como.Deduzido, "Clientes ÷ vendas do ano");
            Por("pagar", GrupoDeItens.EstoqueEPrazos, "Prazo para pagar", $"{e.DiasParaPagar} dias", Como.Deduzido, "Fornecedores ÷ compras do ano");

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

        /// <summary>Quanto da receita bruta fica depois das devoluções.</summary>
        private decimal Liquido => Bruta <= 0 ? 0 : Vendas / Bruta;

        private decimal IcmsDasCompras(IReadOnlyDictionary<string, decimal> r) => IcmsRecuperado > 0 ? Aliquota(IcmsRecuperado, Compras(r)) : _icmsDoEstado;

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
