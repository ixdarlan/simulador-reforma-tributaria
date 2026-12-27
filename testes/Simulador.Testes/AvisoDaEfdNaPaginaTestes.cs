using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Testes;

/// <summary>Quando a conta usa a lei no lugar do que a EFD declarou, as páginas, o CSV e o PDF da empresa precisam dizer.</summary>
public sealed class AvisoDaEfdNaPaginaTestes
{
    private static readonly Hipoteses H = new();

    // Papel higiênico importado em zero: a lei cobra 10% da alíquota normal.
    private static Grupo Produto(string id, string nome, string ncm = "48181000") =>
        new(id, nome, Area.Vendas, Casos.Mercadoria() with { Produto = ncm, Hoje = new() { Icms = 18, PisCofins = PisCofinsHoje.Zero, RegraDoPisCofins = "declarado" } });

    private static ContasDaEmpresa Loja(params Grupo[] grupos) =>
        new(new() { Nome = "Loja", Uf = "SP", Regime = RegimeVendedor.LucroReal, Grupos = grupos }, H, Casos.Tabelas);

    [Fact]
    public void A_pagina_diz_o_produto_e_o_que_a_conta_fez()
    {
        var pagina = PaginasDaEmpresa.Vendas(Loja(Produto("a", "Papel")), "2027-03");

        var aviso = Assert.Single(pagina.Avisos, a => a.StartsWith("Papel: ", StringComparison.Ordinal));
        Assert.Contains("A conta usa a lei", aviso);
        Assert.Contains(aviso, pagina.Limite);
    }

    [Fact]
    public void Produtos_com_o_mesmo_aviso_entram_juntos()
    {
        var contas = Loja([.. Enumerable.Range(1, 9).Select(i => Produto($"p{i}", $"Item {i}"))]);

        var aviso = Assert.Single(PaginasDaEmpresa.Avisos(contas), a => a.Contains("A EFD", StringComparison.Ordinal));

        Assert.StartsWith("Item 1, Item 2, Item 3 e mais 6: ", aviso);
    }

    [Fact]
    public void Muitos_avisos_diferentes_viram_um_resumo()
    {
        // Cada valor de venda dá um texto diferente, com outro valor em reais.
        var contas = Loja([.. Enumerable.Range(1, 9).Select(i => Produto($"p{i}", $"Item {i}", "10063021") with
        {
            Operacao = Casos.Mercadoria() with { Produto = "10063021", Valor = 1_000 * i, Hoje = new() { Icms = 18, RegraDoPisCofins = "declarado" } },
        })]);

        var avisos = PaginasDaEmpresa.Avisos(contas).Where(a => a.Contains("EFD", StringComparison.Ordinal)).ToList();

        Assert.Equal(4, avisos.Count);
        Assert.Equal("Outros 6 produtos também têm aviso sobre o PIS e a Cofins da EFD.", avisos[^1]);
    }

    [Fact]
    public void No_documento_que_vai_para_fora_nao_entra_nome_de_produto()
    {
        var contas = Loja(Produto("a", "Papel"));

        Assert.DoesNotContain(PaginasDaEmpresa.Avisos(contas, vaiParaFora: true), a => a.Contains("Papel", StringComparison.Ordinal) || a.Contains("EFD", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(TipoDeRevenda.Varejo, true)]
    [InlineData(null, false)]
    public void Revenda_de_monofasico_avisa_uma_vez_que_falta_o_preco_do_fornecedor(TipoDeRevenda? revenda, bool avisa)
    {
        // Sem a resposta do papel, o perfume fica fora da conta e não há o que avisar.
        Grupo Perfume(string id) => new(id, id, Area.Vendas, Casos.Mercadoria() with { Produto = "33030010", Revenda = revenda });

        var avisos = PaginasDaEmpresa.Vendas(Loja(Perfume("a"), Perfume("b")), "2027-03").Avisos;

        Assert.Equal(avisa ? 1 : 0, avisos.Count(a => a.Contains("preço do fornecedor", StringComparison.Ordinal)));
    }
}
