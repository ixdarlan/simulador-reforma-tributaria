using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Testes;

/// <summary>O saldo credor não é dinheiro no mês: fica fora da sobra e aparece ao lado. O arquivo mantém o que já saía.</summary>
public class SobraECaixaTestes
{
    private const string NaTela = ", sem o saldo credor (como na tela)";
    private static readonly Hipoteses H = new();

    /// <summary>Compra muito mais do que vende: o crédito passa do débito.</summary>
    private static readonly DadosDaEmpresa ComSaldo = Loja.Presumido with { Grupos = [Loja.Venda(1_000), Loja.Mercadoria(60_000)] };

    private static ContasDaEmpresa Contas(DadosDaEmpresa e) => new(e, H, Casos.Tabelas);

    private static PaginaDaEmpresa Pagina(string qual, ContasDaEmpresa c) => qual switch
    {
        "visao" => PaginasDaEmpresa.VisaoGeral(c, "2027-03"),
        "caixa" => PaginasDaEmpresa.Caixa(c, "2027-03"),
        "resultado" => PaginasDaEmpresa.Resultado(c, "2027-03"),
        _ => PaginasDaEmpresa.Transicao(c, "2027-03"),
    };

    private static string N(decimal valor) => FormatoBr.Numero(valor);

    private static decimal Ler(string texto) => FormatoBr.Ler(texto.Replace('−', '-'))!.Value;

    [Theory]
    [InlineData(RegimeVendedor.LucroPresumido, "ICMS: ", true)]
    [InlineData(RegimeVendedor.LucroPresumido, "240 parcelas mensais", true)]
    [InlineData(RegimeVendedor.LucroPresumido, "até 180 dias, ou menos em alguns casos", true)]
    [InlineData(RegimeVendedor.LucroPresumido, "em até 5 anos", true)]
    [InlineData(RegimeVendedor.LucroPresumido, "PIS e Cofins: ", false)]
    [InlineData(RegimeVendedor.LucroReal, "PIS e Cofins: abatem os próximos meses", true)]
    [InlineData(RegimeVendedor.LucroPresumido, "no DAS no mesmo ano", false)]
    public void O_prazo_de_uso_sai_so_dos_tributos_que_tem_saldo(RegimeVendedor regime, string trecho, bool sai)
    {
        // Act
        var avisos = PaginasDaEmpresa.Avisos(Contas(ComSaldo with { Regime = regime }));

        // Assert
        Assert.Equal(sai, avisos.Any(a => a.Contains(trecho, StringComparison.Ordinal)));
    }

    [Fact]
    public void Por_fora_do_DAS_o_aviso_diz_o_que_a_devolucao_custa_e_nao_fala_do_ICMS()
    {
        // Act
        var texto = string.Join(' ', PaginasDaEmpresa.Avisos(Contas(Loja.NoSimples with { PorForaDoDas = true, Grupos = ComSaldo.Grupos })));

        // Assert
        Assert.Contains("no DAS no mesmo ano nem no seguinte", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("ICMS: ", texto, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("fiscal")]
    [InlineData("caixa")]
    [InlineData("visao")]
    public void Quem_ja_diz_do_saldo_tambem_leva_o_prazo(string qual)
    {
        // Arrange
        var c = Contas(ComSaldo);
        var pagina = qual == "fiscal" ? PaginasDaEmpresa.Fiscal(c, "2027-03") : Pagina(qual, c);

        // Assert
        Assert.Contains("240 parcelas", pagina.Limite, StringComparison.Ordinal);
    }

    [Fact]
    public void Sem_saldo_credor_nao_ha_prazo() =>
        Assert.DoesNotContain(PaginasDaEmpresa.Avisos(Contas(Loja.Presumido)), a => a.Contains("240 parcelas", StringComparison.Ordinal) || a.Contains("180 dias", StringComparison.Ordinal));

    // O caso do Especialista Fiscal: com o saldo somado, daria 1,00.
    [Fact]
    public void O_empate_conta_so_o_dinheiro_do_mes() => Assert.Equal(1.03m, Reajuste.Fator(1_000, 800, [new(100, 130, Situacao.Oficial)], 230));

    // O tributo que ainda tem crédito sobrando no empate não entra na conta: o outro responde sozinho.
    [Fact]
    public void No_empate_cada_tributo_abate_so_o_seu() =>
        Assert.Equal(1.25m, Reajuste.Fator(1_000, 500, [new(200, 100, Situacao.Oficial), new(10, 50, Situacao.Oficial)], 600));

    [Fact]
    public void Nas_vendas_que_empatam_o_dinheiro_volta_a_ser_o_de_hoje()
    {
        // Arrange: compra mais do que vende, e sobra crédito em algum tributo.
        var loja = Loja.Presumido with { Grupos = [Loja.Venda(10_000), Loja.Mercadoria(12_000)] };
        var r = CalculoDaEmpresa.Calcular(loja, H, Casos.Tabelas);

        // Act
        var empate = Reajuste.Empate(loja, H, Casos.Tabelas);

        // Assert
        Assert.Contains(r.Periodos.Prepend(r.Hoje), m => m.SaldoCredor > 0);
        Assert.All(empate.Zip(r.Periodos), x =>
        {
            var (e, m) = x;
            var fator = e.Vendas / m.Vendas;
            var dinheiro = e.Vendas - m.Compras - m.Impostos.Values.Sum(i => Math.Max(0, fator * i.Debito - i.Credito));
            Assert.InRange(dinheiro - r.Hoje.Sobra, -0.05m, 0.05m);
        });
    }

    [Theory]
    [InlineData(60_000, true)]
    [InlineData(500, false)]
    public void O_aviso_diz_que_o_empate_nao_conta_o_saldo(int compra, bool diz)
    {
        // Arrange
        var loja = Loja.Presumido with { Grupos = [Loja.Venda(1_000), Loja.Mercadoria(compra)] };

        // Act
        var avisos = PaginasDaEmpresa.Avisos(Contas(loja));

        // Assert
        Assert.Equal(diz, avisos.Any(a => a.Contains("\"Vendas que empatam no caixa\"", StringComparison.Ordinal)));
    }

    // Com compra de 975,00 para venda de 1.000,00, a conta da tela não tem saldo, e o volume de empate tem.
    [Theory]
    [InlineData("visao", 975, true)]
    [InlineData("transicao", 975, true)]
    [InlineData("visao", 500, false)]
    public void Saldo_que_so_existe_no_volume_de_empate_e_avisado(string qual, int compra, bool diz)
    {
        // Arrange
        var c = Contas(Loja.Presumido with { Grupos = [Loja.Venda(1_000), Loja.Mercadoria(compra)] });

        // Act
        var pagina = Pagina(qual, c);

        // Assert
        Assert.DoesNotContain(c.Resultado.Periodos, m => m.SaldoCredor > 0);
        Assert.Equal(diz, pagina.Avisos.Any(a => a.StartsWith("\"Vendas que empatam no caixa\" não conta o saldo credor", StringComparison.Ordinal)));
    }

    // Repassando tudo não sobra saldo; mantendo o preço de hoje, sobra, e é esse número que a frase cita.
    [Theory]
    [InlineData(1_000, true)]
    [InlineData(500, false)]
    public void A_sobra_mantendo_o_preco_diz_que_nao_conta_o_saldo(int compra, bool diz)
    {
        var c = Contas(Loja.Presumido with { Grupos = [Loja.Venda(1_000), Loja.Mercadoria(compra)] });

        var complemento = PaginasDaEmpresa.VisaoGeral(c, "2027-03").Complemento;

        Assert.Contains("Mantendo o de hoje", complemento, StringComparison.Ordinal);
        Assert.Equal(diz, complemento.Contains("não conta o saldo credor", StringComparison.Ordinal));
    }

    [Fact]
    public void A_sobra_nao_soma_o_saldo_credor()
    {
        // Arrange
        var c = Contas(ComSaldo);

        // Act
        var m = c.Mes("2027-03");

        // Assert
        Assert.True(m.SaldoCredor > 0);
        Assert.Equal(m.Vendas - m.Compras - m.ARecolher, m.Sobra);
        Assert.Equal(m.Sobra, m.Valor("sobra"));
    }

    [Theory]
    [InlineData("visao", "Resultado")]
    [InlineData("caixa", "Fica")]
    [InlineData("resultado", "Sobra do mês")]
    [InlineData("todos", "Sobra")]
    public void Na_tela_a_sobra_e_sem_o_saldo_e_ele_tem_linha_propria(string qual, string linha)
    {
        // Arrange
        var c = Contas(ComSaldo);
        var m = c.Mes("2027-03");

        // Act
        var tabela = Pagina(qual, c).Tabela;

        // Assert
        var coluna = qual switch { "resultado" or "visao" or "caixa" => 1, _ => 1 + c.Resultado.Periodos.ToList().FindIndex(p => p.Periodo == "2027-03") };
        Assert.Equal(N(m.Sobra), tabela.Linhas.Single(l => l.Titulo == linha).Celulas[coluna].Texto);
        Assert.Contains(tabela.Linhas, l => l.Titulo.Contains("aldo credor", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("visao", "Resultado")]
    [InlineData("caixa", "Fica")]
    [InlineData("resultado", "Sobra do mês")]
    [InlineData("todos", "Sobra")]
    public void No_arquivo_a_sobra_de_sempre_fica_e_a_da_tela_vai_para_o_fim(string qual, string linha)
    {
        // Arrange
        var c = Contas(ComSaldo);
        var m = c.Mes("2027-03");

        // Act
        var pagina = Pagina(qual, c);
        var arquivo = pagina.DoArquivo!;

        // Assert
        var coluna = qual switch { "resultado" or "visao" or "caixa" => 1, _ => 1 + c.Resultado.Periodos.ToList().FindIndex(p => p.Periodo == "2027-03") };
        var antiga = arquivo.Linhas.Single(l => l.Titulo == linha);
        var nova = arquivo.Linhas.Single(l => l.Titulo == linha + NaTela);
        Assert.Equal(N(m.Sobra + m.SaldoCredor), antiga.Celulas[coluna].Texto);
        Assert.Equal(N(m.Sobra), nova.Celulas[coluna].Texto);
        Assert.True(arquivo.Linhas.ToList().IndexOf(nova) > arquivo.Linhas.ToList().IndexOf(antiga));
    }

    [Theory]
    [InlineData("visao")]
    [InlineData("caixa")]
    [InlineData("resultado")]
    [InlineData("todos")]
    public void Sem_saldo_credor_o_arquivo_e_a_tela_nao_mudam(string qual)
    {
        // Act
        var pagina = Pagina(qual, Contas(Loja.Presumido));

        // Assert
        Assert.Null(pagina.DoArquivo);
        Assert.DoesNotContain(pagina.Tabela.Linhas, l => l.Titulo.Contains("aldo credor", StringComparison.Ordinal));
    }

    [Fact]
    public void No_arquivo_de_todos_os_periodos_a_sobra_de_sempre_fica_e_as_novas_vao_para_o_fim()
    {
        // Arrange
        var c = Contas(ComSaldo);

        // Act
        var linhas = PaginasDaEmpresa.TransicaoEmCsv(c, "2.8.0", "27/12/2026").Split("\r\n");

        // Assert
        static string Csv(decimal v) => FormatoBr.Numero(v).Replace(".", "", StringComparison.Ordinal).Replace('−', '-');
        var antiga = Array.FindIndex(linhas, l => l.StartsWith("Sobra;", StringComparison.Ordinal));
        var saldo = Array.FindIndex(linhas, l => l.StartsWith("Saldo credor;", StringComparison.Ordinal));
        var nova = Array.FindIndex(linhas, l => l.StartsWith("Sobra" + NaTela + ";", StringComparison.Ordinal));
        Assert.True(antiga < saldo && saldo < nova);
        Assert.Equal(Csv(c.Hoje.Sobra + c.Hoje.SaldoCredor), linhas[antiga].Split(';')[1]);
        Assert.Equal(Csv(c.Hoje.Sobra), linhas[nova].Split(';')[1]);
    }

    [Fact]
    public void O_resultado_fecha_com_a_linha_do_credito_que_nao_virou_dinheiro()
    {
        // Act
        var tabela = PaginasDaEmpresa.Resultado(Contas(ComSaldo), "2027-03").Tabela;

        // Assert
        decimal Valor(string titulo) => Ler(tabela.Linhas.Single(l => l.Titulo == titulo).Celulas[1].Texto);
        var partes = tabela.Linhas.SkipWhile(l => l.Titulo != "Venda sem impostos").Skip(1).TakeWhile(l => l.Titulo != "Sobra do mês").Sum(l => Ler(l.Celulas[1].Texto));
        Assert.Equal(Valor("Sobra do mês"), Valor("Venda sem impostos") + partes);
    }
}
