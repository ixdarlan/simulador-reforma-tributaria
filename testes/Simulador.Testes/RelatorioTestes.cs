using System.Globalization;
using System.Text;
using Simulador.Cli;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Testes;

public class RelatorioTestes
{
    private static Resultado Comparar(Operacao op, Hipoteses? h = null) => Comparador.Comparar(op, h ?? new(), Casos.Tabelas);

    [Fact]
    public void Pergunta_longa_nao_e_cortada_no_art()
    {
        var sem = Casos.Mercadoria() with { Produto = "33030010", Vendedor = RegimeVendedor.LucroReal };

        var (principal, apoio) = Textos.FraseEmDuas(Comparador.Comparar(sem, new(), Casos.Tabelas), new());

        Assert.EndsWith("art. 1º, I, b).", principal, StringComparison.Ordinal);
        Assert.StartsWith("Você fabrica", apoio, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("1.234,56", "1234.56")]
    [InlineData("1234,56", "1234.56")]
    [InlineData("R$ 1.000,00", "1000")]
    [InlineData("1.000", "1000")]
    [InlineData("1.234.567", "1234567")]
    [InlineData("10.5", "10.5")]
    [InlineData("18%", "18")]
    [InlineData("0,5", "0.5")]
    [InlineData("0.125", null)]
    [InlineData("1,000.00", null)]
    [InlineData("1.00.000", null)]
    [InlineData("abc", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Le_numero_digitado(string? texto, string? esperado) =>
        Assert.Equal(esperado is null ? null : decimal.Parse(esperado, CultureInfo.InvariantCulture), FormatoBr.Ler(texto));

    [Fact]
    public void Frase_quando_o_preco_sobe() => Assert.Equal(
        "Repassando todo o imposto, o preço vai de R$ 1.000,00 para R$ 1.002,78 em março de 2027. Em 2033, R$ 951,85 (projeção).",
        Textos.Frase(Comparar(Casos.Mercadoria()), new()));

    [Fact]
    public void Frase_segurando_o_preco()
    {
        var h = new Hipoteses { Preco = HipoteseDePreco.SegurarPreco };
        Assert.StartsWith("Mantendo o preço em R$ 1.000,00, sobram R$ 742,08 em março de 2027, e não R$ 744,15.", Textos.Frase(Comparar(Casos.Mercadoria(), h), h));
        // Projeção se diz projeção, segurando o preço ou não.
        Assert.StartsWith("Mantendo o preço em R$ 1.000,00, sobram R$ 781,80 em 2033 (projeção), e não R$ 744,15.", Textos.Frase(Comparar(Casos.Mercadoria(), h), h, "2033"));
    }

    [Fact]
    public void Frase_quando_o_preco_nao_muda() =>
        Assert.Equal("O preço não muda até 2033.", Textos.Frase(Comparar(Casos.DoSimples(AnexoSimples.I, 600_000, 0)), new()));

    /// <summary>A frase de cada exemplo está no documento gerado. Dividi-la em duas não pode mudar uma letra.</summary>
    [Fact]
    public void Frase_em_duas_junta_igual_a_de_hoje()
    {
        var documento = File.ReadAllText(Path.Combine(Repositorio.Raiz, "docs", "gerado", "exemplos.md"));
        var exemplos = Directory.GetFiles(Path.Combine(Repositorio.Raiz, "exemplos"), "*.json");
        Assert.Equal(17, exemplos.Length);
        foreach (var arquivo in exemplos)
        {
            var caso = ArquivoDeCaso.Ler(File.ReadAllText(arquivo), Casos.Tabelas)!;
            var r = Comparar(caso.Operacao, caso.Hipoteses);
            var (principal, apoio) = Textos.FraseEmDuas(r, caso.Hipoteses);
            var junta = apoio.Length > 0 ? $"{principal} {apoio}" : principal;
            Assert.Contains($"## {Path.GetFileNameWithoutExtension(arquivo)}\n\n{Textos.DescreverVenda(caso.Operacao)}.\n\n{junta}\n", documento);
            foreach (var p in r.Periodos.Select(p => p.Periodo))
            {
                var (resposta, fim) = Textos.FraseEmDuas(r, caso.Hipoteses, p);
                Assert.Equal(Textos.Frase(r, caso.Hipoteses, p), fim.Length > 0 ? $"{resposta} {fim}" : resposta);
                Assert.DoesNotContain(". Em 2033", resposta);
                Assert.True(fim.Length == 0 || (p != "2033" && fim.StartsWith("Em 2033, R$ ", StringComparison.Ordinal)), $"{arquivo}, {p}: {fim}");
            }
        }
    }

    [Fact]
    public void Memoria_mostra_a_conta_com_os_numeros()
    {
        var a = Comparar(Casos.Mercadoria()).Periodos.First(p => p.Periodo == "2027-03");
        Assert.Equal("744,15 × 10,4%", Textos.Conta(a.Memoria.Single(l => l.Id == "cbs")));
        Assert.Equal("(744,15 + 78,13) ÷ (1 − 18%)", Textos.Conta(a.Memoria.Single(l => l.Id == "baseVelha")));
    }

    [Fact]
    public void Toda_linha_de_memoria_se_escreve()
    {
        foreach (var op in new[]
        {
            Casos.Mercadoria() with { Classificacao = "200034", Comprador = TipoComprador.Governo, Hoje = new() { Icms = 18, ReducaoDaBase = 30, Ipi = 5, Fcp = 2 }, Papel = PapelDoVendedor.Fabrica },
            Casos.ParaBahia(), Casos.Servico(), Casos.DoSimples(AnexoSimples.III, 3_000_000, 0), Casos.Frete(), Casos.Aluguel(),
        })
        {
            var r = Comparar(op);
            Assert.All(r.Periodos.Append(r.Hoje).SelectMany(p => p.Memoria), l => Assert.DoesNotContain("{", Textos.Conta(l)));
        }
    }

    [Fact]
    public void Pontos_em_aberto_vem_do_maior_efeito_para_o_menor()
    {
        var op = Casos.Mercadoria();
        var pontos = Textos.Abertos(Comparar(op), op, new());
        Assert.Equal(["A4", "A9", "A1"], pontos.Select(p => p.Codigo));
        Assert.Equal("Com os outros cenários, o preço de 2033 vai de R$ 941,36 a R$ 961,45.", pontos[0].Efeito);
        // Com um período escolhido, vem antes o que pesa mais nele.
        Assert.Equal(["A9", "A4", "A1"], Textos.Abertos(Comparar(op), op, new(), "2027-03").Select(p => p.Codigo));
    }

    [Fact]
    public void Ponto_em_aberto_diz_quanto_muda_do_outro_jeito()
    {
        static void Diz(Operacao op, Hipoteses h, string ponto, string? periodo, string texto) =>
            Assert.Equal(texto, Textos.Abertos(Comparar(op, h), op, h, periodo).Single(p => p.Codigo == ponto).Efeito);
        var (mercadoria, servico, peixe, internet) = (Casos.Mercadoria(), Casos.Servico(), Casos.Peixe(), Casos.Internet());
        Diz(mercadoria, new(), "A9", "2027-03", "Se ficarem fora, o preço de março de 2027 cai R$ 17,15.");
        Diz(mercadoria, new() { NovosNaBaseDoIcmsEIss = false }, "A9", "2027-03", "Se entrarem, o preço de março de 2027 sobe R$ 17,15.");
        Diz(mercadoria, new(), "A1", null, "Se começar em janeiro, o preço de janeiro de 2027 sobe R$ 2,78.");
        Diz(mercadoria, new() { InicioDaCobranca = Hipoteses.Janeiro }, "A1", null, "Se começar em março, o preço de janeiro de 2027 cai R$ 2,78.");
        Diz(mercadoria, new() { Cenario = "teto" }, "A4", "2033", "Com os outros cenários, o preço de 2033 sobe no máximo R$ 20,09.");
        Diz(mercadoria, new() { Cenario = "mantida" }, "A4", "2033", "Com os outros cenários, o preço de 2033 cai no máximo R$ 20,09.");
        Diz(servico, new(), "A14", "2033", "Se sair, o preço de 2033 sobe R$ 2,34.");
        Diz(peixe, new(), "A31", "2033", "Com tributação integral, o preço de 2033 sobe R$ 207,70.");
        Diz(peixe with { Classificacao = "000001" }, new(), "A31", "2033", "Com alíquota zero, o preço de 2033 cai R$ 207,70.");
        Diz(internet, new(), "A32", "2033", "Sem ICMS nem ISS, o preço de 2033 sobe R$ 75,10.");
        Diz(internet with { SemIss = ServicoSemIss.Nenhum, Hoje = new() }, new(), "A32", "2033", "Com ICMS, o preço de 2033 cai R$ 75,10.");
        Diz(internet with { SemIss = null, Hoje = new() { Iss = 5 } }, new(), "A32", "2033", "Nos outros jeitos, o preço de 2033 vai de R$ 505,29 a R$ 580,39.");
    }

    [Fact]
    public void Segurando_o_preco_o_ponto_mexe_no_que_sobra()
    {
        var (op, h) = (Casos.Mercadoria(), new Hipoteses { Preco = HipoteseDePreco.SegurarPreco });
        var ponto = Textos.Abertos(Comparar(op, h), op, h, "2027-03")[0];
        Assert.StartsWith("Se ficarem fora, o que sobra em março de 2027 sobe R$ ", ponto.Efeito);
    }

    [Fact]
    public void Titulo_do_ponto_diz_o_imposto_da_venda()
    {
        static string Titulo(Operacao op) => Textos.Abertos(Comparar(op), op, new()).Single(p => p.Codigo == "A9").Titulo;
        Assert.Equal("CBS e IBS na base do ICMS estão em disputa", Titulo(Casos.Mercadoria()));
        Assert.Equal("CBS e IBS na base do ISS estão em disputa", Titulo(Casos.Servico()));
        Assert.Equal("CBS e IBS na base do ICMS estão em disputa", Titulo(Casos.Frete()));
    }

    [Theory]
    [InlineData("200003", "alíquota zero")]
    [InlineData("000001", "tributação integral")]
    [InlineData("200034", "outra tributação")]
    public void Ponto_do_file_diz_o_que_esta_em_uso(string classe, string uso)
    {
        var op = Casos.Peixe() with { Classificacao = classe };
        var ponto = Textos.Abertos(Comparar(op), op, new()).Single(p => p.Codigo == "A31");
        Assert.Equal("A alíquota zero deste peixe está em dúvida", ponto.Titulo);
        Assert.Equal($"A lei dá alíquota zero. A calculadora oficial ainda não aceita. Você está usando: {uso}.", ponto.Explicacao);
    }

    [Theory]
    [InlineData("03021400", "000001", "O desconto deste pescado está em dúvida", "A lei tira este pescado da cesta e dá 60% de desconto ao pescado in natura, sem dizer se ele entra. Você está usando: tributação integral.",
        "Com redução de 60%, o preço de 2033 cai R$ 124,63.")]
    [InlineData("03021400", "200036", "O desconto deste pescado está em dúvida", "A lei tira este pescado da cesta e dá 60% de desconto ao pescado in natura, sem dizer se ele entra. Você está usando: redução de 60%.",
        "Com tributação integral, o preço de 2033 sobe R$ 124,63.")]
    [InlineData("08023200", "000001", "O desconto desta fruta está em dúvida", "A lei dá 60% de desconto à fruta de casca rija regional, sem dizer quais são. Você está usando: tributação integral.",
        "Com redução de 60%, o preço de 2033 cai R$ 124,63.")]
    [InlineData("08023200", "200003", "O desconto desta fruta está em dúvida", "A lei dá 60% de desconto à fruta de casca rija regional, sem dizer quais são. Você está usando: outra tributação.",
        "Nos outros jeitos, o preço de 2033 sobe no máximo R$ 207,70.")]
    public void Ponto_do_desconto_que_a_lei_nao_deixa_claro(string ncm, string classe, string titulo, string explicacao, string efeito)
    {
        var op = Casos.Mercadoria() with { Produto = ncm, Classificacao = classe, Hoje = new() { Icms = 18, RegraDoPisCofins = "manual" } };
        var ponto = Textos.Abertos(Comparar(op), op, new(), "2033").Single(p => p.Codigo is "A33" or "A34");
        Assert.Equal((titulo, explicacao, efeito), (ponto.Titulo, ponto.Explicacao, ponto.Efeito));
    }

    [Theory]
    [InlineData(ServicoSemIss.Icms, "ICMS")]
    [InlineData(ServicoSemIss.Nenhum, "nem ICMS nem ISS")]
    [InlineData(null, "ISS")]
    public void Ponto_da_internet_diz_o_que_esta_em_uso(ServicoSemIss? paga, string uso)
    {
        var op = Casos.Internet() with { SemIss = paga };
        var ponto = Textos.Abertos(Comparar(op), op, new()).Single(p => p.Codigo == "A32");
        Assert.Equal("O ICMS na internet está em disputa", ponto.Titulo);
        Assert.Equal($"Os estados cobram. A Súmula 334 do STJ diz que não cabe no provedor de acesso. Você está usando: {uso}.", ponto.Explicacao);
    }

    [Fact]
    public void Csv_abre_no_Excel_e_marca_a_projecao()
    {
        var csv = Exportacao.Csv(Comparar(Casos.Mercadoria()));
        Assert.StartsWith("período;item;valor;unidade;situação\r\n", csv);
        Assert.Contains("2033;Preço final;951,85;R$;projeção\r\n", csv);
        Assert.Contains("mar–dez/2027;ICMS;180,50;R$;em disputa\r\n", csv);
    }

    [Fact]
    public void Csv_da_venda_leva_os_avisos_no_fim_sem_mudar_as_linhas_de_antes()
    {
        // Arrange
        var r = Comparar(Casos.Mercadoria());
        var avisos = new Aviso[] { new("a", "Um aviso; com \"aspas\"."), new("b", "=1+1") };

        // Act
        var sem = Exportacao.Csv(r with { Avisos = [] });
        var com = Exportacao.Csv(r with { Avisos = avisos });

        // Assert
        Assert.Equal(sem + "\r\n\"Um aviso; com \"\"aspas\"\".\"\r\n'=1+1\r\n", com);
    }

    [Fact]
    public void Caso_salvo_abre_igual()
    {
        foreach (var op in new[] { Casos.Mercadoria(), Casos.Servico(), Casos.DoSimples(AnexoSimples.II, 600_000, 50_000), Casos.ParaBahia() with { Produto = "22030000", CategoriaDoSeletivo = "cerveja" }, Casos.Frete(), Casos.Internet(), Casos.Aluguel() })
        {
            var caso = new Caso(op, new() { Cenario = "personalizado", CbsPersonalizada = 9.5m, IbsPersonalizado = 18, InicioDaCobranca = Hipoteses.Janeiro });
            Assert.Equal(caso, ArquivoDeCaso.Ler(ArquivoDeCaso.Escrever(caso), Casos.Tabelas));
        }
    }

    /// <summary>Quem não usa o campo novo grava o mesmo texto da versão 1.0.0.</summary>
    [Fact]
    public void Arquivo_so_cita_o_imposto_de_hoje_quando_nao_e_ISS()
    {
        static string Escrever(Operacao op) => ArquivoDeCaso.Escrever(new(op, new()));
        Assert.DoesNotContain("semIss", Escrever(Casos.Servico()));
        Assert.DoesNotContain("semIss", Escrever(Casos.Mercadoria()));
        Assert.Contains("\"semIss\": \"icms\"", Escrever(Casos.Frete()));
        Assert.Contains("\"semIss\": \"nenhum\"", Escrever(Casos.Aluguel()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("não é json")]
    [InlineData("{\"formato\":2}")]
    [InlineData("[1,2]")]
    [InlineData("null")]
    public void Arquivo_estragado_nao_abre(string json) => Assert.Null(ArquivoDeCaso.Ler(json, Casos.Tabelas));

    [Theory]
    [InlineData("\"valor\": \"1000\"", "\"valor\": 1000")]
    [InlineData("\"valor\": \"1000\"", "\"valor\": \"-5\"")]
    [InlineData("\"formato\": 1", "\"formato\": 2")]
    [InlineData("\"origem\": \"SP\"", "\"origem\": \"XX\"")]
    [InlineData("\"classificacao\": \"000001\"", "\"classificacao\": \"999999\"")]
    [InlineData("\"cenario\": \"cgibs\"", "\"cenario\": \"outro\"")]
    [InlineData("\"hoje\": {", "\"hoje\": null, \"x\": {")]
    [InlineData("\"tipo\": \"mercadoria\"", "\"tipo\": \"7\"")]
    public void Valor_que_o_programa_nao_aceita_nao_abre(string certo, string errado)
    {
        var json = ArquivoDeCaso.Escrever(new(Casos.Mercadoria(), new()));
        Assert.Contains(certo, json);
        Assert.Null(ArquivoDeCaso.Ler(json.Replace(certo, errado), Casos.Tabelas));
    }

    [Fact]
    public void Hipotese_trocada_diz_o_efeito_em_reais_na_venda_de_servico()
    {
        // Arrange
        var op = Casos.Servico();
        var h = new Hipoteses { NovosNaBaseDoIcmsEIss = false };
        var (agora, padrao) = (Comparar(op, h), Comparar(op, new()));

        // Act
        var usadas = Textos.HipotesesUsadas(h, x => Textos.EfeitoNaVenda(agora, Comparar(op, x), "2027-03"));

        // Assert
        var fora = Assert.Single(usadas, x => x.ForaDoPadrao).Texto;
        var diferenca = agora.Periodos.Single(p => p.Periodo == "2027-03").TotalTributos - padrao.Periodos.Single(p => p.Periodo == "2027-03").TotalTributos;
        Assert.NotEqual(0, diferenca);
        Assert.Contains($"imposto {FormatoBr.Reais(Math.Abs(diferenca))} a menos", fora);
        Assert.Equal(5, usadas.Count);
    }

    [Fact]
    public void Cenario_que_nao_muda_o_periodo_escolhido_diz_onde_muda()
    {
        // Arrange
        var op = Casos.Mercadoria();
        var h = new Hipoteses { Cenario = "teto" };
        var (agora, padrao) = (Comparar(op, h), Comparar(op, new()));

        // Act
        var texto = Textos.EfeitoNaVenda(agora, padrao, "2027-03");

        // Assert
        Assert.StartsWith("Não muda o valor em março a dezembro de 2027. Efeito em ", texto);
        var diferenca = agora.Periodos.Single(p => p.Periodo == "2033").TotalTributos - padrao.Periodos.Single(p => p.Periodo == "2033").TotalTributos;
        Assert.NotEqual(0, diferenca);
        Assert.Contains($"Efeito em 2033, contra o padrão: imposto {FormatoBr.Reais(Math.Abs(diferenca))} a ", texto);
    }

    [Fact]
    public void Cobranca_desde_janeiro_diz_o_efeito_em_janeiro_e_fevereiro()
    {
        // Arrange
        var op = Casos.Mercadoria();
        var (agora, padrao) = (Comparar(op, new() { InicioDaCobranca = Hipoteses.Janeiro }), Comparar(op, new()));

        // Act
        var texto = Textos.EfeitoNaVenda(agora, padrao, "2027");

        // Assert
        var diferenca = agora.Periodos.Single(p => p.Periodo == "2027").TotalTributos - padrao.Periodos.Single(p => p.Periodo == "2027-01").TotalTributos;
        Assert.NotEqual(0, diferenca);
        Assert.StartsWith($"Efeito em janeiro e fevereiro de 2027, contra o padrão: imposto {FormatoBr.Reais(Math.Abs(diferenca))} a ", texto);
    }

    [Fact]
    public void No_padrao_as_cinco_hipoteses_aparecem_e_nenhuma_e_destacada()
    {
        var usadas = Textos.HipotesesUsadas(new(), _ => throw new InvalidOperationException("Não há o que comparar."));

        Assert.Equal(5, usadas.Count);
        Assert.DoesNotContain(usadas, x => x.ForaDoPadrao);
    }

    [Fact]
    public void Pdf_tem_tres_paginas_acentos_e_projecao()
    {
        // Em CI sem Windows não há Segoe UI; a fonte do PDF vem sempre do sistema.
        var fontes = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        if (!File.Exists(Path.Combine(fontes, "segoeui.ttf")))
        {
            return;
        }
        var op = Casos.Mercadoria() with { Comprador = TipoComprador.LucroReal, CompradorRevende = true };
        var pdf = RelatorioPdf.Gerar(op, new(), Comparar(op), "2027-03", _ => Comparar(op), new("1.0.0", "2026-12-23", new(2026, 12, 23, 10, 0, 0)),
            File.ReadAllBytes(Path.Combine(fontes, "segoeui.ttf")), File.ReadAllBytes(Path.Combine(fontes, "seguisb.ttf")));
        Directory.CreateDirectory(Path.Combine(Repositorio.Raiz, "artefatos"));
        File.WriteAllBytes(Path.Combine(Repositorio.Raiz, "artefatos", "relatorio.pdf"), pdf);
        var texto = Encoding.Latin1.GetString(pdf);
        Assert.StartsWith("%PDF-1.7", texto);
        Assert.Contains("/Count 3", texto);
        var escrito = TextoDoPdf(pdf);
        Assert.Contains("ponto vazado é projeção", escrito);
        Assert.Contains("− ", escrito);
        Assert.Contains("Programa 1.0.0 · Tabelas de 2026-12-23", escrito);
        Assert.Contains("Créditos de quem compra", escrito);
        Assert.Contains("LC 87/1996, arts. 20 e 33. Lido em 25/12/2026.", escrito);
    }

    /// <summary>Lê de volta pelo mapa de caracteres, como faz um leitor de PDF.</summary>
    private static string TextoDoPdf(byte[] pdf)
    {
        var fluxos = new List<string>();
        var bruto = Encoding.Latin1.GetString(pdf);
        for (var i = bruto.IndexOf("stream\n", StringComparison.Ordinal); i >= 0; i = bruto.IndexOf("stream\n", i + 7, StringComparison.Ordinal))
        {
            if (bruto[i - 1] == 'd')
            {
                continue;
            }
            using var z = new System.IO.Compression.ZLibStream(new MemoryStream(pdf, i + 7, pdf.Length - i - 7), System.IO.Compression.CompressionMode.Decompress);
            var saida = new MemoryStream();
            z.CopyTo(saida);
            fluxos.Add(Encoding.Latin1.GetString(saida.ToArray()));
        }
        var mapas = fluxos.Where(f => f.StartsWith("/CIDInit", StringComparison.Ordinal))
            .Select(f => System.Text.RegularExpressions.Regex.Matches(f, "<(....)> <(....)>\n").ToDictionary(m => m.Groups[1].Value, m => (char)Convert.ToInt32(m.Groups[2].Value, 16))).ToList();
        var texto = new StringBuilder();
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(string.Concat(fluxos.Where(f => f.Contains(" Tj ET"))), "/F([12]) .*?<([0-9A-F]*)> Tj"))
        {
            var mapa = mapas[int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) - 1];
            texto.Append(string.Concat(m.Groups[2].Value.Chunk(4).Select(g => mapa[new string(g)]))).Append('\n');
        }
        return texto.ToString();
    }
}

public class ReguaTestes
{
    private static readonly Resultado R = Comparador.Comparar(Casos.Mercadoria(), new(), Casos.Tabelas);
    private static readonly ReguaNoPapel G = ReguaNoPapel.Montar(R, new(0, 20, 900, 192), 6);

    [Fact]
    public void Pontos_no_papel_somam_o_imposto()
    {
        Assert.Equal(R.Periodos.Select(p => (p.Periodo, p.TotalTributos)), G.Colunas.Select(c => (c.Periodo, c.Valor)));
        Assert.All(G.Colunas, c =>
        {
            var pontos = c.Faixas.Sum(f => f.Vazado ? f.Quadrados.Count / 2 : f.Quadrados.Count);
            Assert.InRange(pontos * G.ValorDoPonto!.Value - c.Valor, -2 * G.ValorDoPonto.Value, 2 * G.ValorDoPonto.Value);
        });
    }

    [Fact]
    public void Pontos_saem_do_chao_e_nao_passam_do_alto_nem_da_coluna()
    {
        Assert.All(G.Colunas, c =>
        {
            var todos = c.Faixas.SelectMany(f => f.Quadrados).ToList();
            Assert.Equal(212 - 1, todos.Max(q => q.Base), 6);
            Assert.True(todos.Min(q => q.Y) >= 20);
            Assert.All(todos, q => Assert.InRange(q.X + q.Largura / 2, c.Meio - 50, c.Meio + 50));
        });
        Assert.InRange(G.AlturaDeHoje, 20, 212);
    }

    [Fact]
    public void Vazado_segue_a_aliquota()
    {
        bool Vazado(string periodo, Camada camada) => G.Colunas.Single(b => b.Periodo == periodo).Faixas.Single(p => p.Camada == camada).Vazado;
        Assert.False(Vazado("2027-03", Camada.Cbs));
        Assert.True(Vazado("2028", Camada.Cbs));
        Assert.False(Vazado("2028", Camada.Ibs));
        Assert.True(Vazado("2029", Camada.Ibs));
        Assert.False(Vazado("2032", Camada.ImpostosDeHoje));
    }

    [Fact]
    public void Legenda_diz_ponto_vazado()
    {
        Assert.Equal("cada ponto vale R$ 2,00 · ponto vazado é projeção · linha tracejada é hoje", G.Legenda);
        var svg = Exportacao.ReguaSvg(R, "Venda");
        Assert.Contains(G.Legenda, svg);
        Assert.Contains("fill-rule=\"evenodd\"", svg);
        Assert.DoesNotContain("istrado", svg);
        Assert.DoesNotContain("Seletivo", svg);
    }

    [Fact]
    public void Sem_imposto_nenhum_nao_ha_pontos()
    {
        var zero = R with { Hoje = Zerar(R.Hoje), Periodos = [.. R.Periodos.Select(Zerar)] };
        var g = ReguaNoPapel.Montar(zero, new(0, 20, 900, 192), 6);
        Assert.All(g.Colunas, c => Assert.Empty(c.Faixas));
        Assert.Equal((null, "linha tracejada é hoje"), (g.ValorDoPonto, g.Legenda));
    }

    private static Apuracao Zerar(Apuracao a) => a with { PrecoFinal = a.PrecoLiquido, Tributos = new Dictionary<Tributo, decimal>() };
}

public class LinhaDeComandoTestes
{
    private static (int Codigo, string Saida) Rodar(params string[] args)
    {
        var saida = new StringWriter();
        return (Programa.Executar(args, saida, saida), saida.ToString());
    }

    private static string Exemplo(string nome) => Path.Combine(Repositorio.Raiz, "exemplos", nome);

    [Fact]
    public void Simular_mostra_o_preco_e_a_projecao()
    {
        var (codigo, saida) = Rodar("simular", Exemplo("mercadoria.json"));
        Assert.Equal(0, codigo);
        Assert.Contains("R$ 1.002,78", saida);
        Assert.Contains("projeção", saida);
    }

    [Fact]
    public void Simular_combustivel_explica_por_que_nao_calcula() => Assert.Contains("Combustíveis têm imposto por litro", Rodar("simular", Exemplo("combustivel.json")).Saida);

    [Fact]
    public void Json_e_valido() => System.Text.Json.JsonDocument.Parse(Rodar("simular", Exemplo("servico.json"), "--json").Saida).Dispose();

    [Fact]
    public void Verificar_passa_e_comando_errado_ou_arquivo_que_nao_existe_devolve_1()
    {
        Assert.Equal(0, Rodar("verificar", Repositorio.Raiz).Codigo);
        Assert.Equal(1, Rodar("nada").Codigo);
        Assert.Equal(1, Rodar("simular", "nao-existe.json").Codigo);
        Assert.Equal(1, Rodar("verificar", Path.GetTempPath()).Codigo);
    }

    [Fact]
    public void Documentos_gerados_estao_em_dia()
    {
        foreach (var (nome, conteudo) in Documentos.Gerar(Parametros.TabelasEmbutidas.Carregar(), Path.Combine(Repositorio.Raiz, "exemplos")))
        {
            var caminho = Path.Combine(Repositorio.Raiz, "docs", "gerado", nome);
            Assert.True(File.Exists(caminho) && File.ReadAllText(caminho) == conteudo, $"{nome}: rode `simulador tudo --saida docs/gerado`");
        }
    }
}
