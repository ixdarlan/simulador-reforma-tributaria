using System.Text.Json;
using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Testes;

/// <summary>Com lista grande, o programa guarda a conta de cada grupo. O resultado tem de ser o da conta inteira.</summary>
public sealed class ContaGuardadaTestes
{
    private static readonly Hipoteses H = new();

    private static Grupo[] Lista(int quantos) =>
        [.. Enumerable.Range(1, quantos).Select(i => i % 2 == 0 ? Loja.Venda(1_000 + i, $"v{i}") : Loja.Mercadoria(500 + i, $"c{i}"))];

    private static Grupo ComValor(Grupo g, decimal valor) => g with { Operacao = g.Operacao with { Valor = valor } };

    // Objetos novos: nada do que foi guardado serve para eles.
    private static DadosDaEmpresa Copia(DadosDaEmpresa e) => e with { Grupos = [.. e.Grupos.Select(g => g with { })] };

    private static string Escrito(ResultadoDaEmpresa r) => JsonSerializer.Serialize(r);

    [Fact]
    public void Mudar_um_valor_so_refaz_a_conta_daquele_grupo()
    {
        var tabelas = new Contadas();
        var antes = Loja.Presumido with { Grupos = Lista(60) };
        CalculoDaEmpresa.Calcular(antes, H, tabelas);
        var mudado = ComValor(antes.Grupos[1], 9_999);

        tabelas.Contas = 0;
        CalculoDaEmpresa.Calcular(antes with { Grupos = [.. antes.Grupos.Select((g, i) => i == 1 ? mudado : g)] }, H, tabelas);

        var deUm = new Contadas();
        CalculoDaEmpresa.Calcular(antes with { Grupos = [mudado with { }] }, H, deUm);
        Assert.Equal(deUm.Contas, tabelas.Contas);
    }

    private static Grupo Perfume { get; } = new("perfume", "Perfume", Area.Vendas, Casos.Mercadoria() with { Produto = "33030010" });

    private static Grupo Refrigerante { get; } = new("refri", "Refrigerante", Area.Compras,
        Casos.Mercadoria() with { Produto = "22021000", Papel = PapelDoVendedor.Fabrica, CompradorRevende = true });

    private static PapelNoMonofasico[] Papeis(PapelDoVendedor perfume = PapelDoVendedor.Revende, TipoDeRevenda bebidas = TipoDeRevenda.Atacado) =>
    [
        new("perfumaria", perfume, perfume == PapelDoVendedor.Revende ? TipoDeRevenda.Varejo : null),
        new("bebidasFrias", PapelDoVendedor.Revende, bebidas),
    ];

    [Fact]
    public void Sem_mudanca_o_aviso_da_EFD_nao_refaz_a_conta()
    {
        var daEfd = Casos.Mercadoria() with { Produto = "48181000", Hoje = new() { Icms = 18, PisCofins = PisCofinsHoje.Zero, RegraDoPisCofins = "declarado" } };
        int DaSegundaVez(int quantos)
        {
            var tabelas = new Contadas();
            var empresa = Loja.Presumido with { Grupos = [.. Enumerable.Range(1, quantos).Select(i => new Grupo($"p{i}", $"Item {i}", Area.Vendas, daEfd))] };
            CalculoDaEmpresa.Calcular(empresa, H, tabelas);
            tabelas.Normas = 0;
            CalculoDaEmpresa.Calcular(empresa, H, tabelas);
            return tabelas.Normas;
        }

        // O que se cita de novo é o do fechamento do mês, que não cresce com a lista.
        Assert.Equal(DaSegundaVez(1), DaSegundaVez(50));
    }

    public static TheoryData<string> Mudancas => ["valor", "nome", "regime", "repasse", "preco", "cenario", "porFora", "semGrupo", "papelNaVenda", "atividadeNaCompra"];

    [Theory]
    [MemberData(nameof(Mudancas))]
    public void Depois_de_uma_mudanca_o_resultado_e_o_da_conta_inteira(string mudanca)
    {
        var tabelas = new Contadas();
        var antes = (mudanca == "porFora" ? Loja.NoSimples : Loja.Presumido) with { Grupos = [.. Lista(300), Perfume, Refrigerante], PapeisNosMonofasicos = Papeis() };
        var h = H;
        CalculoDaEmpresa.Calcular(antes, h, tabelas);

        var (depois, depoisH) = mudanca switch
        {
            "valor" => (antes with { Grupos = [ComValor(antes.Grupos[0], 123_456), .. antes.Grupos.Skip(1)] }, h),
            "nome" => (antes with { Grupos = [antes.Grupos[0] with { Nome = "Outro nome" }, .. antes.Grupos.Skip(1)] }, h),
            "regime" => (antes with { Regime = RegimeVendedor.LucroReal }, h),
            "repasse" => (antes with { RepasseDosFornecedores = 40 }, h),
            "preco" => (antes, h with { Preco = HipoteseDePreco.SegurarPreco }),
            "cenario" => (antes, h with { Cenario = "teto" }),
            "porFora" => (antes with { PorForaDoDas = true }, h),
            "papelNaVenda" => (antes with { PapeisNosMonofasicos = Papeis(perfume: PapelDoVendedor.Fabrica) }, h),
            "atividadeNaCompra" => (antes with { PapeisNosMonofasicos = Papeis(bebidas: TipoDeRevenda.Varejo) }, h),
            _ => (antes with { Grupos = [.. antes.Grupos.Skip(1)] }, h),
        };

        Assert.Equal(Escrito(CalculoDaEmpresa.Calcular(Copia(depois), depoisH, new Contadas())), Escrito(CalculoDaEmpresa.Calcular(depois, depoisH, tabelas)));
        // E a volta: o que foi guardado antes continua valendo para a empresa de antes.
        Assert.Equal(Escrito(CalculoDaEmpresa.Calcular(Copia(antes), h, new Contadas())), Escrito(CalculoDaEmpresa.Calcular(antes, h, tabelas)));
    }

    [Fact]
    public void Na_conta_do_mes_ficam_os_onze_maiores_na_ordem_e_o_resto_junto()
    {
        // Os dois de 500 empatam: vale a ordem da lista.
        decimal[] valores = [100, 500, 0.5m, 500, 900, 300, 200, 700, 400, 600, 800, 50, 40, 30, 20];
        var empresa = Loja.Presumido with { Grupos = [.. valores.Select((v, i) => Loja.Venda(v, $"v{i}") with { Nome = $"P{i}" })] };

        var linha = CalculoDaEmpresa.Calcular(empresa, H, Casos.Tabelas).Hoje.Memoria.Single(l => l.Id == "vendas");

        Assert.Equal(["P4", "P10", "P7", "P9", "P1", "P3", "P8", "P5", "P6", "P0", "P11", "outros 4"], linha.Operandos.Select(o => o.Nome));
        Assert.Equal(90.5m, linha.Operandos[^1].Valor);
        Assert.Equal(valores.Sum(), linha.Valor);
    }

    /// <summary>A abertura de arquivo trata o erro pelo tipo: a conta dividida entre os processadores não pode embrulhá-lo.</summary>
    [Fact]
    public void Erro_em_lista_grande_chega_com_o_mesmo_tipo()
    {
        // Cenário que não existe só aparece no meio da conta, já dividida.
        var empresa = Loja.Presumido with { Grupos = Lista(600) };

        Assert.Throws<KeyNotFoundException>(() => CalculoDaEmpresa.Calcular(empresa, H with { Cenario = "sumiu" }, new Contadas()));
    }

    /// <summary>As tabelas de verdade, contando quantas vezes uma conta pede as alíquotas.</summary>
    private sealed class Contadas : ITabelas
    {
        private static ITabelas T => Casos.Tabelas;

        private int _contas;

        public int Contas { get => _contas; set => _contas = value; }

        private int _normas;

        /// <summary>Quantas vezes uma conta citou uma norma.</summary>
        public int Normas { get => _normas; set => _normas = value; }

        public AliquotasDoPeriodo Aliquotas(Periodo p, Hipoteses h)
        {
            Interlocked.Increment(ref _contas);
            return T.Aliquotas(p, h);
        }

        public string Versao => T.Versao;
        public IReadOnlyList<Vencimento> Vencimentos => T.Vencimentos;
        public IReadOnlyList<Periodo> Periodos(DateOnly inicio) => T.Periodos(inicio);
        public Parametro<decimal> Encargo(string nome, DateOnly dia) => T.Encargo(nome, dia);
        public Parametro<decimal> RedutorDoGoverno(Periodo p) => T.RedutorDoGoverno(p);
        public Classificacao Classificacao(string codigo) => T.Classificacao(codigo);
        public IReadOnlyList<Classificacao> ClassificacoesDoProduto(string codigo) => T.ClassificacoesDoProduto(codigo);
        public ProdutoDoSeletivo? Seletivo(string? ncm, string? categoria, Periodo p) => T.Seletivo(ncm, categoria, p);
        public DuvidaDoProduto? DuvidaDoProduto(string? ncm) => T.DuvidaDoProduto(ncm);
        public RegraDoServico? RegraDoServico(string? nbs) => T.RegraDoServico(nbs);
        public (decimal Icms, decimal Fcp) IcmsDoServico(string? nbs, string origem, string destino) => T.IcmsDoServico(nbs, origem, destino);
        public Parametro<decimal> IcmsInterno(string uf) => T.IcmsInterno(uf);
        public Parametro<decimal> Fcp(string uf) => T.Fcp(uf);
        public decimal IcmsInterestadual(string origem, string destino, bool importado) => T.IcmsInterestadual(origem, destino, importado);
        public Parametro<decimal> Pis(RegimeVendedor regime, PisCofinsHoje modo) => T.Pis(regime, modo);
        public Parametro<decimal> Cofins(RegimeVendedor regime, PisCofinsHoje modo) => T.Cofins(regime, modo);
        public TabelaDoSimples Simples(AnexoSimples anexo, Periodo p) => T.Simples(anexo, p);
        public Fonte Norma(string id)
        {
            Interlocked.Increment(ref _normas);
            return T.Norma(id);
        }
        public RegraDoPisCofins? RegraDoPisCofins(string? ncm) => T.RegraDoPisCofins(ncm);
        public RegraDoPisCofins? RegraDoPisCofinsPorId(string id) => T.RegraDoPisCofinsPorId(id);
        public (Parametro<decimal> Pis, Parametro<decimal> Cofins) PisCofinsMonofasico(string tipo, bool menor) => T.PisCofinsMonofasico(tipo, menor);
        public (Parametro<decimal> Pis, Parametro<decimal> Cofins) PisCofinsDaBebidaDoSimples() => T.PisCofinsDaBebidaDoSimples();
    }
}
