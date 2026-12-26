using System.Globalization;
using System.Text;

namespace Simulador.Testes.Sped;

/// <summary>Uma conta inventada, com os valores do ano.</summary>
internal sealed record ContaInventada(string Codigo, string Nome, string Natureza, string? Referencial, decimal Inicio, decimal Debitos, decimal Creditos)
{
    public bool DeResultado => Natureza == "04";
    public decimal Fim => Inicio + Debitos - Creditos;
}

/// <summary>
/// Escreve uma ECD inventada, no leiaute 9. Nenhum número, nome ou CNPJ é de empresa de verdade.
/// Débito é positivo, e crédito, negativo.
/// </summary>
internal sealed record GeradorDeEcd
{
    public static GeradorDeEcd Exemplo => new();

    public string Nome { get; init; } = "Empresa de exemplo";
    public string Cnpj { get; init; } = "11222333000181";
    public string Uf { get; init; } = "SP";
    public DateOnly Inicio { get; init; } = new(2025, 1, 1);
    public int Meses { get; init; } = 12;
    public string Plano { get; init; } = "2";
    public string Substituta { get; init; } = "0";
    public string Tipo { get; init; } = "0";
    public string OutraMoeda { get; init; } = "N";
    public string Consolidada { get; init; } = "N";
    public string MudouPlano { get; init; } = "0";
    public string Forma { get; init; } = "G";
    public string Leiaute { get; init; } = "9.00";
    public string Historico { get; init; } = "Vendas do mês";
    public bool ComReferencial { get; init; } = true;
    public bool ComApuracao { get; init; } = true;
    public bool ComFim { get; init; } = true;

    /// <summary>Apura o resultado no meio e no fim, em vez de só no fim.</summary>
    public bool DuasApuracoes { get; init; }
    public IReadOnlyList<ContaInventada> Contas { get; init; } = DaLoja;

    public static IReadOnlyList<ContaInventada> DaLoja { get; } =
    [
        Balanco("1.1.01", "Caixa", "1.01.01.01.01", 5_000, 12_000, 12_000),
        Balanco("1.1.02", "Banco conta movimento", "1.01.01.02.01", 80_000, 1_203_800, 1_194_548),
        Balanco("1.1.03", "Clientes", "1.01.02.02.01", 90_000, 1_200_000, 1_190_000),
        Balanco("1.1.04", "Adiantamentos a fornecedores", "1.01.02.01.01", 0, 0, 0),
        Balanco("1.1.05", "ICMS a recuperar", "1.01.02.03.02", 0, 129_600, 129_600),
        Balanco("1.1.06", "Mercadorias para revenda", "1.01.03.01.01", 120_000, 590_400, 590_400),
        Balanco("1.2.01", "Máquinas e equipamentos", "1.02.03.01.06", 40_000, 0, 0),
        Balanco("1.2.02", "Móveis e utensílios", "1.02.03.01.07", 30_000, 0, 0),
        Balanco("1.2.03", "Veículos", "1.02.03.01.08", 60_000, 0, 0),
        Balanco("1.2.04", "(-) Depreciação acumulada", "1.02.03.01.30", -39_000, 0, 12_000),
        Balanco("2.1.01", "Fornecedores", "2.01.01.03.01", -55_000, 715_000, 720_000, "02"),
        Balanco("2.1.02", "Salários a pagar", "2.01.01.01.01", -12_000, 144_000, 144_000, "02"),
        Balanco("2.1.03", "INSS a recolher", "2.01.01.01.03", -2_400, 28_800, 28_800, "02"),
        Balanco("2.1.04", "FGTS a recolher", "2.01.01.01.04", -720, 8_640, 8_640, "02"),
        Balanco("2.1.05", "ICMS a recolher", "2.01.01.09.03", -7_200, 216_000, 216_000, "02"),
        Balanco("2.1.06", "PIS a recolher", "2.01.01.09.04", -533, 6_396, 6_396, "02"),
        Balanco("2.1.07", "Cofins a recolher", "2.01.01.09.05", -2_460, 29_520, 29_520, "02"),
        Balanco("2.1.08", "IRPJ a recolher", "2.01.01.09.13", -3_667.50m, 14_670, 14_670, "02"),
        Balanco("2.1.09", "CSLL a recolher", "2.01.01.09.14", -3_280.50m, 13_122, 13_122, "02"),
        Balanco("2.1.10", "Empréstimos bancários", "2.01.01.07.02", -50_000, 10_000, 0, "02"),
        Balanco("2.3.01", "Capital social", "2.03.01.01.01", -200_000, 0, 0, "03"),
        Balanco("2.3.02", "Lucros acumulados", "2.03.04.01.01", -48_739, 0, 0, "03"),
        Receita("3.1.01", "Revenda de mercadorias", "3.01.01.01.01.05", 1_200_000),
        Despesa("3.1.02", "(-) ICMS sobre vendas", "3.01.01.01.02.03", 216_000),
        Despesa("3.1.03", "(-) Cofins sobre vendas", "3.01.01.01.02.04", 29_520),
        Despesa("3.1.04", "(-) PIS sobre vendas", "3.01.01.01.02.05", 6_396),
        Despesa("3.2.01", "Custo das mercadorias vendidas", "3.01.01.03.01.02", 590_400),
        Despesa("3.3.01", "Pró-labore", "3.01.01.07.01.01", 36_000),
        Despesa("3.3.02", "Salários", "3.01.01.07.01.02", 108_000),
        Despesa("3.3.03", "Serviços de terceiros", "3.01.01.07.01.04", 60_000),
        Despesa("3.3.04", "Energia elétrica", "3.01.01.07.01.36", 24_000),
        Despesa("3.3.05", "INSS", null, 28_800),
        Despesa("3.3.06", "FGTS", null, 8_640),
        Despesa("3.3.07", "Depreciação", null, 12_000),
        Despesa("3.3.08", "Juros pagos", null, 6_000),
        Receita("3.3.09", "Rendimento de aplicação", null, 1_800),
        Despesa("3.3.10", "Despesas gerais", null, 9_600),
        Despesa("3.3.11", "Materiais diversos", null, 4_800),
        Despesa("3.3.12", "Assinaturas", null, 2_400),
        Despesa("3.3.13", "Cartão corporativo", null, 7_200),
        Despesa("3.3.14", "Viagens", null, 4_800),
        Despesa("3.3.15", "Eventos", null, 1_200),
        Despesa("3.3.16", "Reembolsos", null, 2_400),
        Despesa("3.3.17", "Outras despesas", null, 3_600),
        Despesa("3.4.01", "IRPJ", null, 14_670),
        Despesa("3.4.02", "CSLL", null, 13_122),
    ];

    public static ContaInventada Balanco(string codigo, string nome, string? referencial, decimal inicio, decimal debitos, decimal creditos, string natureza = "01") =>
        new(codigo, nome, natureza, referencial, inicio, debitos, creditos);

    public static ContaInventada Receita(string codigo, string nome, string? referencial, decimal valor) => new(codigo, nome, "04", referencial, 0, 0, valor);

    public static ContaInventada Despesa(string codigo, string nome, string? referencial, decimal valor) => new(codigo, nome, "04", referencial, 0, valor, 0);

    public string Texto()
    {
        List<string> linhas = [];
        void L(params string[] campos) => linhas.Add($"|{string.Join('|', campos)}|");
        var fim = Inicio.AddMonths(Meses).AddDays(-1);
        L("0000", "LECD", Dia(Inicio), Dia(fim), Nome, Cnpj, Uf, "", "3550308", "", "", "0", "1", Substituta, "", "0", Tipo, "", OutraMoeda, Consolidada, "0", MudouPlano, Plano);
        L("I001", "0");
        L("I010", Forma, Leiaute);
        foreach (var c in Contas)
        {
            L("I050", Dia(Inicio), c.Natureza, "A", "4", c.Codigo, c.Codigo[..c.Codigo.LastIndexOf('.')], c.Nome);
            if (c.Referencial is not null && ComReferencial)
            {
                L("I051", "", c.Referencial);
            }
        }
        // O que já foi apurado de cada conta, para o saldo recomeçar do zero.
        var saldos = Contas.ToDictionary(c => c.Codigo, c => c.Inicio);
        List<(DateOnly Dia, ContaInventada Conta, decimal Valor)> apurados = [];
        for (var i = 0; i < Meses; i++)
        {
            var (de, ate) = (Inicio.AddMonths(i), Inicio.AddMonths(i + 1).AddDays(-1));
            L("I150", Dia(de), Dia(ate));
            var apura = ComApuracao && (i == Meses - 1 || (DuasApuracoes && i == Meses / 2 - 1));
            var lucro = 0m;
            foreach (var c in Contas.OrderByDescending(c => c.DeResultado))
            {
                var (antes, debitos, creditos) = (saldos[c.Codigo], DoMes(c.Debitos, i), DoMes(c.Creditos, i));
                var saldo = antes + debitos - creditos;
                if (apura && c.DeResultado)
                {
                    apurados.Add((ate, c, saldo));
                    lucro += saldo;
                    (debitos, creditos, saldo) = (debitos + Math.Max(0, -saldo), creditos + Math.Max(0, saldo), 0);
                }
                else if (apura && c.Nome == "Lucros acumulados")
                {
                    (debitos, creditos, saldo) = (debitos + Math.Max(0, lucro), creditos + Math.Max(0, -lucro), saldo + lucro);
                }
                saldos[c.Codigo] = saldo;
                if (antes != 0 || debitos != 0 || creditos != 0)
                {
                    L("I155", c.Codigo, "", Valor(antes), Sinal(antes), Valor(debitos), Valor(creditos), Valor(saldo), Sinal(saldo));
                }
            }
        }
        L("I200", "1", Dia(fim), "100000,00", "N", "");
        L("I250", "1.1.03", "", "100000,00", "D", "", "", Historico, "");
        L("I250", "3.1.01", "", "100000,00", "C", "", "", Historico, "");
        foreach (var dia in apurados.GroupBy(a => a.Dia))
        {
            L("I350", Dia(dia.Key));
            foreach (var (_, conta, valor) in dia.Where(a => a.Valor != 0))
            {
                L("I355", conta.Codigo, "", Valor(valor), Sinal(valor));
            }
        }
        if (ComFim)
        {
            L("9999", $"{linhas.Count + 1}");
        }
        return string.Join("\r\n", linhas) + "\r\n";
    }

    public byte[] Bytes() => Encoding.Latin1.GetBytes(Texto());

    public MemoryStream Arquivo() => new(Bytes());

    /// <summary>Partes iguais, e o último mês leva os centavos que sobram.</summary>
    private decimal DoMes(decimal doAno, int mes)
    {
        var parte = decimal.Round(doAno / Meses, 2);
        return mes < Meses - 1 ? parte : doAno - parte * (Meses - 1);
    }

    private static string Dia(DateOnly dia) => dia.ToString("ddMMyyyy", CultureInfo.InvariantCulture);

    private static string Valor(decimal valor) => Math.Abs(valor).ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');

    private static string Sinal(decimal valor) => valor < 0 ? "C" : "D";
}
