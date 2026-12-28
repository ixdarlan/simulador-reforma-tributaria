using Simulador.Empresa;
using Simulador.Empresa.Notas;
using Simulador.Motor;
using static Simulador.Testes.Notas.XmlDeTeste;

namespace Simulador.Testes.Notas;

public class CarteiraDasNotasTestes
{
    private const string SemPisCofins = "<PISNT><CST>06</CST></PISNT>", SemCofins = "<COFINSNT><CST>06</CST></COFINSNT>";
    private const string OutroCliente = "11111111000111", OutroFornecedor = "22222222000122";
    private static readonly string Arroz = Item(2, "Arroz", "10063021", valor: 400, pis: SemPisCofins, cofins: SemCofins,
        icms: "<ICMS00><orig>0</orig><CST>00</CST><pICMS>7.00</pICMS></ICMS00>");

    private static readonly string Ultimo = Casos.Tabelas.Periodos(new Hipoteses().InicioDaCobranca)[^1].Id;

    private static string Chaveada(int n) => Chave[..^4] + n.ToString("0000", System.Globalization.CultureInfo.InvariantCulture);

    private static NotaFiscal Ler(string xml) => LeitorDaNfe.Ler(Arquivo(xml));

    private static string Resumo(string cnpj) => LeitorDaNfe.ResumoDaEmpresa(cnpj)!;

    // Venda a pessoa física, que compra para si.
    private static NotaFiscal AoConsumidor(int n, string? itens = null, decimal total = 1000, string data = "2026-12-26") =>
        Ler(Nota(itens ?? Item() + Arroz, total: total, chave: Chaveada(n), data: data));

    private static NotaFiscal AEmpresa(int n, string cliente = Cliente, string? itens = null, decimal total = 600, int crt = 3) =>
        Ler(Nota(itens ?? Item(), total: total, chave: Chaveada(n), destinatario: cliente, consumidorFinal: 0, indicadorDoDestinatario: 1, crt: crt));

    private static NotaFiscal Compra(int n, string fornecedor = Fornecedor, string? itens = null, decimal total = 600, int crt = 3) =>
        Ler(Nota(itens ?? Item(cfop: "5102"), total: total, chave: Chaveada(n), emitente: fornecedor, destinatario: Matriz, consumidorFinal: 0, indicadorDoDestinatario: 1, crt: crt));

    private static Carteira Montar(IReadOnlyList<NotaFiscal> notas, Dictionary<string, TipoComprador>? respostas = null, string? periodo = null)
    {
        var h = new Hipoteses();
        var separadas = NotasDoMes.Separar(notas, new HashSet<string>(), Resumo(Matriz));
        var empresa = SomaDasNotas.Montar(separadas, null, null, h, Casos.Tabelas).Empresa;
        return CarteiraDasNotas.Montar(separadas, empresa, respostas ?? [], periodo ?? Ultimo, h, Casos.Tabelas);
    }

    [Fact]
    public void Quem_compra_sem_CNPJ_vai_numa_linha_so_e_paga_a_conta_inteira()
    {
        // Arrange e Act
        var c = Montar([AoConsumidor(1), AoConsumidor(2)], periodo: "2027-03");

        // Assert
        var p = Assert.Single(c.Clientes);
        Assert.Equal(("Pessoas sem CNPJ", ListaDoCliente.PagaTudo, 2000m), (p.Nome, p.Lista, p.Valor));
        Assert.Equal((2000m, 0m), (p.Hoje!.Preco, p.Hoje.Credito));
        Assert.InRange(p.Depois!.Preco, 2077.59m, 2077.61m);
        Assert.Equal(p.Depois.Preco, p.Depois.Custo);
    }

    [Fact]
    public void Empresa_de_regime_desconhecido_fica_em_falta_responder_sem_numero_de_custo()
    {
        var c = Montar([AEmpresa(1)]);

        var p = Assert.Single(c.Clientes);
        Assert.Equal(("Fulana de Tal", ListaDoCliente.FaltaResponder, 600m), (p.Nome, p.Lista, p.Valor));
        Assert.Equal((null, null), (p.Hoje!.Credito, p.Depois!.Custo));
        Assert.Null(p.ReajusteAceito);
        Assert.True(p.Depois.Preco > 0);
    }

    [Fact]
    public void Respondido_o_regime_o_cliente_tem_credito_e_custo_iguais_aos_da_nota()
    {
        // Arrange
        var nota = AEmpresa(1);
        var daNota = ContaDaNota.Calcular(nota, new(RegimeVendedor.LucroPresumido, AnexoSimples.I, null, TipoComprador.LucroReal, true), new Hipoteses(), Casos.Tabelas);

        // Act
        var p = Assert.Single(Montar([nota], new() { [Resumo(Cliente)] = TipoComprador.LucroReal }).Clientes);

        // Assert
        Assert.Equal(ListaDoCliente.TomaCredito, p.Lista);
        var (hoje, depois) = (daNota.Total(0), daNota.Total(daNota.Periodos.Count - 1));
        Assert.Equal((hoje.Preco, hoje.Credito), (p.Hoje!.Preco, p.Hoje.Credito!.Value));
        Assert.Equal((depois.Preco, depois.Credito), (p.Depois!.Preco, p.Depois.Credito!.Value));
        Assert.Equal(depois.Preco - hoje.Preco, p.Reajuste);
        // O preço em que o custo dele fica igual ao de hoje, menos o preço de hoje.
        Assert.Equal(decimal.Round(depois.Preco * (hoje.Preco - hoje.Credito) / (depois.Preco - depois.Credito) - hoje.Preco, 2), p.ReajusteAceito);
    }

    [Fact]
    public void Cliente_que_tambem_vende_para_a_empresa_tem_o_regime_da_nota_dele()
    {
        var c = Montar([AEmpresa(1), AEmpresa(2), Compra(3, fornecedor: Cliente, crt: 1)]);

        var p = Assert.Single(c.Clientes);
        Assert.Equal((TipoComprador.SimplesNacional, ListaDoCliente.PagaTudo, 1200m), (p.Tipo, p.Lista, p.Valor));
    }

    [Fact]
    public void Pessoa_com_inscricao_estadual_falta_responder_e_nao_tem_nome()
    {
        var produtor = Ler(Nota(Item(), chave: Chaveada(1), consumidorFinal: 0, indicadorDoDestinatario: 1));

        var p = Assert.Single(Montar([produtor]).Clientes);

        Assert.Equal(("Pessoas com inscrição estadual", ListaDoCliente.FaltaResponder), (p.Nome, p.Lista));
    }

    [Fact]
    public void Empresa_que_compra_como_consumidor_final_sem_inscricao_falta_responder()
    {
        // Uma prestadora de serviço aparece assim na nota e pode tomar crédito.
        var prestadora = Ler(Nota(Item(), chave: Chaveada(1), destinatario: Cliente));

        var p = Assert.Single(Montar([prestadora]).Clientes);

        Assert.Equal((null, ListaDoCliente.FaltaResponder), (p.Tipo, p.Lista));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Quem_nao_tem_CNPJ_nem_inscricao_e_consumidor(int consumidorFinal)
    {
        // A compra de um produtor rural, sem CNPJ, não diz nada sobre quem compra da empresa.
        var venda = Ler(Nota(Item(), chave: Chaveada(1), consumidorFinal: consumidorFinal));

        var p = Assert.Single(Montar([venda, Compra(2, fornecedor: "")]).Clientes);

        Assert.Equal((TipoComprador.ConsumidorFinal, ListaDoCliente.PagaTudo), (p.Tipo, p.Lista));
    }

    [Fact]
    public void Devolucao_abate_de_quem_devolveu_e_as_listas_fecham_com_o_mes()
    {
        // Arrange
        var devolvida = Ler(Nota(Item(cfop: "5202"), total: 600, chave: Chaveada(3), emitente: Cliente, destinatario: Matriz, finalidade: 4));

        // Act
        var c = Montar([AoConsumidor(1), AEmpresa(2, total: 600), AEmpresa(4, OutroCliente), devolvida], new() { [Resumo(Cliente)] = TipoComprador.LucroReal });

        // Assert
        Assert.Equal(0m, c.Clientes.Single(p => p.Chave == Resumo(Cliente)).Valor);
        Assert.Equal(1600m, c.Vendas);
        Assert.Equal(c.Vendas, c.Clientes.Sum(p => p.Valor));
        Assert.Equal(0m, c.Clientes.Single(p => p.Chave == Resumo(Cliente)).Hoje!.Preco);
    }

    [Fact]
    public void Cada_nome_abre_as_notas_que_formam_o_numero()
    {
        var devolvida = Ler(Nota(Item(cfop: "5202", valor: 100), total: 100, chave: Chaveada(3), emitente: Cliente, destinatario: Matriz, finalidade: 4));

        var p = Assert.Single(Montar([AEmpresa(1), AEmpresa(2), devolvida]).Clientes);

        Assert.Equal([600m, 600m, -100m], p.Notas.Select(n => n.Valor));
        Assert.Equal([false, false, true], p.Notas.Select(n => n.Devolucao));
        Assert.All(p.Notas, n => Assert.Equal(("123", "1", new DateOnly(2026, 12, 26)), (n.Numero, n.Serie, n.Emissao!.Value)));
        Assert.Equal(p.Valor, p.Notas.Sum(n => n.Valor));
    }

    [Fact]
    public void Item_que_fica_fora_da_conta_entra_no_valor_e_e_dito()
    {
        var comSt = Item(2, "Cerveja", "22030000", valor: 100, icms: "<ICMS60><orig>0</orig><CST>60</CST></ICMS60>", noProduto: "");

        var p = Assert.Single(Montar([AoConsumidor(1, Item() + comSt, total: 700)]).Clientes);

        Assert.Equal((700m, 100m, 600m), (p.Valor, p.ForaDaConta, p.Hoje!.Preco));
    }

    [Fact]
    public void Fornecedor_cujo_custo_sobe_mostra_o_desconto_a_pedir_e_vem_primeiro()
    {
        // Arrange: a empresa do Simples não toma crédito, então o preço maior é custo maior.
        var venda = AoConsumidor(1, Item(), total: 600) with { Crt = 1 };
        var notas = new[] { venda, Compra(2, itens: Item(valor: 100), total: 100), Compra(3, OutroFornecedor) };

        // Act
        var c = Montar(notas, periodo: "2027-03");

        // Assert
        Assert.Equal([Resumo(OutroFornecedor), Resumo(Fornecedor)], c.Fornecedores.Select(p => p.Chave));
        var p = c.Fornecedores[0];
        Assert.Equal("Loja Segredo Ltda", p.Nome);
        Assert.True(p.Depois!.Custo > p.Hoje!.Custo);
        Assert.Equal(decimal.Round(p.Depois.Preco - p.Hoje.Preco, 2), p.Desconto);
        Assert.Equal(700m, c.Compras);
        Assert.Equal(c.Compras, c.Fornecedores.Sum(f => f.Valor));
    }

    [Fact]
    public void Fornecedor_cujo_custo_nao_sobe_nao_pede_desconto()
    {
        var c = Montar([AoConsumidor(1), Compra(2)]);

        var p = Assert.Single(c.Fornecedores);
        Assert.True(p.Depois!.Custo <= p.Hoje!.Custo);
        Assert.Equal(0m, p.Desconto);
    }

    [Fact]
    public void Matriz_e_filial_do_mesmo_cliente_sao_um_nome_so()
    {
        var c = Montar([AEmpresa(1, "55555555000155"), AEmpresa(2, "55555555000236")]);

        Assert.Equal(1200m, Assert.Single(c.Clientes).Valor);
    }

    [Fact]
    public void Com_notas_de_dois_meses_vale_a_media()
    {
        var c = Montar([AoConsumidor(1), AoConsumidor(2, data: "2026-11-03")]);

        Assert.Equal((2, 1000m, 1000m), (c.Meses, c.Vendas, Assert.Single(c.Clientes).Valor));
    }

    [Fact]
    public void Notas_da_planilha_vao_numa_linha_sem_nome()
    {
        var daPlanilha = AoConsumidor(1) with { DePlanilha = true };

        var p = Assert.Single(Montar([daPlanilha]).Clientes);

        Assert.Equal(("Notas da planilha, sem nome", ListaDoCliente.FaltaResponder), (p.Nome, p.Lista));
    }

    [Fact]
    public void Nome_de_terceiro_nao_vai_para_o_arquivo_da_empresa()
    {
        // Arrange
        var separadas = NotasDoMes.Separar([AEmpresa(1), Compra(2)], new HashSet<string>(), Resumo(Matriz));
        var empresa = SomaDasNotas.Montar(separadas, null, null, new Hipoteses(), Casos.Tabelas).Empresa;

        // Act
        var arquivo = ArquivoDaEmpresa.Escrever(new(empresa, new Hipoteses()));

        // Assert
        Assert.DoesNotContain("Fulana", arquivo, StringComparison.Ordinal);
        Assert.DoesNotContain("Segredo", arquivo, StringComparison.Ordinal);
    }
}
