using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Testes;

/// <summary>O que a empresa é em cada tipo de monofásico: a lista que a tela pergunta e o que a resposta grava.</summary>
public sealed class PapeisDaEmpresaTestes
{
    private static DadosDaEmpresa Loja(params (Area Area, string Ncm)[] itens) => new()
    {
        Nome = "Loja",
        Uf = "SP",
        Regime = RegimeVendedor.LucroReal,
        Grupos = [.. itens.Select((i, n) => new Grupo($"g{n}", $"Item {n}", i.Area, Casos.Mercadoria() with { Produto = i.Ncm }))],
    };

    private static List<(string Nome, RespostaDoPapel Resposta)> Perguntas(DadosDaEmpresa e) =>
        [.. PapeisDaEmpresa.Perguntas(e, Casos.Tabelas).Select(p => (p.Nome, p.Resposta))];

    [Fact]
    public void Sem_monofasico_nao_ha_o_que_perguntar() => Assert.Empty(Perguntas(Loja((Area.Vendas, "10063021"))));

    [Fact]
    public void Cada_tipo_vendido_ou_comprado_vira_uma_pergunta_em_ordem_fixa() =>
        Assert.Equal([("Perfumaria", RespostaDoPapel.NaoSei), ("Bebidas frias", RespostaDoPapel.NaoSei)],
            Perguntas(Loja((Area.Compras, "22021000"), (Area.Vendas, "33030010"), (Area.ContratosDeVenda, "33030010"))));

    // Quem fabrica ou importa paga o PIS e a Cofins à parte: o Simples também precisa dizer o que é.
    [Fact]
    public void No_Simples_tambem_se_pergunta() =>
        Assert.Equal([("Perfumaria", RespostaDoPapel.NaoSei)],
            Perguntas(Loja((Area.Vendas, "33030010")) with { Regime = RegimeVendedor.SimplesNacional, Simples = new(AnexoSimples.I, 600_000, 0) }));

    [Fact]
    public void O_que_ja_foi_respondido_continua_na_lista_sem_produto_para_dar_para_desfazer() =>
        Assert.Equal([("Pneus", RespostaDoPapel.Importo)],
            Perguntas(Loja() with { PapeisNosMonofasicos = [new("pneus", PapelDoVendedor.Importa), new("tipoDeOutraVersao", PapelDoVendedor.Fabrica)] }));

    [Theory]
    [InlineData(RespostaDoPapel.Fabrico, PapelDoVendedor.Fabrica, null)]
    [InlineData(RespostaDoPapel.Importo, PapelDoVendedor.Importa, null)]
    [InlineData(RespostaDoPapel.VendoNoAtacado, PapelDoVendedor.Revende, TipoDeRevenda.Atacado)]
    [InlineData(RespostaDoPapel.VendoNoVarejo, PapelDoVendedor.Revende, TipoDeRevenda.Varejo)]
    public void A_resposta_vira_papel_e_volta_como_foi(RespostaDoPapel resposta, PapelDoVendedor papel, TipoDeRevenda? revenda)
    {
        var papeis = PapeisDaEmpresa.Responder(null, "perfumaria", resposta);

        Assert.Equal(new("perfumaria", papel, revenda), Assert.Single(papeis!));
        Assert.Equal(resposta, Assert.Single(Perguntas(Loja() with { PapeisNosMonofasicos = papeis })).Resposta);
    }

    [Fact]
    public void Trocar_fica_no_mesmo_lugar_e_tirar_a_ultima_nao_deixa_lista_vazia()
    {
        PapelNoMonofasico[] antes = [new("pneus", PapelDoVendedor.Importa), new("tipoDeOutraVersao", PapelDoVendedor.Fabrica)];

        var depois = PapeisDaEmpresa.Responder(antes, "pneus", RespostaDoPapel.Fabrico);

        Assert.Equal([new("pneus", PapelDoVendedor.Fabrica), antes[1]], depois!);
        Assert.Equal([antes[1]], PapeisDaEmpresa.Responder(antes, "pneus", RespostaDoPapel.NaoSei)!);
        Assert.Null(PapeisDaEmpresa.Responder([antes[0]], "pneus", RespostaDoPapel.NaoSei));
    }
}
