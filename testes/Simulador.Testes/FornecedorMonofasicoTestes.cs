using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Testes;

/// <summary>Na compra de monofásico, o que o fornecedor é muda o preço: a empresa responde por tipo de produto, sem suposição.</summary>
public sealed class FornecedorMonofasicoTestes
{
    private const string Perfume = "33030010", Refrigerante = "22021000";
    private const string NaVisaoGeral = "Nos monofásicos, o fornecedor";

    private static readonly Hipoteses H = new();

    private static Grupo Venda(string ncm) => new("v", "Venda", Area.Vendas,
        Casos.Mercadoria() with { Valor = 10_000, Produto = ncm, Vendedor = RegimeVendedor.LucroReal });

    private static Grupo Compra(string ncm, PapelDoVendedor papel = PapelDoVendedor.Revende) => new("c", "Compra", Area.Compras,
        Casos.Mercadoria() with { Valor = 6_000, Produto = ncm, Papel = papel, Vendedor = RegimeVendedor.LucroReal, CompradorRevende = true });

    private static DadosDaEmpresa Loja(Grupo compra, string ncm = Perfume, params PapelNoMonofasico[] fornecedores) => new()
    {
        Nome = "Loja",
        Uf = "SP",
        Regime = RegimeVendedor.LucroReal,
        PapeisNosMonofasicos = [new("perfumaria", PapelDoVendedor.Revende, TipoDeRevenda.Varejo), new("bebidasFrias", PapelDoVendedor.Revende, TipoDeRevenda.Varejo)],
        PapeisDosFornecedores = fornecedores.Length == 0 ? null : fornecedores,
        Grupos = [Venda(ncm), compra],
    };

    private static PapelNoMonofasico Revende(string tipo = "perfumaria") => new(tipo, PapelDoVendedor.Revende);

    private static MesDaEmpresa Marco(DadosDaEmpresa e) => CalculoDaEmpresa.Calcular(e, H, Casos.Tabelas).Periodos.First(m => m.Periodo == "2027-03");

    private static string AMais(DadosDaEmpresa e)
    {
        var r = CalculoDaEmpresa.Calcular(e, H, Casos.Tabelas);
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Marco(e).ARecolher - r.Hoje.ARecolher:0.00}");
    }

    [Fact]
    public void Sem_dizer_o_que_o_fornecedor_e_a_compra_fica_fora_e_a_pagina_diz_onde_responder()
    {
        var contas = new ContasDaEmpresa(Loja(Compra(Perfume)), H, Casos.Tabelas);

        Assert.Equal("c", Assert.Single(contas.Resultado.ForaDaConta).Id);
        Assert.Contains(PaginasDaEmpresa.Avisos(contas), a => a.Contains("fornecedor", StringComparison.Ordinal) && a.Contains(NaVisaoGeral, StringComparison.Ordinal));
        var motivo = contas.MotivoSemConta(contas.Empresa.Grupos[1])!;
        Assert.Contains("o que o fornecedor é", motivo, StringComparison.Ordinal);
        Assert.DoesNotContain("Você fabrica", motivo, StringComparison.Ordinal);
    }

    // Os números do caso do Cliente: perfume em março de 2027.
    [Fact]
    public void Com_o_fornecedor_que_revende_a_compra_entra()
    {
        var e = Loja(Compra(Perfume), Perfume, Revende());

        Assert.Empty(CalculoDaEmpresa.Calcular(e, H, Casos.Tabelas).ForaDaConta);
        Assert.Equal(3_280m, Marco(e).Sobra);
        Assert.Equal("420.00", AMais(e));
    }

    [Fact]
    public void Com_o_fornecedor_que_fabrica_o_preco_de_compra_muda()
    {
        var e = Loja(Compra(Perfume), Perfume, new PapelNoMonofasico("perfumaria", PapelDoVendedor.Fabrica));

        Assert.Empty(CalculoDaEmpresa.Calcular(e, H, Casos.Tabelas).ForaDaConta);
        Assert.Equal("633.76", AMais(e));
    }

    [Fact]
    public void O_que_a_compra_diz_vale_mais_que_a_resposta_do_tipo()
    {
        var doItem = Loja(Compra(Perfume, PapelDoVendedor.Fabrica), Perfume, Revende());

        var conta = CalculoDaEmpresa.ParaAConta(doItem.Grupos[1], doItem, Casos.Tabelas).Operacao;

        Assert.Equal(PapelDoVendedor.Fabrica, conta.Papel);
    }

    // Em bebidas o atacado paga e o varejo não: a resposta leva o atacado ou varejo.
    [Fact]
    public void Na_bebida_o_fornecedor_no_atacado_ou_no_varejo_e_respondido_na_visao_geral()
    {
        var sem = Loja(Compra(Refrigerante), Refrigerante);
        var com = Loja(Compra(Refrigerante), Refrigerante, new PapelNoMonofasico("bebidasFrias", PapelDoVendedor.Revende, TipoDeRevenda.Atacado));

        Assert.Equal("c", Assert.Single(CalculoDaEmpresa.Calcular(sem, H, Casos.Tabelas).ForaDaConta).Id);
        Assert.Contains("atacado", new ContasDaEmpresa(sem, H, Casos.Tabelas).MotivoSemConta(sem.Grupos[1]), StringComparison.Ordinal);
        Assert.Empty(CalculoDaEmpresa.Calcular(com, H, Casos.Tabelas).ForaDaConta);
    }

    [Fact]
    public void Na_venda_sem_resposta_a_pagina_manda_para_a_visao_geral()
    {
        var e = Loja(Compra(Perfume), Perfume, Revende()) with { PapeisNosMonofasicos = null };

        var avisos = PaginasDaEmpresa.Avisos(new ContasDaEmpresa(e, H, Casos.Tabelas));

        Assert.Contains(avisos, a => a.Contains("Nos monofásicos, você", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(RegimeVendedor.LucroReal)]
    [InlineData(RegimeVendedor.SimplesNacional)]
    public void A_pergunta_do_fornecedor_vale_para_o_que_a_empresa_compra(RegimeVendedor regime)
    {
        var e = Loja(Compra(Perfume)) with
        {
            Regime = regime,
            Simples = regime == RegimeVendedor.SimplesNacional ? new(AnexoSimples.I, 600_000, 0) : null,
            Grupos = [Venda(Refrigerante), Compra(Perfume)],
        };

        var pergunta = Assert.Single(PapeisDaEmpresa.PerguntasDosFornecedores(e, Casos.Tabelas));

        Assert.Equal(("perfumaria", RespostaDoFornecedor.NaoSei), (pergunta.Tipo, pergunta.Resposta));
        Assert.Equal([RespostaDoFornecedor.NaoSei, RespostaDoFornecedor.Revende, RespostaDoFornecedor.FabricaOuImporta], pergunta.Opcoes);
    }

    [Theory]
    [InlineData(RespostaDoFornecedor.Revende, PapelDoVendedor.Revende, null)]
    [InlineData(RespostaDoFornecedor.FabricaOuImporta, PapelDoVendedor.Fabrica, null)]
    [InlineData(RespostaDoFornecedor.Atacado, PapelDoVendedor.Revende, TipoDeRevenda.Atacado)]
    [InlineData(RespostaDoFornecedor.Varejo, PapelDoVendedor.Revende, TipoDeRevenda.Varejo)]
    [InlineData(RespostaDoFornecedor.Fabrica, PapelDoVendedor.Fabrica, null)]
    [InlineData(RespostaDoFornecedor.Importa, PapelDoVendedor.Importa, null)]
    public void A_resposta_do_fornecedor_grava_o_que_a_pessoa_disse(RespostaDoFornecedor resposta, PapelDoVendedor papel, TipoDeRevenda? revenda)
    {
        var papeis = PapeisDaEmpresa.ResponderFornecedor(null, "bebidasFrias", resposta);

        Assert.Equal(new("bebidasFrias", papel, revenda), Assert.Single(papeis!));
        Assert.Null(PapeisDaEmpresa.ResponderFornecedor(papeis, "bebidasFrias", RespostaDoFornecedor.NaoSei));
    }

    // O Seletivo do importador é pago na entrada no país e já está no custo: só a fábrica o soma na venda.
    [Theory]
    [InlineData(Refrigerante)]
    [InlineData("22030000")]
    public void Na_bebida_o_importador_nao_e_a_fabrica(string ncm)
    {
        var importa = Loja(Compra(ncm), ncm, new PapelNoMonofasico("bebidasFrias", PapelDoVendedor.Importa));

        Assert.Equal("597.84", AMais(importa));
        Assert.NotEqual("597.84", AMais(Loja(Compra(ncm), ncm, new PapelNoMonofasico("bebidasFrias", PapelDoVendedor.Fabrica))));
    }

    [Fact]
    public void So_em_bebidas_fabrica_e_importa_sao_perguntados_em_separado()
    {
        var e = Loja(Compra(Refrigerante), Refrigerante, new PapelNoMonofasico("bebidasFrias", PapelDoVendedor.Importa));

        var pergunta = Assert.Single(PapeisDaEmpresa.PerguntasDosFornecedores(e, Casos.Tabelas));

        Assert.Equal(RespostaDoFornecedor.Importa, pergunta.Resposta);
        Assert.Equal([RespostaDoFornecedor.NaoSei, RespostaDoFornecedor.Atacado, RespostaDoFornecedor.Varejo, RespostaDoFornecedor.Fabrica, RespostaDoFornecedor.Importa], pergunta.Opcoes);
    }

    [Fact]
    public void Com_tudo_sem_resposta_a_tela_diz_o_que_falta_responder()
    {
        var sem = Loja(Compra(Perfume)) with { PapeisNosMonofasicos = null };

        var falta = PaginasDaEmpresa.FaltaResponder(new ContasDaEmpresa(sem, H, Casos.Tabelas));

        Assert.Contains("Nos monofásicos, você", falta, StringComparison.Ordinal);
        Assert.Contains(NaVisaoGeral, falta, StringComparison.Ordinal);
        Assert.Null(PaginasDaEmpresa.FaltaResponder(new ContasDaEmpresa(Loja(Compra(Perfume), Perfume, Revende()), H, Casos.Tabelas)));
    }

    [Fact]
    public void A_resposta_vai_no_arquivo_e_volta()
    {
        var e = Loja(Compra(Perfume), Perfume, Revende());

        var lida = ArquivoDaEmpresa.Ler(ArquivoDaEmpresa.Escrever(new(e, H)), Casos.Tabelas)!.Empresa;

        Assert.Equal(e.PapeisDosFornecedores, lida.PapeisDosFornecedores);
        Assert.NotEqual(e, e with { PapeisDosFornecedores = null });
    }
}
