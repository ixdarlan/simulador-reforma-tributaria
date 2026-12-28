using Simulador.Empresa;
using Simulador.Empresa.Notas;
using Simulador.Empresa.Planilha;
using Simulador.Motor;

namespace Simulador.Testes.Notas;

public class PlanilhaDeNotasTestes
{
    private const string Cabecalho = "Número;CFOP;Produto;NCM;Valor;Alíquota ICMS";

    internal static LeituraDeNotas Ler(string csv, RegimeVendedor regime = RegimeVendedor.LucroPresumido) =>
        PlanilhaDeNotas.Ler(TextoEmLinhas.Ler(csv.Replace(';', '\t')), new(regime, "SP"), Casos.Tabelas);

    private static LeituraDeNotas Ler(params string[] linhas) => Ler(string.Join('\n', linhas));

    [Fact]
    public void As_linhas_do_mesmo_numero_viram_uma_nota()
    {
        // Act
        var r = Ler(Cabecalho, "000123;5102;Panela;73239300;600,00;18", "123;5102;Arroz;10063021;400,00;7", "124;5102;Panela;73239300;50,00;18");

        // Assert
        Assert.Equal("", r.Erro);
        Assert.Equal(["123", "124"], r.Notas.Select(n => n.Numero));
        var nota = r.Notas[0];
        Assert.Equal((1000m, "SP", "SP", 3), (nota.Total, nota.UfDoEmitente, nota.UfDoDestino, nota.Crt));
        Assert.Equal([(1, "Panela", "73239300", "5102", 600m, 18m), (2, "Arroz", "10063021", "5102", 400m, 7m)],
            nota.Itens.Select(i => (i.Numero, i.Nome, i.Ncm, i.Cfop, i.Valor, i.Icms)));
    }

    [Fact]
    public void O_mesmo_numero_em_outra_serie_e_outra_nota() =>
        Assert.Equal([("7", "1"), ("7", "2")], Ler("Número;Série;CFOP;Produto;Valor", "7;1;5102;A;10", "7;2;5102;B;20").Notas.Select(n => (n.Numero, n.Serie)));

    [Fact]
    public void O_CFOP_separa_venda_devolucao_transferencia_e_compra()
    {
        // Arrange
        var r = Ler(Cabecalho, "1;5102;Panela;73239300;100;18", "2;1202;Panela;73239300;30;18", "3;5152;Panela;73239300;40;18", "4;1102;Panela;73239300;50;18");

        // Act
        var contas = r.Notas.Select(n => ContaDaNota.Calcular(n, new(RegimeVendedor.LucroPresumido, Simulador.Motor.AnexoSimples.I, null, TipoComprador.ConsumidorFinal, false), new Hipoteses(), Casos.Tabelas)).ToList();

        // Assert
        Assert.Equal([(false, false), (true, true), (false, false), (false, true)], r.Notas.Select(n => (n.Devolucao, n.Entrada)));
        Assert.Equal([1, 0, 0, 0], contas.Select(c => c.Itens.Count));
        Assert.Equal(["Devolução: não é venda.", "Transferência entre filiais não é venda.", "Nota de entrada: o programa calcula a venda, pela nota de quem vende."],
            contas.SelectMany(c => c.Fora).Select(f => f.Motivo));
    }

    // O relatório repete o total da nota em cada linha: ele conta uma vez.
    [Fact]
    public void So_com_o_total_da_nota_cada_nota_vira_um_item_sem_NCM()
    {
        var r = Ler("Nota;CFOP;Cliente;Valor da nota", "10;5102;Maria;150,00", "10;5102;Maria;150,00", "11;5102;João;80,00");

        Assert.Equal([150m, 80m], r.Notas.Select(n => n.Total));
        Assert.Equal([("Nota 10", "", 150m), ("Nota 11", "", 80m)], r.Notas.SelectMany(n => n.Itens).Select(i => (i.Nome, i.Ncm, i.Valor)));
        Assert.Contains("O relatório não tem os produtos nem o NCM: falta a regra de cada produto.", r.Avisos);
    }

    // Decisão 13: nome de cliente e de fornecedor não são lidos.
    [Fact]
    public void O_nome_do_cliente_nunca_vira_nome_de_item()
    {
        var r = Ler("Número;CFOP;Cliente;Nome do fornecedor;Valor", "1;5102;Maria Souza;Distribuidora X;10");

        Assert.Equal("Nota 1", Assert.Single(Assert.Single(r.Notas).Itens).Nome);
    }

    [Theory]
    [InlineData("Número;Produto;Valor", "Não achei a coluna do CFOP: sem ela não dá para separar venda de devolução, transferência e compra.")]
    [InlineData("CFOP;Produto;Valor", "Não achei a coluna do número da nota.")]
    [InlineData("Número;CFOP;Produto", "Não achei a coluna do valor.")]
    public void Sem_uma_coluna_necessaria_nada_entra(string cabecalho, string erro)
    {
        var r = Ler(cabecalho, "1;5102;10");

        Assert.Equal(erro, r.Erro);
        Assert.Empty(r.Notas);
    }

    [Fact]
    public void Linha_sem_numero_ou_total_e_nota_cancelada_ficam_de_fora_e_sao_ditas()
    {
        var r = Ler("Número;CFOP;Produto;Valor;Situação", "1;5102;A;10;Autorizada", ";5102;B;20;Autorizada", "2;5102;C;30;Cancelada", "Total;;;60;");

        Assert.Equal(["1"], r.Notas.Select(n => n.Numero));
        Assert.Contains("Linha 3: está sem o número da nota e ficou de fora.", r.Avisos);
        Assert.Contains("1 linha de nota cancelada, denegada ou inutilizada ficou de fora.", r.Avisos);
        Assert.DoesNotContain(r.Avisos, a => a.StartsWith("Linha 5", StringComparison.Ordinal));
    }

    [Fact]
    public void O_ICMS_em_reais_vira_aliquota() =>
        Assert.Equal(12m, Ler("Número;CFOP;Produto;Valor;Valor do ICMS", "1;5102;A;200,00;24,00").Notas[0].Itens[0].Icms);

    // "ICMS 18" pode ser R$ 18,00 ou 18%: o programa não escolhe.
    [Fact]
    public void Coluna_so_ICMS_sem_o_sinal_de_porcento_nao_e_usada()
    {
        var r = Ler("Número;CFOP;Produto;Valor;ICMS", "1;5102;A;200,00;24,00");

        Assert.Equal(18m, r.Notas[0].Itens[0].Icms);
        Assert.Contains("Não sei se a coluna \"ICMS\" é valor ou alíquota: usei a alíquota do estado.", r.Avisos);
    }

    [Fact]
    public void Venda_para_outro_estado_leva_a_UF_da_planilha_ou_fica_sem_destino()
    {
        Assert.Equal("RJ", Ler("Número;CFOP;Produto;Valor;UF", "1;6102;A;10;rj").Notas[0].UfDoDestino);
        var sem = Ler("Número;CFOP;Produto;Valor", "1;6102;A;10");
        Assert.Equal("", sem.Notas[0].UfDoDestino);
        Assert.Contains("Venda para outro estado sem a UF do cliente: a nota 1 não tem como ser calculada.", sem.Avisos);
    }

    [Fact]
    public void Quem_esta_no_Simples_fica_com_o_CRT_do_Simples() =>
        Assert.Equal(1, Ler(string.Join('\n', Cabecalho, "1;5102;A;73239300;10;18"), RegimeVendedor.SimplesNacional).Notas[0].Crt);

    // Como o Excel entrega a coluna em porcentagem sem o sinal.
    [Fact]
    public void Aliquota_escrita_como_fracao_vira_porcentagem() =>
        Assert.Equal([18m, 7m], Ler(Cabecalho, "1;5102;A;73239300;10;0,18", "1;5102;B;10063021;10;0,07").Notas[0].Itens.Select(i => i.Icms));

    [Fact]
    public void Para_outro_estado_sem_a_aliquota_vale_a_interestadual() =>
        Assert.Equal(12m, Ler("Número;CFOP;Produto;Valor;UF destino", "1;6102;A;10;RJ").Notas[0].Itens[0].Icms);

    [Theory]
    [InlineData("UF emitente;Número;CFOP;Produto;Valor", "RJ;1;6102;A;10")]
    [InlineData("Tipo de documento;Número;CFOP;Produto;Valor", "NF-e;1;6102;A;10")]
    public void Coluna_parecida_nao_e_tomada_por_outra(string cabecalho, string linha)
    {
        var nota = Assert.Single(Ler(cabecalho, linha).Notas);

        Assert.Equal(("1", ""), (nota.Numero, nota.UfDoDestino));
    }

    // Dois fornecedores podem usar o mesmo número: o CNPJ, só em resumo, separa as notas.
    [Fact]
    public void Compras_com_o_mesmo_numero_de_fornecedores_diferentes_sao_duas_notas()
    {
        string[] linhas = ["Número;CFOP;CNPJ do fornecedor;Produto;Valor", "100;1102;11.111.111/0001-11;A;10", "100;1102;22.222.222/0001-22;B;20"];

        var notas = Ler(linhas).Notas;

        Assert.Equal([10m, 20m], notas.Select(n => n.Total));
        Assert.Equal(2, notas.Select(n => n.Identidade).Distinct().Count());
        Assert.All(notas, n => Assert.DoesNotContain("11111111", n.Identidade!, StringComparison.Ordinal));
        // A mesma planilha aberta de novo dá as mesmas notas, e elas contam uma vez só.
        Assert.Equal(notas.Select(n => n.Identidade), Ler(linhas).Notas.Select(n => n.Identidade));
    }

    // Sem itens e sem CNPJ, o total diferente é o que separa as duas.
    [Fact]
    public void So_com_o_total_o_mesmo_numero_com_outro_valor_e_outra_nota() =>
        Assert.Equal([150m, 90m], Ler("Nota;CFOP;Valor da nota", "10;1102;150,00", "10;1102;150,00", "10;1102;90,00").Notas.Select(n => n.Total));

    [Fact]
    public void Na_compra_a_UF_da_planilha_e_a_do_fornecedor()
    {
        var nota = Assert.Single(Ler("Número;CFOP;Produto;Valor;UF", "1;2102;A;10;MG").Notas);

        Assert.Equal((true, "MG", "SP", 12m), (nota.Entrada, nota.UfDoEmitente, nota.UfDoDestino, nota.Itens[0].Icms));
    }

    [Fact]
    public void Compra_de_outro_estado_sem_a_UF_do_fornecedor_fica_de_fora()
    {
        var r = Ler("Número;CFOP;Produto;Valor", "1;2102;A;10");

        Assert.Empty(r.Notas);
        Assert.Contains("Compra de outro estado sem a UF do fornecedor: a nota 1 ficou de fora.", r.Avisos);
    }

    // O regime da empresa não é o do fornecedor. Só o CSOSN diz que ele é do Simples.
    [Theory]
    [InlineData("00", 3)]
    [InlineData("102", 1)]
    public void Na_compra_o_regime_do_fornecedor_nao_e_o_da_empresa(string cst, int crt) =>
        Assert.Equal(crt, Ler(string.Join('\n', "Número;CFOP;Produto;Valor;CST", $"1;1102;A;10;{cst}"), RegimeVendedor.SimplesNacional).Notas[0].Crt);

    [Fact]
    public void Sem_a_coluna_da_data_o_relatorio_e_tratado_como_um_mes_e_isso_e_dito()
    {
        Assert.Contains("Sem a coluna da data: tratei tudo como um mês só.", Ler("Número;CFOP;Produto;Valor", "1;5102;A;10").Avisos);
        var comData = Ler("Data;Número;CFOP;Produto;Valor", "15/11/2026;1;5102;A;10");
        Assert.Equal(new DateOnly(2026, 11, 15), comData.Notas[0].Emissao);
        Assert.DoesNotContain("Sem a coluna da data: tratei tudo como um mês só.", comData.Avisos);
    }

    [Fact]
    public void Na_soma_do_mes_a_devolucao_abate_a_venda_e_a_transferencia_fica_de_fora()
    {
        // Arrange
        var lidas = Ler(Cabecalho, "1;5102;Panela;73239300;100,00;18", "2;1202;Panela;73239300;30,00;18", "3;5152;Panela;73239300;40,00;18", "4;1102;Arroz;10063021;50,00;7").Notas;

        // Act
        var separadas = NotasDoMes.Separar(lidas, new HashSet<string>());
        var mes = SomaDasNotas.Montar(separadas, null, RegimeVendedor.LucroPresumido, new Hipoteses(), Casos.Tabelas);

        // Assert
        Assert.All(lidas, n => Assert.True(n.DePlanilha));
        Assert.Equal((2, 1, 1), (separadas.Vendas.Count, separadas.Devolucoes.Count, separadas.Compras.Count));
        Assert.Equal((70m, 30m), (mes.Empresa.Grupos.Where(g => g.Area == Area.Vendas).Sum(g => g.Operacao.ValorDaOperacao), mes.Devolvido));
        Assert.Equal(50m, mes.Empresa.Grupos.Where(g => g.Area == Area.Compras).Sum(g => g.Operacao.ValorDaOperacao));
        Assert.All(mes.Empresa.Grupos, g => Assert.Equal("Planilha de notas", g.DeOnde));
    }

    private static LeituraDeNotas Abrir(string texto) =>
        PlanilhaDeNotas.Abrir(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(texto)), new(RegimeVendedor.LucroPresumido, "SP"), Casos.Tabelas);

    [Fact]
    public void Abre_o_arquivo_exportado()
    {
        var r = Abrir("Relatório de notas\nNúmero;CFOP;Produto;Valor\n1;5102;A;10\n");

        Assert.Equal(("", 10m), (r.Erro, Assert.Single(r.Notas).Total));
    }

    [Theory]
    [InlineData("Produto;Valor\nA;10\n", "Não achei a coluna do número da nota.")]
    [InlineData("<?xml version=\"1.0\"?><nfeProc xmlns=\"http://www.portalfiscal.inf.br/nfe\"><NFe /></nfeProc>", ErroDaPlanilha.Nota)]
    public void Arquivo_que_nao_serve_diz_por_que(string texto, string erro)
    {
        var r = Abrir(texto);

        Assert.Equal(erro, r.Erro);
        Assert.Empty(r.Notas);
    }

    [Fact]
    public void Nota_em_XML_junto_com_a_planilha_avisa_que_pode_contar_duas_vezes()
    {
        const string aviso = "As notas em XML e as da planilha não são comparadas entre si: a mesma nota nas duas conta duas vezes.";
        var daPlanilha = Ler(Cabecalho, "1;5102;Panela;73239300;100,00;18").Notas[0];
        IReadOnlyList<string> Avisos(params NotaFiscal[] notas) =>
            SomaDasNotas.Montar(NotasDoMes.Separar(notas, new HashSet<string>()), null, RegimeVendedor.LucroPresumido, new Hipoteses(), Casos.Tabelas).Avisos;

        Assert.DoesNotContain(aviso, Avisos(daPlanilha));
        Assert.Contains(aviso, Avisos(daPlanilha, LeitorDaNfe.Ler(XmlDeTeste.Arquivo(XmlDeTeste.Nota(XmlDeTeste.Item(), total: 600)))));
    }

    // Achados do AppSec: valor que arredonda para zero, UF que não existe e aviso sem teto.
    [Fact]
    public void Valor_que_arredonda_para_zero_fica_de_fora_e_nao_derruba_a_leitura()
    {
        var r = Ler("Número;CFOP;Produto;Valor;Valor do ICMS", "1;5102;A;0,001;1,00", "2;5102;B;10;1,00");

        Assert.Equal(["2"], r.Notas.Select(n => n.Numero));
        Assert.Contains("Linha 2: não entendi o valor \"0,001\" e ficou de fora.", r.Avisos);
    }

    [Theory]
    [InlineData("ZZ")]
    [InlineData("XX")]
    public void UF_que_nao_existe_vale_como_sem_UF(string uf)
    {
        var venda = Ler("Número;CFOP;Produto;Valor;UF", $"1;6102;A;10;{uf}");
        var compra = Ler("Número;CFOP;Produto;Valor;UF", $"1;2102;A;10;{uf}");

        Assert.Equal("", Assert.Single(venda.Notas).UfDoDestino);
        Assert.Empty(compra.Notas);
    }

    [Fact]
    public void Os_avisos_por_linha_tem_teto_e_o_texto_citado_e_cortado()
    {
        string[] linhas = ["Número;CFOP;Produto;Valor", $"1;{new string('x', 20_000)};A;10", .. Enumerable.Repeat(";5102;A;10", 500)];

        var avisos = Ler(linhas).Avisos;

        Assert.InRange(avisos.Count, 1, 55);
        Assert.Contains("E mais 451 avisos sobre linhas e notas.", avisos);
        Assert.All(avisos, a => Assert.InRange(a.Length, 1, 200));
    }

    [Fact]
    public void Texto_comprido_demais_nao_e_numero_de_nota()
    {
        var r = Ler("Número;CFOP;Produto;Valor", $"{new string('9', 200)};5102;A;10");

        Assert.Empty(r.Notas);
        Assert.Contains(r.Avisos, a => a.StartsWith("Linha 2:", StringComparison.Ordinal) && a.Length < 200);
    }

    // Achado do QA: sem o CST, a gasolina era somada às vendas com a alíquota cheia.
    [Fact]
    public void Combustivel_sem_o_CST_fica_fora_pelo_NCM_com_valor_e_motivo()
    {
        // Arrange
        var lidas = Ler(Cabecalho, "1;5656;Gasolina;27101259;100,00;18", "2;5656;Diesel;2710.19.21;200,00;18", "3;5656;Lubrificante;27101932;50,00;18").Notas;

        // Act
        var mes = SomaDasNotas.Montar(NotasDoMes.Separar(lidas, new HashSet<string>()), null, RegimeVendedor.LucroPresumido, new Hipoteses(), Casos.Tabelas);

        // Assert
        Assert.Equal(50m, mes.Empresa.Grupos.Sum(g => g.Operacao.ValorDaOperacao));
        var fora = Assert.Single(mes.Fora);
        Assert.Equal((300m, 2, "Combustível, com imposto cobrado uma vez só: o programa não calcula."), (fora.Valor, fora.Itens, fora.Motivo));
    }
}
