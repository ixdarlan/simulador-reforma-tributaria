using System.Globalization;
using Simulador.Empresa;

namespace Simulador.Testes;

/// <summary>Uma empresa salva por uma versão anterior continua abrindo, com os mesmos números.</summary>
public class ArquivosAntigosTestes
{
    private static readonly string Salva251 = File.ReadAllText(Path.Combine(Repositorio.Raiz, "testes", "Simulador.Testes", "Antigos", "empresa-2.5.1.json"));

    /// <summary>Período, vendas, compras, a recolher, saldo credor e sobra, como a 2.5.1 calculava com as tabelas congeladas.</summary>
    private static readonly string[] Numeros251 =
    [
        "2026 100000.00 67000.00 10192.99 0 22807.01",
        "2027-01 100000.00 67000.00 10192.99 0 22807.01",
        "2027-03 106466.80 67485.48 11305.73 0 27675.59",
        "2028 106466.80 67485.48 11305.73 0 27675.59",
        "2029 104726.73 66469.33 10513.83 0 27743.57",
        "2030 104250.51 66252.51 10193.52 0 27804.48",
        "2031 103793.87 66046.50 9881.71 0 27865.66",
        "2032 103355.66 65850.69 9577.85 0 27927.12",
        "2033 101057.85 64856.49 7899.13 0 28302.23",
    ];

    private static IEnumerable<string> Numeros(EmpresaSalva salva) => new ContasDaEmpresa(salva.Empresa, salva.Hipoteses, Casos.Tabelas).Resultado.Periodos
        .Select(m => string.Create(CultureInfo.InvariantCulture, $"{m.Periodo} {m.Vendas} {m.Compras} {m.ARecolher} {m.SaldoCredor} {m.Sobra}"));

    [Fact]
    public void Empresa_salva_pela_2_5_1_abre_com_os_mesmos_numeros()
    {
        // Arrange
        var arquivo = Salva251;

        // Act
        var lida = ArquivoDaEmpresa.Ler(arquivo, Casos.Tabelas);

        // Assert
        Assert.NotNull(lida);
        Assert.Null(lida.Empresa.ApropriacaoDoEstoque);
        Assert.Equal(Numeros251, Numeros(lida));
    }

    [Fact]
    public void Campo_de_uma_versao_mais_nova_nao_impede_de_abrir()
    {
        // Arrange
        const string Depois = "\"empresa\": {";
        var arquivo = Salva251.Replace(Depois, Depois + "\"campoQueEstaVersaoNaoConhece\": 1,", StringComparison.Ordinal);

        // Act
        var lida = ArquivoDaEmpresa.Ler(arquivo, Casos.Tabelas);

        // Assert
        Assert.NotEqual(Salva251, arquivo);
        Assert.NotNull(lida);
        Assert.Equal(Numeros251, Numeros(lida));
    }
}
