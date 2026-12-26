using System.Globalization;
using System.Text;

namespace Simulador.Testes.Sped;

/// <summary>Um produto inventado, com a venda e a compra do mês.</summary>
internal sealed record ProdutoInventado(string Codigo, string Ncm, string Nome, decimal Venda, decimal Compra, int Fornecedor);

/// <summary>Escreve um mês das duas EFD da mesma empresa inventada da ECD. Nenhum número, nome ou CNPJ é de empresa de verdade.</summary>
internal sealed record GeradorDeEfd
{
    public static GeradorDeEfd Exemplo => new();

    public string Nome { get; init; } = "Empresa de exemplo";
    public string Cnpj { get; init; } = "11222333000181";
    public string Uf { get; init; } = "SP";
    public DateOnly Inicio { get; init; } = new(2026, 11, 1);
    public string Finalidade { get; init; } = "0";
    public string Regime { get; init; } = "2";

    /// <summary>1 consolidado por produto, 2 nota por nota.</summary>
    public string Escrita { get; init; } = "1";

    /// <summary>Só o total, como faz parte do Presumido.</summary>
    public bool SoTotal { get; init; }
    public decimal Vezes { get; init; } = 1;
    public DateOnly? Inventario { get; init; }
    public IReadOnlyList<ProdutoInventado> Produtos { get; init; } = DaLoja;

    /// <summary>Linhas a mais, antes do fim do arquivo.</summary>
    public string Mais { get; init; } = "";

    private const decimal Icms = 18, IcmsDoSimples = 2.41m;
    private const int FornecedorDoSimples = 7;

    public static IReadOnlyList<ProdutoInventado> DaLoja { get; } =
    [
        new("P01", "39241000", "Potes e pratos de plástico", 18_000, 10_500, 1),
        new("P02", "76151000", "Panelas de alumínio", 15_000, 9_200, 2),
        new("P03", "73239300", "Travessas de inox", 12_000, 7_100, 2),
        new("P04", "70133700", "Copos de vidro", 10_500, 6_300, 3),
        new("P05", "69120000", "Pratos e canecas de cerâmica", 9_500, 5_800, 3),
        new("P06", "82119100", "Facas de mesa", 7_000, 4_200, 4),
        new("P07", "82152000", "Jogos de talheres", 6_500, 3_900, 4),
        new("P08", "44199000", "Tábuas e utensílios de madeira", 5_500, 3_300, 5),
        new("P09", "96039000", "Vassouras e escovas", 5_000, 3_000, 5),
        new("P10", "63026000", "Toalhas de cozinha", 4_500, 2_800, 7),
        new("P11", "85167100", "Cafeteiras", 3_500, 2_100, 6),
        new("P12", "46021900", "Cestos trançados", 3_000, 1_800, 7),
    ];

    private static readonly string[] Fornecedores =
        ["Plásticos Exemplo", "Metais Exemplo", "Vidros e Louças Exemplo", "Cutelaria Exemplo", "Madeiras Exemplo", "Elétricos Exemplo", "Ateliê Exemplo"];

    private DateOnly Fim => Inicio.AddMonths(1).AddDays(-1);

    public string Contribuicoes()
    {
        List<string> linhas = [];
        void L(params string[] campos) => linhas.Add($"|{string.Join('|', campos)}|");
        L("0000", "006", Finalidade, "", "", Dia(Inicio), Dia(Fim), Nome, Cnpj, Uf, "3550308", "", "00", "2");
        L("0001", "0");
        L("0110", Regime, Regime == "2" ? "" : "1", Regime == "2" ? "" : "1", Regime == "2" ? (SoTotal ? "2" : "9") : "");
        Cadastro(L);
        L("C001", "0");
        L("C010", Cnpj, Escrita);
        var total = Produtos.Sum(p => p.Venda) * Vezes;
        if (SoTotal)
        {
            L("F550", Valor(total), "01", "0,00", Valor(Base(total)), "0,6500", Valor(Base(total) * 0.0065m), "01", "0,00", Valor(Base(total)), "3,0000", Valor(Base(total) * 0.03m), "", "", "", "");
        }
        else
        {
            foreach (var p in Produtos)
            {
                var venda = p.Venda * Vezes;
                if (Escrita == "1")
                {
                    L("C180", "55", Dia(Inicio), Dia(Fim), p.Codigo, p.Ncm, "", Valor(venda));
                    L("C181", "01", "5102", Valor(venda), "0,00", Valor(Base(venda)), "0,6500", "", "", Valor(Base(venda) * 0.0065m), "");
                    L("C185", "01", "5102", Valor(venda), "0,00", Valor(Base(venda)), "3,0000", "", "", Valor(Base(venda) * 0.03m), "");
                }
                else
                {
                    Nota(L, "1", "0", "C1", venda);
                    L("C170", "1", p.Codigo, "", "1,00000", "UN", Valor(venda), "0,00", "0", "000", "5102", "", Valor(venda), "18,00", Valor(venda * Icms / 100), "0,00", "0,00", "0,00", "", "", "", "0,00", "0,00", "0,00",
                        "01", Valor(Base(venda)), "0,6500", "", "", Valor(Base(venda) * 0.0065m), "01", Valor(Base(venda)), "3,0000", "", "", Valor(Base(venda) * 0.03m), "");
                }
            }
        }
        foreach (var (registro, aliquota) in new[] { ("M200", 0.0065m), ("M600", 0.03m) })
        {
            var devido = Valor(Base(total) * aliquota);
            L(registro, "0,00", "0,00", "0,00", "0,00", "0,00", "0,00", "0,00", devido, "0,00", "0,00", devido, devido);
        }
        return Fechar(linhas);
    }

    public string IcmsIpi()
    {
        List<string> linhas = [];
        void L(params string[] campos) => linhas.Add($"|{string.Join('|', campos)}|");
        L("0000", "020", Finalidade, Dia(Inicio), Dia(Fim), Nome, Cnpj, "", Uf, "111111111111", "3550308", "", "", "A", "1");
        L("0001", "0");
        for (var i = 1; i <= Fornecedores.Length; i++)
        {
            L("0150", $"F{i}", Fornecedores[i - 1], "1058", $"0{i}222333000100", "", "", "3550308", "", "Rua de exemplo", "1", "", "Centro");
        }
        Cadastro(L);
        L("C001", "0");
        decimal credito = 0;
        foreach (var nota in Produtos.GroupBy(p => p.Fornecedor))
        {
            var aliquota = nota.Key == FornecedorDoSimples ? IcmsDoSimples : Icms;
            var total = nota.Sum(p => p.Compra) * Vezes;
            Nota(L, "0", "1", $"F{nota.Key}", total);
            foreach (var (p, i) in nota.Select((p, i) => (p, i)))
            {
                L("C170", $"{i + 1}", p.Codigo, "", "1,00000", "UN", Valor(p.Compra * Vezes), "0,00", "0", "000", "1102", "", Valor(p.Compra * Vezes), Valor(aliquota), Valor(p.Compra * Vezes * aliquota / 100),
                    "0,00", "0,00", "0,00", "", "", "", "0,00", "0,00", "0,00", "", "", "", "", "", "", "", "", "", "", "", "", "");
            }
            L("C190", "000", "1102", Valor(aliquota), Valor(total), Valor(total), Valor(total * aliquota / 100), "0,00", "0,00", "0,00", "0,00", "");
            credito += total * aliquota / 100;
        }
        var vendido = Produtos.Sum(p => p.Venda) * Vezes;
        Nota(L, "1", "0", "", vendido);
        L("C190", "000", "5102", "18,00", Valor(vendido), Valor(vendido), Valor(vendido * Icms / 100), "0,00", "0,00", "0,00", "0,00", "");
        L("C500", "0", "1", "F6", "06", "00", "1", "", "01", "1", Dia(Fim), Dia(Fim), Valor(2_000 * Vezes), "0,00", Valor(2_000 * Vezes), "0,00", "0,00", "0,00", "0,00", "0,00", "0,00", "0,00", "", "0,00", "0,00", "1", "01");
        L("E100", Dia(Inicio), Dia(Fim));
        L("E110", Valor(vendido * Icms / 100), "0,00", "0,00", "0,00", Valor(credito), "0,00", "0,00", "0,00", "0,00", Valor(vendido * Icms / 100 - credito), "0,00", Valor(vendido * Icms / 100 - credito), "0,00", "0,00");
        if (Inventario is { } dia)
        {
            L("H005", Dia(dia), Valor(Produtos.Sum(p => p.Compra) * 2), "01");
            foreach (var p in Produtos)
            {
                L("H010", p.Codigo, "UN", "2,000", Valor(p.Compra), Valor(p.Compra * 2), "0", "", "", "");
            }
        }
        return Fechar(linhas);
    }

    public static MemoryStream Arquivo(string texto) => new(Encoding.Latin1.GetBytes(texto));

    private void Cadastro(Action<string[]> l)
    {
        foreach (var p in Produtos)
        {
            l(["0200", p.Codigo, p.Nome, "", "", "UN", "00", p.Ncm, "", "", "", "18,00"]);
        }
    }

    /// <summary>A nota, com o CFOP e os valores nos registros abaixo dela.</summary>
    private void Nota(Action<string[]> l, string sai, string emitente, string participante, decimal valor) =>
        l(["C100", sai, emitente, participante, "55", "00", "1", "1", "", Dia(Inicio), Dia(Inicio), Valor(valor), "0", "0,00", "0,00", Valor(valor), "9", "0,00", "0,00", "0,00", "0,00", "0,00", "0,00", "0,00", "0,00", "0,00", "0,00", "0,00", "0,00"]);

    private string Fechar(List<string> linhas)
    {
        if (Mais.Length > 0)
        {
            linhas.Add(Mais);
        }
        linhas.Add($"|9999|{linhas.Count + 1}|");
        return string.Join("\r\n", linhas) + "\r\n";
    }

    /// <summary>PIS e Cofins sem o ICMS da venda.</summary>
    private static decimal Base(decimal venda) => venda * (1 - Icms / 100);

    private static string Dia(DateOnly dia) => dia.ToString("ddMMyyyy", CultureInfo.InvariantCulture);

    private static string Valor(decimal valor) => decimal.Round(valor, 2).ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');
}
