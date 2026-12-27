using Simulador.Empresa.Notas;
using Simulador.Empresa.Planilha;
using Simulador.Motor;

namespace Simulador.Testes.Notas;

public class PlanilhaDeNotasTestes
{
    private const string Cabecalho = "Número;CFOP;Produto;NCM;Valor;Alíquota ICMS";

    private static LeituraDeNotas Ler(string csv, RegimeVendedor regime = RegimeVendedor.LucroPresumido) =>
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
}
