using Simulador.Empresa;
using Simulador.Empresa.Notas;
using Simulador.Motor;
using static Simulador.Testes.Notas.XmlDeTeste;

namespace Simulador.Testes.Notas;

/// <summary>Compra de quem não tem CNPJ: pessoa física, como o produtor rural (Leis 10.637 e 10.833, art. 3º, § 3º, I).</summary>
public class CompraDePessoaTestes
{
    // Sem alíquota e sem um CST que explique: de uma empresa, valeria a regra do produto.
    private const string SemPis = "<PISOutr><CST>49</CST></PISOutr>", SemCofins = "<COFINSOutr><CST>49</CST></COFINSOutr>";

    private static NotaFiscal DePessoa(string? itens = null) => LeitorDaNfe.Ler(Arquivo(
        Nota(itens ?? Item(pis: SemPis, cofins: SemCofins), emitente: Fornecedor, destinatario: Matriz, consumidorFinal: 0, indicadorDoDestinatario: 1)
            .Replace($"<emit><CNPJ>{Fornecedor}</CNPJ>", "<emit><CPF>11122233344</CPF>", StringComparison.Ordinal)));

    [Fact]
    public void A_nota_diz_que_quem_vende_e_pessoa()
    {
        var daEmpresa = LeitorDaNfe.Ler(Arquivo(Nota(Item(), destinatario: Matriz)));

        Assert.Equal((true, false), (DePessoa().VendedorPessoa, daEmpresa.VendedorPessoa));
    }

    [Fact]
    public void Na_nota_de_uma_pessoa_nao_se_pergunta_o_regime_e_so_o_ICMS_da_credito()
    {
        // Arrange e Act
        var c = ContaDaNota.Calcular(DePessoa(), new(null, AnexoSimples.I, null, TipoComprador.LucroReal, true), new Hipoteses(), Casos.Tabelas);

        // Assert: 18% de ICMS sobre 600, e nada dos 9,25% de PIS e Cofins.
        Assert.Empty(c.Falta);
        Assert.Equal((600m, 108m), (c.Total(0).Preco, c.Total(0).Credito));
    }

    [Fact]
    public void Na_soma_do_mes_a_compra_de_uma_pessoa_nao_tem_PIS_nem_credito_dele()
    {
        // Arrange e Act
        var empresa = Mes(DePessoa()).Empresa;

        // Assert
        var compra = Assert.Single(empresa.Grupos, g => g.Area == Area.Compras);
        Assert.Equal((new CreditosDaCompra(null, false, null), PisCofinsHoje.Zero), (compra.Operacao.Creditos, compra.Operacao.Hoje.PisCofins));
    }

    [Theory]
    [InlineData("2027-03", 108)]
    [InlineData("2033", 0)]
    public void Depois_da_reforma_o_preco_fica_o_de_hoje_sem_credito_de_CBS_e_IBS(string periodo, int credito)
    {
        var c = ContaDaNota.Calcular(DePessoa(), new(null, AnexoSimples.I, null, TipoComprador.LucroReal, true), new Hipoteses(), Casos.Tabelas);

        var i = c.Periodos.ToList().IndexOf(periodo);

        Assert.Equal((600m, (decimal)credito), (c.Total(i).Preco, c.Total(i).Credito));
    }

    [Fact]
    public void A_tela_diz_o_que_se_supos_do_vendedor_pessoa()
    {
        var nota = ContaDaNota.Calcular(DePessoa(), new(null, AnexoSimples.I, null, TipoComprador.LucroReal, true), new Hipoteses(), Casos.Tabelas);
        var mes = Mes(DePessoa());

        foreach (var avisos in new[] { nota.Avisos, mes.Avisos })
        {
            var aviso = Assert.Single(avisos, a => a.StartsWith("Vendedor pessoa física", StringComparison.Ordinal));
            Assert.Contains("Supusemos que não é contribuinte", aviso, StringComparison.Ordinal);
            Assert.Contains("art. 168", aviso, StringComparison.Ordinal);
            Assert.Contains("Lei 10.925", aviso, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void O_regime_de_quem_vende_sem_CNPJ_nao_e_perguntado() => Assert.Empty(Mes(DePessoa()).SemRegime);

    [Fact]
    public void O_arquivo_da_empresa_guarda_que_o_vendedor_e_pessoa()
    {
        var salva = ArquivoDaEmpresa.Ler(ArquivoDaEmpresa.Escrever(new(Mes(DePessoa()).Empresa, new Hipoteses())), Casos.Tabelas)!;

        Assert.True(Assert.Single(salva.Empresa.Grupos, g => g.Area == Area.Compras).Operacao.VendedorNaoContribuinte);
    }

    private static MesDasNotas Mes(NotaFiscal compra)
    {
        var venda = LeitorDaNfe.Ler(Arquivo(Nota(Item(), chave: Chave[..^4] + "0009")));
        var separadas = NotasDoMes.Separar([venda, compra], new HashSet<string>(), LeitorDaNfe.ResumoDaEmpresa(Matriz));
        return SomaDasNotas.Montar(separadas, null, RegimeVendedor.LucroReal, new Hipoteses(), Casos.Tabelas);
    }

    [Theory]
    [InlineData("111.222.333-96", true)]
    [InlineData("11122233396", true)]
    [InlineData("11122233344", false)]
    [InlineData("12.345.678/0001-99", false)]
    [InlineData("", false)]
    public void Na_planilha_o_CPF_de_quem_vende_diz_que_e_pessoa(string documento, bool pessoa)
    {
        var lida = PlanilhaDeNotasTestes.Ler($"Número;CFOP;Produto;NCM;Valor;CNPJ\n1;1102;Panela;73239300;600,00;{documento}\n");

        Assert.Equal(pessoa, Assert.Single(lida.Notas).VendedorPessoa);
    }
}
