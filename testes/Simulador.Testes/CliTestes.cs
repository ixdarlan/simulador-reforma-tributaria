using System.IO;
using Simulador.Cli;

namespace Simulador.Testes;

public class CliTestes
{
    [Fact]
    public void Simular_recusa_arquivo_de_empresa_dizendo_que_so_aceita_venda()
    {
        // Arrange
        var caminho = Path.Combine(Path.GetTempPath(), $"empresa-{Guid.NewGuid()}.json");
        File.WriteAllText(caminho, "{\"formato\":1,\"tipo\":\"empresa\"}");
        var saida = new StringWriter();
        var erro = new StringWriter();

        try
        {
            // Act
            var codigo = Programa.Executar(["simular", caminho], saida, erro);

            // Assert
            Assert.Equal(1, codigo);
            Assert.Contains("aceita apenas arquivo de venda", erro.ToString());
        }
        finally
        {
            File.Delete(caminho);
        }
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("não é json")]
    public void Simular_recusa_arquivo_que_nao_e_venda_sem_quebrar(string conteudo)
    {
        // Arrange
        var caminho = Path.Combine(Path.GetTempPath(), $"outro-{Guid.NewGuid()}.json");
        File.WriteAllText(caminho, conteudo);
        var erro = new StringWriter();

        try
        {
            // Act
            var codigo = Programa.Executar(["simular", caminho], new StringWriter(), erro);

            // Assert
            Assert.Equal(1, codigo);
            Assert.Contains("Não consegui abrir", erro.ToString());
        }
        finally
        {
            File.Delete(caminho);
        }
    }
}
