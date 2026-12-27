using System.Globalization;
using System.IO;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Testes;

/// <summary>Empresa salva em versão publicada continua abrindo, com os mesmos números. O arquivo está congelado: não atualizar.</summary>
public sealed class ArquivosAntigosTestes
{
    private static readonly ITabelas T = Casos.Tabelas;

    private static string Da251 => File.ReadAllText(Path.Combine(Repositorio.Raiz, "testes", "arquivos-salvos", "empresa-2.5.1.json"));

    [Fact]
    public void Empresa_da_2_5_1_abre_com_os_mesmos_numeros()
    {
        // Arrange
        var json = Da251;

        // Act
        var lida = ArquivoDaEmpresa.Ler(json, T);

        // Assert
        Assert.NotNull(lida);
        Assert.Null(lida.Empresa.ApropriacaoDoEstoque);
        var conta = CalculoDaEmpresa.Calcular(lida.Empresa, lida.Hipoteses, T);
        Assert.Equal("22807.01 22807.01 22807.01 27675.59 27675.59 27743.57 27804.48 27865.66 27927.12 28302.23", string.Join(' ', conta.Periodos.Prepend(conta.Hoje).Select(p => p.Sobra.ToString(CultureInfo.InvariantCulture))));
    }

    [Fact]
    public void Campo_que_esta_versao_nao_conhece_nao_impede_de_abrir()
    {
        // Arrange
        var json = Da251.Replace("\"nome\": \"Loja da Esquina\",", "\"nome\": \"Loja da Esquina\",\n    \"campoDeOutraVersao\": \"1\",", StringComparison.Ordinal);
        Assert.Contains("campoDeOutraVersao", json);

        // Act
        var lida = ArquivoDaEmpresa.Ler(json, T);

        // Assert
        Assert.Equal(ArquivoDaEmpresa.Ler(Da251, T), lida);
    }
}
