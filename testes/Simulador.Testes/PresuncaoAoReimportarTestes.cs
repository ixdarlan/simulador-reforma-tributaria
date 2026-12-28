using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Testes;

public class PresuncaoAoReimportarTestes
{
    private static Grupo Venda(string id, TipoOperacao tipo = TipoOperacao.Servico, Presuncao? resposta = null) =>
        new(id, "Fretes", Area.Vendas, new Operacao { Tipo = tipo, Valor = 1_000m, Vendedor = RegimeVendedor.LucroPresumido, Comprador = TipoComprador.ConsumidorFinal, Origem = "SP", Destino = "SP", Hoje = new() }) { Origem = OrigemDoDado.Lido, Presuncao = resposta };

    [Fact]
    public void Ao_reimportar_o_mesmo_grupo_continua_com_a_resposta()
    {
        // Arrange
        var antes = new[] { Venda("efd:v:servicos", resposta: Presuncao.Carga) };
        var novos = new[] { Venda("efd:v:servicos") };

        // Act
        var depois = EncargosDoRegime.ManterRespostas(antes, novos);

        // Assert
        Assert.Equal(Presuncao.Carga, Assert.Single(depois).Presuncao);
    }

    [Theory]
    [InlineData("efd:v:servicos", "efd:v:servicos:e")]
    [InlineData("efd:v:servicos:e", "efd:v:servicos")]
    public void Outro_identificador_fica_sem_resposta(string respondido, string novo)
    {
        // Arrange
        var antes = new[] { Venda(respondido, resposta: Presuncao.Passageiros) };

        // Act
        var depois = EncargosDoRegime.ManterRespostas(antes, [Venda(novo)]);

        // Assert
        Assert.Null(Assert.Single(depois).Presuncao);
    }

    [Fact]
    public void Cada_parte_fica_com_a_sua_resposta()
    {
        // Arrange
        var antes = new[] { Venda("efd:v:servicos", resposta: Presuncao.Carga), Venda("efd:v:servicos:e", resposta: Presuncao.Hospitalar) };

        // Act
        var depois = EncargosDoRegime.ManterRespostas(antes, [Venda("efd:v:servicos:e"), Venda("efd:v:servicos")]);

        // Assert
        Assert.Equal([Presuncao.Hospitalar, Presuncao.Carga], depois.Select(g => g.Presuncao));
    }

    [Fact]
    public void A_parte_sem_resposta_nao_recebe_a_da_outra()
    {
        // Arrange
        var antes = new[] { Venda("efd:v:servicos", resposta: Presuncao.Carga), Venda("efd:v:servicos:e") };

        // Act
        var depois = EncargosDoRegime.ManterRespostas(antes, [Venda("efd:v:servicos:e")]);

        // Assert
        Assert.Null(Assert.Single(depois).Presuncao);
    }

    [Fact]
    public void Resposta_que_nao_cabe_no_que_o_grupo_vende_hoje_fica_de_fora()
    {
        // Arrange
        var antes = new[] { Venda("ecd:v:3.01", resposta: Presuncao.Carga) };

        // Act
        var depois = EncargosDoRegime.ManterRespostas(antes, [Venda("ecd:v:3.01", TipoOperacao.Mercadoria)]);

        // Assert
        Assert.Null(Assert.Single(depois).Presuncao);
    }
}
