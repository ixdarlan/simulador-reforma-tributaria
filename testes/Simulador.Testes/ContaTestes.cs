using System.Globalization;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.Testes;

/// <summary>Todo número do resultado tem uma linha com a conta e a lei dele.</summary>
public sealed class ContaTestes
{
    private static readonly TabelasEmbutidas Tabelas = TabelasEmbutidas.Carregar();

    public static TheoryData<string> Exemplos => [.. Directory.GetFiles(Path.Combine(Repositorio.Raiz, "exemplos"), "*.json").Select(a => Path.GetFileNameWithoutExtension(a))];

    private static Resultado DoExemplo(string exemplo)
    {
        var caso = ArquivoDeCaso.Ler(File.ReadAllText(Path.Combine(Repositorio.Raiz, "exemplos", exemplo + ".json")), Tabelas)!;
        return Comparador.Comparar(caso.Operacao, caso.Hipoteses, Tabelas);
    }

    private static Resultado Comparar(Operacao op) => Comparador.Comparar(op, new(), Casos.Tabelas);

    private static LinhaDeMemoria Linha(Resultado r, string periodo, string id) => Assert.Single(r.MemoriaDe(periodo), l => l.Id == id);

    private static string Escrita(Resultado r, string periodo, string id) => Linha(r, periodo, id) is var l ? $"{Textos.Conta(l)} = {Textos.Valor(l)}" : "";

    /// <summary>Quem refaz a conta em uma calculadora, com os números escritos, chega ao mesmo valor.</summary>
    [Theory]
    [MemberData(nameof(Exemplos))]
    public void Toda_conta_escrita_da_o_valor_dela(string exemplo)
    {
        var r = DoExemplo(exemplo);
        foreach (var periodo in r.Periodos.Select(p => p.Periodo).Prepend(CalculoHoje.Id))
        {
            foreach (var l in r.MemoriaDe(periodo).Where(l => l.Operandos.Count > 0))
            {
                var (conta, porque) = Textos.Conta(l).Split(", que é ") is var partes && partes.Length == 2 ? (partes[0], partes[1]) : (partes[0], null);
                var folga = l.Unidade == Operando.Real ? 0.0101m : 0.0051m;
                Assert.True(Math.Abs(Calcular(conta, l.Unidade) - l.Valor) <= folga, $"{exemplo}, {periodo}, {l.Titulo}: {Textos.Conta(l)} = {Textos.Valor(l)}");
                if (porque is not null)
                {
                    Assert.Equal(Calcular(conta.Split(" × ")[^1], Operando.Porcentagem), Calcular(porque, Operando.Porcentagem), 3);
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Exemplos))]
    public void Cada_imposto_tem_a_sua_linha(string exemplo)
    {
        var r = DoExemplo(exemplo);
        foreach (var a in r.Periodos.Prepend(r.Hoje))
        {
            Assert.All(a.Tributos, t => Assert.Equal(t.Value, Linha(r, a.Periodo, Memoria.IdDe(t.Key)).Valor));
            Assert.Equal(a.TotalTributos, Linha(r, a.Periodo, "total").Valor);
            var ids = r.MemoriaDe(a.Periodo).Select(l => l.Id).ToList();
            Assert.Equal(ids.Distinct(), ids);
        }
        foreach (var c in r.Custos.Where(c => c.Memoria.Count > 0))
        {
            Assert.Equal((c.Creditos, c.Custo), (Linha(r, c.Periodo, "creditos").Valor, Linha(r, c.Periodo, "custo").Valor));
        }
        Assert.All(r.Custos.Where(c => c.Memoria.Count == 0), c => Assert.Equal((0, c.PrecoPago), (c.Creditos, c.Custo)));
    }

    /// <summary>Sem poder tomar crédito, o custo é o preço final, e a conta dele já está lá.</summary>
    [Theory]
    [InlineData(TipoComprador.ConsumidorFinal, false)]
    [InlineData(TipoComprador.Governo, false)]
    [InlineData(TipoComprador.SimplesNacional, false)]
    [InlineData(TipoComprador.LucroReal, true)]
    [InlineData(TipoComprador.LucroPresumido, true)]
    public void Credito_so_entra_na_conta_de_quem_pode_tomar(TipoComprador comprador, bool entra) =>
        Assert.All(Comparar(Casos.Mercadoria() with { Comprador = comprador }).Custos, c => Assert.Equal(entra ? "creditos custo" : "", string.Join(' ', c.Memoria.Select(l => l.Id))));

    /// <summary>Na tabela, cada número diz quais linhas da conta são as dele, e é a soma delas.</summary>
    [Theory]
    [MemberData(nameof(Exemplos))]
    public void Toda_celula_da_tabela_e_a_soma_das_linhas_dela(string exemplo)
    {
        var r = DoExemplo(exemplo);
        string[] periodos = [CalculoHoje.Id, .. r.Periodos.Select(p => p.Periodo)];
        Assert.All(TabelaDoResultado.Montar(r).Linhas, linha =>
        {
            for (var c = 0; c < periodos.Length; c++)
            {
                var linhas = r.MemoriaDe(periodos[c]).Where(l => linha.Ids.Contains(l.Id)).ToList();
                Assert.Equal((periodos[c], linha.Valores[c] ?? 0), (periodos[c], linhas.Sum(l => l.Valor)));
                Assert.True(linha.Valores[c] is null || linhas.Count > 0, $"{linha.Titulo}, {periodos[c]}: sem conta");
            }
        });
    }

    [Fact]
    public void Conta_copiada_vai_do_preco_ao_custo_de_quem_compra()
    {
        var r = Comparar(Casos.Mercadoria() with { Comprador = TipoComprador.LucroReal, CompradorRevende = true });
        var texto = Exportacao.MemoriaEmTexto(r, "2027-03");
        Assert.StartsWith("Março a dezembro de 2027\r\n\r\nPreço líquido = o mesmo de hoje = 744,15 (", texto);
        Assert.EndsWith("Custo de quem compra = 1.002,78 − 258,63 = 744,15 (em disputa; Método do simulador)\r\n", texto);
        Assert.StartsWith("Hoje\r\n\r\nValor da operação = 1.000,00 = 1.000,00 (", Exportacao.MemoriaEmTexto(r, CalculoHoje.Id));
    }

    [Fact]
    public void Total_e_percentual_dizem_de_onde_sairam()
    {
        var r = Comparar(Casos.Mercadoria());
        Assert.Equal("180,00 + 13,53 + 62,32 = 255,85", Escrita(r, "hoje", "total"));
        Assert.Equal("255,85 ÷ 744,15 = 34,38%", Escrita(r, "hoje", "percentual"));
        Assert.Equal("77,39 + 0,37 + 0,37 + 180,50 = 258,63", Escrita(r, "2027-03", "total"));
        // No período de teste, o preço é o de hoje: o teste fica fora do total.
        Assert.Equal("180,00 + 13,53 + 62,32 = 255,85", Escrita(r, "2026", "total"));

        var semImposto = Comparar(Casos.Mercadoria() with { Classificacao = "200003", Hoje = new() { PisCofins = PisCofinsHoje.Zero } });
        Assert.Equal("nenhum imposto = 0,00", Escrita(semImposto, "2033", "total"));
        Assert.Equal("0,00 ÷ 1.000,00 = 0%", Escrita(semImposto, "2033", "percentual"));
    }

    [Fact]
    public void Credito_de_quem_compra_tem_conta()
    {
        var (revende, usa) = (Casos.Mercadoria() with { Comprador = TipoComprador.LucroReal, CompradorRevende = true }, Casos.Mercadoria() with { Comprador = TipoComprador.LucroReal });
        static void Diz(Operacao op, string periodo, string creditos, string custo)
        {
            var r = Comparar(op);
            Assert.Equal((creditos, custo), (Escrita(r, periodo, "creditos"), Escrita(r, periodo, "custo")));
        }
        Diz(revende, "hoje", "180,00 + (1.000,00 − 180,00) × 9,25% = 255,85", "1.000,00 − 255,85 = 744,15");
        Diz(revende, "2026", "180,00 + (1.000,00 − 180,00) × 9,25% = 255,85", "1.000,00 − 255,85 = 744,15");
        Diz(revende, "2027-03", "180,50 + 77,39 + 0,37 + 0,37 = 258,63", "1.002,78 − 258,63 = 744,15");
        Diz(usa, "hoje", "pelas regras de hoje, compra para uso próprio não dá crédito = 0,00", "1.000,00 = 1.000,00");
        Diz(usa, "2027-03", "77,39 + 0,37 + 0,37 = 78,13", "1.002,78 − 78,13 = 924,65");
        Diz(revende with { Classificacao = "200003" }, "2033", "esta venda não dá crédito = 0,00", "744,15 = 744,15");
        // Quem só usa a internet não recupera o ICMS, mas ele sai da base do PIS e da Cofins.
        Diz(Casos.Internet() with { Comprador = TipoComprador.LucroReal, CompradorRevende = true }, "hoje", "(500,00 − 90,00) × 9,25% = 37,92", "500,00 − 37,92 = 462,08");
        Diz(Casos.DoSimples(AnexoSimples.I, 600_000, 50_000) with { Valor = 10_000, Comprador = TipoComprador.LucroReal, CompradorRevende = true },
            "hoje", "240,86 + 10.000,00 × 9,25% = 1.165,86", "10.000,00 − 1.165,86 = 8.834,14");
    }

    [Fact]
    public void Credito_diz_a_lei_e_a_situacao()
    {
        static (Situacao, string) Lei(Operacao op, string periodo) =>
            Linha(Comparar(op), periodo, "creditos") is var l ? (l.Situacao, string.Join("; ", l.Fontes.Select(f => f.Norma))) : default;
        var revende = Casos.Mercadoria() with { Comprador = TipoComprador.LucroReal, CompradorRevende = true };
        Assert.Equal((Situacao.Informado, "LC 87/1996, arts. 20 e 33; Lei 10.637/2002; Lei 10.833/2003"), Lei(revende, "hoje"));
        Assert.Equal((Situacao.EmDisputa, "LC 87/1996, arts. 20 e 33; LC 214/2025, art. 47"), Lei(revende, "2027-03"));
        Assert.Equal((Situacao.Projecao, "LC 214/2025, art. 47"), Lei(revende, "2033"));
        Assert.Equal((Situacao.Oficial, "Lei 9.718/1998"), Lei(Casos.Servico() with { Comprador = TipoComprador.LucroPresumido }, "hoje"));
        Assert.Equal((Situacao.Oficial, "LC 123/2006; Lei 10.637/2002; Lei 10.833/2003"), Lei(Casos.DoSimples(AnexoSimples.I, 600_000, 50_000) with { Comprador = TipoComprador.LucroReal, CompradorRevende = true }, "hoje"));
        // O ICMS que não vira crédito também tem a lei que diz por quê.
        Assert.Equal((Situacao.Oficial, "LC 87/1996, arts. 20 e 33; Lei 10.637/2002; Lei 10.833/2003"), Lei(revende with { CompradorRevende = false }, "hoje"));
        Assert.Equal((Situacao.Oficial, "LC 87/1996, arts. 20 e 33; LC 214/2025, art. 47"), Lei(revende with { CompradorRevende = false }, "2027-03"));
    }

    [Fact]
    public void Venda_sem_conta_mostra_so_a_de_hoje()
    {
        var r = DoExemplo("combustivel");
        Assert.Empty(r.Periodos);
        Assert.Equal(r.Hoje.Memoria, r.MemoriaDe(CalculoHoje.Id));
    }

    // "(744,15 + 78,13) ÷ (1 − 18%)", como em uma calculadora. A conta de porcentagem sai em porcentagem.
    private static decimal Calcular(string conta, string unidade)
    {
        var (resto, i) = (conta.Replace(" ", ""), 0);
        var valor = Soma();
        Assert.Equal(resto.Length, i);
        return unidade == Operando.Porcentagem ? valor * 100 : valor;

        decimal Soma()
        {
            var total = Produto();
            while (i < resto.Length && resto[i] is '+' or '−')
            {
                total += resto[i++] == '+' ? Produto() : -Produto();
            }
            return total;
        }

        decimal Produto()
        {
            var total = Parte();
            while (i < resto.Length && resto[i] is '×' or '÷')
            {
                total = resto[i++] == '×' ? total * Parte() : total / Parte();
            }
            return total;
        }

        decimal Parte()
        {
            if (resto[i] == '(')
            {
                i++;
                var dentro = Soma();
                Assert.Equal(')', resto[i++]);
                return dentro;
            }
            var de = i;
            while (i < resto.Length && (char.IsDigit(resto[i]) || resto[i] is ',' or '.'))
            {
                i++;
            }
            var numero = decimal.Parse(resto[de..i].Replace(".", "").Replace(',', '.'), CultureInfo.InvariantCulture);
            if (i < resto.Length && resto[i] == '%')
            {
                i++;
                return numero / 100;
            }
            return numero;
        }
    }

    /// <summary>Colar no Excel não pode partir a célula: um tab no nome da dona vira espaço.</summary>
    [Fact]
    public void Conta_para_colar_nao_tem_tabulacao_vinda_do_nome()
    {
        // Arrange
        var titulo = "Cliente\tcom tab, Março de 2027";

        // Act
        var texto = Exportacao.MemoriaEmTexto(titulo, Enumerable.Empty<LinhaDeMemoria>());

        // Assert
        Assert.DoesNotContain('\t', texto);
        Assert.StartsWith("Cliente com tab, Março de 2027\r\n\r\n", texto);
    }
}
