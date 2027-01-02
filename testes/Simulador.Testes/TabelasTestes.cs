using System.Globalization;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Testes;

public sealed class VerificadorTestes : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("simulador").FullName;

    public void Dispose() => Directory.Delete(_pasta, true);

    private IReadOnlyList<string> Verificar(string arquivo, string json)
    {
        File.WriteAllText(Path.Combine(_pasta, "normas.json"), """{"normas":[{"id":"n","norma":"N","url":"https://exemplo.gov.br","lidoEm":"2026-12-23"}]}""");
        File.WriteAllText(Path.Combine(_pasta, arquivo), json);
        return VerificadorDeTabelas.Verificar(_pasta);
    }

    private static string P(string id, string de, string ate, string valor = "\"10.4\"", string fontes = "\"n\"") =>
        $$"""{"id":"{{id}}","valor":{{valor}},"de":"{{de}}","ate":"{{ate}}","situacao":"oficial","regra":"r","fontes":[{{fontes}}]}""";

    private IReadOnlyList<string> Parametros(params string[] p) => Verificar("transicao.json", $$"""{"parametros":[{{string.Join(',', p)}}]}""");

    [Fact]
    public void Recusa_parametro_sem_fonte() =>
        Assert.Equal(["cbs.2027-03: sem fonte"], Parametros(P("cbs.2027-03", "2027-03-01", "2027-12-31", fontes: "")));

    [Fact]
    public void Recusa_vigencias_que_se_sobrepoem() => Assert.Equal(["cbs: 2027-12-01 está em dois valores"],
        Parametros(P("cbs.2027-03", "2027-03-01", "2027-12-31"), P("cbs.2028", "2027-12-01", "2028-12-31")));

    [Fact]
    public void Recusa_buraco_na_vigencia() => Assert.Equal(["cbs: falta valor de 2028-01-01 a 2028-12-31"],
        Parametros(P("cbs.2027-03", "2027-03-01", "2027-12-31"), P("cbs.2029", "2029-01-01", "2033-12-31")));

    [Fact]
    public void Recusa_valor_que_nao_e_texto() =>
        Assert.Equal(["cbs.2027-03: valor deve ser texto"], Parametros(P("cbs.2027-03", "2027-03-01", "2027-12-31", valor: "10.4")));

    [Fact]
    public void Recusa_reparticao_que_nao_soma_100() => Assert.Equal(["simples I faixa 1: soma 99,90"],
        Verificar("simples.json", """{"periodos":[{"reparticao":{"I":[{"irpj":"5.5","icms":"94.4"}]}}]}"""));

    // O que a linha certa tem, com um pedaço trocado.
    private IReadOnlyList<string> Servico(string certo = "", string errado = "")
    {
        const string linha = """{"id":"frete","nbs":[{"codigo":"10501"}],"imposto":"icms","entreEstados":"interestadual","cumulativo":false,"telecomunicacao":false,"situacao":"oficial","explicacao":"Paga ICMS.","fontes":["n"]}""";
        Assert.Contains(certo, linha);
        return Verificar("servicos.json", $$"""{"servicos":[{{(certo.Length == 0 ? linha : linha.Replace(certo, errado))}}]}""");
    }

    [Fact]
    public void Aceita_servico_certo() => Assert.Empty(Servico());

    [Theory]
    [InlineData("\"icms\"", "\"iss\"", "imposto desconhecido")]
    [InlineData("\"interestadual\"", "\"metade\"", "alíquota entre estados desconhecida")]
    [InlineData("\"oficial\"", "\"certo\"", "situação desconhecida")]
    [InlineData("[\"n\"]", "[]", "sem fonte")]
    [InlineData("[\"n\"]", "[\"x\"]", "fonte desconhecida, x")]
    [InlineData("Paga ICMS.", "", "sem explicação")]
    [InlineData("\"10501\"", "\"1.0501\"", "código que não é só número, 1.0501")]
    [InlineData("[{\"codigo\":\"10501\"}]", "[]", "sem código")]
    public void Recusa_servico_errado(string certo, string errado, string problema) => Assert.Equal([$"servico frete: {problema}"], Servico(certo, errado));

    [Fact]
    public void Recusa_codigo_em_dois_servicos() => Assert.Equal(["servico b: 10501 já está em a"],
        Verificar("servicos.json", """{"servicos":[{"id":"a","nbs":[{"codigo":"10501"}],"imposto":"icms","situacao":"oficial","explicacao":"x","fontes":["n"]},{"id":"b","nbs":[{"codigo":"10501"}],"imposto":"nenhum","situacao":"oficial","explicacao":"x","fontes":["n"]}]}"""));

    [Fact]
    public void Tabelas_do_programa_e_congeladas_estao_certas()
    {
        Assert.Empty(VerificadorDeTabelas.Verificar(Path.Combine(Repositorio.Raiz, "dados", "parametros")));
        Assert.Empty(VerificadorDeTabelas.Verificar(Path.Combine(Repositorio.Raiz, "testes", "tabelas-congeladas", "2026-12-24")));
        Assert.Equal("2026-12-28", TabelasEmbutidas.Carregar().Versao);
    }

    /// <summary>A lista promete toda alíquota que o programa usa. Faixa que não muda de um período para o outro aparece uma vez.</summary>
    [Fact]
    public void Lista_de_aliquotas_tem_as_faixas_do_Simples()
    {
        var simples = Casos.Tabelas.Todos.Where(p => p.Assunto == "Simples Nacional").ToList();
        Assert.Equal(40, simples.Count);
        Assert.All(simples, p => Assert.NotEmpty(p.Fontes));
        Assert.Equal(simples.Count, simples.Select(p => p.Id).Distinct().Count());
        var primeira = Assert.Single(simples, p => p.Id.StartsWith("simples.I.1.", StringComparison.Ordinal));
        Assert.Equal((4m, new DateOnly(2026, 1, 1), new DateOnly(2033, 12, 31)), (primeira.Valor, primeira.De, primeira.Ate));
        Assert.Equal("Receita de 12 meses até R$ 180.000,00", primeira.Regra);
        Assert.Equal("Receita de 12 meses de R$ 180.000,01 a R$ 360.000,00. Deduz R$ 5.940,00", simples.First(p => p.Id.StartsWith("simples.I.2.", StringComparison.Ordinal)).Regra);
        Assert.Equal([19m, 18.9m, 19m], simples.Where(p => p.Id.StartsWith("simples.I.6.", StringComparison.Ordinal)).Select(p => p.Valor));
    }
}

public class ValoresDasTabelas
{
    private static decimal D(string texto) => decimal.Parse(texto, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("2026", "0.9", "0.1", "0", "100")]
    [InlineData("2027-01", "10.4", "0.1", "0", "100")]
    [InlineData("2027-03", "10.4", "0.05", "0.05", "100")]
    [InlineData("2028", "10.4", "0.05", "0.05", "100")]
    [InlineData("2029", "9.21", "1.585", "0.285", "90")]
    [InlineData("2032", "9.21", "6.34", "1.14", "60")]
    [InlineData("2033", "9.21", "15.85", "2.85", "0")]
    public void Aliquotas_do_cenario_padrao(string periodo, string cbs, string estado, string municipio, string fator)
    {
        var a = Casos.Tabelas.Aliquotas(Casos.Periodo(periodo), new Hipoteses());
        Assert.Equal([D(cbs), D(estado), D(municipio), D(fator)], [a.Cbs.Valor, a.IbsEstado.Valor, a.IbsMunicipio.Valor, a.FatorIcmsIss.Valor]);
    }

    [Theory]
    [InlineData("teto", "26.5")]
    [InlineData("cgibs", "27.91")]
    [InlineData("mantida", "29.2")]
    public void Soma_de_2033(string cenario, string soma)
    {
        var a = Casos.Tabelas.Aliquotas(Casos.Periodo("2033"), new Hipoteses { Cenario = cenario });
        Assert.Equal(D(soma), a.Cbs.Valor + a.IbsEstado.Valor + a.IbsMunicipio.Valor);
    }

    [Fact]
    public void Inicio_em_marco_da_nove_periodos() => Assert.Equal(
        ["2026", "2027-01", "2027-03", "2028", "2029", "2030", "2031", "2032", "2033"], Casos.Tabelas.Periodos(Hipoteses.Marco).Select(p => p.Id));

    [Fact]
    public void Inicio_em_janeiro_da_oito_periodos()
    {
        var periodos = Casos.Tabelas.Periodos(Hipoteses.Janeiro);
        Assert.Equal(8, periodos.Count);
        Assert.Equal(10.4m, Casos.Tabelas.Aliquotas(periodos[1], new Hipoteses()).Cbs.Valor);
    }

    [Fact]
    public void Cbs_de_2028_e_ibs_de_2029_em_diante_sao_projecao()
    {
        var a2028 = Casos.Tabelas.Aliquotas(Casos.Periodo("2028"), new Hipoteses());
        Assert.Equal((Situacao.Projecao, Situacao.Oficial), (a2028.Cbs.Situacao, a2028.IbsEstado.Situacao));
        Assert.Equal(Situacao.Projecao, Casos.Tabelas.Aliquotas(Casos.Periodo("2029"), new Hipoteses()).IbsEstado.Situacao);
    }

    [Fact]
    public void Icms_do_estado_entra_como_informado() => Assert.All(Casos.Tabelas.Estados, uf => Assert.Equal(Situacao.Informado, Casos.Tabelas.IcmsInterno(uf).Situacao));

    [Theory]
    [InlineData("SP", "BA", false, "7")]
    [InlineData("SP", "ES", false, "7")]
    [InlineData("SP", "MG", false, "12")]
    [InlineData("BA", "SP", false, "12")]
    [InlineData("SP", "BA", true, "4")]
    public void Icms_interestadual(string origem, string destino, bool importado, string esperada) =>
        Assert.Equal(D(esperada), Casos.Tabelas.IcmsInterestadual(origem, destino, importado));

    [Theory]
    [InlineData("000001", "0", "0")]
    [InlineData("200003", "100", "100")]
    [InlineData("200025", "100", "60")]
    [InlineData("200028", "60", "60")]
    [InlineData("200047", "40", "40")]
    [InlineData("200052", "30", "30")]
    public void Reducao_por_classificacao(string codigo, string cbs, string ibs)
    {
        var c = Casos.Tabelas.Classificacao(codigo);
        Assert.Equal((D(cbs), D(ibs)), (c.ReducaoCbs, c.ReducaoIbs));
    }

    [Fact]
    public void Bares_e_hoteis_nao_dao_credito()
    {
        Assert.False(Casos.Tabelas.Classificacao("200047").DaCreditoAoComprador);
        Assert.False(Casos.Tabelas.Classificacao("200048").DaCreditoAoComprador);
        Assert.True(Casos.Tabelas.Classificacao("200028").DaCreditoAoComprador);
    }

    [Fact]
    public void Toda_classificacao_sem_conta_diz_o_motivo() =>
        Assert.All(Casos.Tabelas.Classificacoes.Where(c => !c.TemConta), c => Assert.False(string.IsNullOrWhiteSpace(c.MotivoSemConta)));
}

public class BuscaTestes
{
    private static readonly BuscaDeProdutos Busca = Casos.Tabelas.Busca;

    [Fact]
    public void Arroz_traz_a_cesta_basica() =>
        Assert.Contains(Busca.Buscar("arroz"), p => p.CodigoFormatado.StartsWith("1006.30", StringComparison.Ordinal) && p.Classificacao.Codigo == "200003");

    [Theory]
    [InlineData("2203.00.00")]
    [InlineData("22030000")]
    public void Codigo_com_ou_sem_ponto_traz_cerveja(string texto) => Assert.Equal(4.2m, Busca.Buscar(texto)[0].Seletivo!.Aliquota!.Valor);

    [Fact]
    public void Acha_sem_acento() => Assert.Contains(Busca.Buscar("feijao"), p => p.Nome.Contains("eijão"));

    [Theory]
    [InlineData("xyzxyz")]
    [InlineData("")]
    [InlineData("  ")]
    public void Sem_resultado_devolve_lista_vazia(string texto) => Assert.Empty(Busca.Buscar(texto));

    [Fact]
    public void Vinho_do_porto_e_vinho_comum_sao_opcoes_do_mesmo_codigo()
    {
        var aliquotas = Casos.Tabelas.OpcoesDoSeletivo("22042100").Select(o => o.Aliquota!.Valor);
        Assert.Equal([8m, 16m], aliquotas);
    }

    [Theory]
    [InlineData("gasolina de aviação", "620001")]
    [InlineData("diesel", "620001")]
    [InlineData("medicamento", "200032")]
    [InlineData("restaurante", "200047")]
    [InlineData("hotel", "200048")]
    [InlineData("ensino fundamental", "200028")]
    [InlineData("trator rodoviario", "000001")]
    [InlineData("aluguel de imóvel", "200027")]
    [InlineData("construção de edificações", "200046")]
    [InlineData("revista", "410008")]
    public void Tributacao_principal(string texto, string classe) => Assert.Equal(classe, Busca.Buscar(texto)[0].Classificacao.Codigo);

    [Theory]
    [InlineData("notebook")]
    [InlineData("carro")]
    [InlineData("celular")]
    [InlineData("geladeira")]
    [InlineData("dentista")]
    [InlineData("advogado")]
    [InlineData("refrigerante")]
    [InlineData("escola")]
    [InlineData("frete")]
    [InlineData("internet")]
    [InlineData("aluguel de carro")]
    [InlineData("passagem aérea")]
    public void Nome_do_dia_a_dia_acha_alguma_coisa(string texto) => Assert.NotEmpty(Busca.Buscar(texto));

    [Fact]
    public void Aluguel_traz_imovel() => Assert.Contains(Busca.Buscar("aluguel"), p => p is { Codigo: "11002", Classificacao.Codigo: "200027" });

    /// <summary>O nome do dia a dia não esconde quem digita o nome oficial.</summary>
    [Fact]
    public void Direito_de_passagem_nao_vira_passageiro() => Assert.Equal("110011210", Busca.Buscar("direito de passagem")[0].Codigo);

    /// <summary>O grupo sai da busca quando a regra passa a olhar mais dígitos. Quem já tinha salvado continua com o nome.</summary>
    [Theory]
    [InlineData("0302", "200003")]
    [InlineData("10402", "000001")]
    public void Codigo_de_grupo_salvo_continua_com_nome(string codigo, string classe)
    {
        Assert.DoesNotContain(Busca.Buscar(codigo, 50), p => p.Codigo == codigo);
        Assert.Equal(classe, Busca.PorCodigo(codigo, null)?.Classificacao.Codigo);
    }

    [Fact]
    public void Cerveja_vem_no_comeco() => Assert.Contains(Busca.Buscar("cerveja", 2), p => p.Codigo == "22030000");

    [Fact]
    public void Cigarro_nao_vira_outro_produto_de_fumo() => Assert.Equal("cigarro", Assert.Single(Casos.Tabelas.OpcoesDoSeletivo("24022000")).Id);
}

/// <summary>Quem mede tempo roda sozinho, depois dos outros: com oito testes ao mesmo tempo, o relógio mede os vizinhos.</summary>
[CollectionDefinition(nameof(Sozinho), DisableParallelization = true)]
public class Sozinho;

[Collection(nameof(Sozinho))]
public class TempoDaBuscaTestes
{
    /// <summary>Vale a mais rápida de dez.</summary>
    [Fact]
    public void Responde_em_menos_de_50_ms()
    {
        var busca = Casos.Tabelas.Busca;
        busca.Buscar("leite");
        var tempos = Enumerable.Range(0, 10).Select(_ =>
        {
            var relogio = System.Diagnostics.Stopwatch.StartNew();
            busca.Buscar("leite em po");
            return relogio.Elapsed.TotalMilliseconds;
        });
        Assert.InRange(tempos.Min(), 0, 50);
    }
}
