using System.Diagnostics;
using System.Text;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Sped;

namespace Simulador.Testes.Sped;

public class EcdTestes
{
    private static readonly GeradorDeEcd G = GeradorDeEcd.Exemplo;
    private static readonly ClassificadorDeContas Classificador = new(PlanoReferencial.Carregar());
    private static readonly string Guardada = Path.Combine(Repositorio.Raiz, "exemplos", "sped", "ecd-exemplo.txt");

    private static Ecd Ler(GeradorDeEcd g) => LeitorDaEcd.Ler(g.Arquivo());

    private static string Erro(string texto) => Assert.Throws<ErroDoSped>(() => LeitorDaEcd.Ler(new MemoryStream(Encoding.Latin1.GetBytes(texto)))).Message;

    private static Rascunho Montar(GeradorDeEcd g, params (string, decimal)[] respostas) =>
        RascunhoDaEmpresa.Montar(new ArquivosLidos { Ecd = Ler(g) }, respostas.ToDictionary(r => r.Item1, r => r.Item2), new(), Casos.Tabelas, Classificador);

    [Fact]
    public void Balancete_do_exemplo_fecha()
    {
        Assert.Equal(46, G.Contas.Count);
        Assert.Equal((5_511_496, 5_511_496), (G.Contas.Sum(c => c.Debitos), G.Contas.Sum(c => c.Creditos)));
        Assert.Equal(0, G.Contas.Sum(c => c.Inicio));
        Assert.Equal(-12_252, G.Contas.Where(c => c.DeResultado).Sum(c => c.Fim));
    }

    /// <summary>Para gravar de novo depois de mudar o gerador: GRAVAR_EXEMPLOS=1.</summary>
    [Fact]
    public void Arquivo_guardado_e_igual_ao_gerado()
    {
        if (Environment.GetEnvironmentVariable("GRAVAR_EXEMPLOS") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Guardada)!);
            File.WriteAllBytes(Guardada, G.Bytes());
        }
        Assert.Equal(G.Bytes(), File.ReadAllBytes(Guardada));
    }

    [Fact]
    public void Exemplo_se_le_inteiro()
    {
        var e = Ler(G);
        Assert.Equal(("Empresa de exemplo", "11222333000181", "SP", 12, 2, true), (e.Nome, e.Cnpj, e.Uf, e.Meses, e.PlanoReferencial, e.TemResultado));
        Assert.Empty(e.Avisos);
        Assert.Equal(46, e.Contas.Count);
        ContaDaEcd C(string nome) => e.Contas.Single(c => c.Nome == nome);
        Assert.Equal((90_000m, 100_000m), (C("Clientes").SaldoInicial, C("Clientes").SaldoFinal));
        Assert.Equal(-1_200_000m, C("Revenda de mercadorias").Resultado);
        Assert.Equal(129_600m, C("ICMS a recuperar").Debitos);
        Assert.Equal(0, e.Contas.Sum(c => c.SaldoFinal));
        Assert.Equal(-12_252m, e.Contas.Sum(c => c.Resultado));
    }

    /// <summary>O que entrou no estoque e não saiu também foi comprado: 12.000 no ano são 1.000 por mês.</summary>
    [Fact]
    public void Estoque_que_cresce_e_compra()
    {
        var maior = G with { Contas = [.. G.Contas.Select(c => c.Nome == "Mercadorias para revenda" ? c with { Debitos = c.Debitos + 12_000 } : c)] };
        decimal Compras(GeradorDeEcd g) => Montar(g).Empresa.Grupos.Where(x => x.Area == Area.Compras).Sum(x => x.Operacao.Valor);
        Assert.Equal(Compras(G) + 1_000, Compras(maior));
    }

    [Fact]
    public void Duas_apuracoes_somam_o_ano() => Assert.Equal(-1_200_000m, Ler(G with { DuasApuracoes = true }).Contas.Single(c => c.Codigo == "3.1.01").Resultado);

    [Fact]
    public void Centros_de_custo_da_mesma_conta_somam()
    {
        var texto = G.Texto().Replace("|I155|1.1.01||5000,00|D|1000,00|1000,00|5000,00|D|", "|I155|1.1.01|A|2000,00|D|400,00|400,00|2000,00|D|\r\n|I155|1.1.01|B|3000,00|D|600,00|600,00|3000,00|D|");
        var caixa = LeitorDaEcd.Ler(new MemoryStream(Encoding.Latin1.GetBytes(texto))).Contas.Single(c => c.Nome == "Caixa");
        Assert.Equal((5_000m, 12_000m, 5_000m), (caixa.SaldoInicial, caixa.Debitos, caixa.SaldoFinal));
    }

    [Theory]
    [InlineData("LECD", TipoDeArquivo.Ecd)]
    [InlineData("LECF", TipoDeArquivo.Ecf)]
    public void Reconhece_pela_primeira_linha(string marca, TipoDeArquivo tipo) =>
        Assert.Equal(tipo, Tipo($"|0000|{marca}|01012025|31122025|Empresa|"));

    [Fact]
    public void Reconhece_os_outros_arquivos_e_diz_por_que_nao()
    {
        Assert.Equal(TipoDeArquivo.EfdIcmsIpi, Tipo("|0000|020|0|01112026|30112026|Empresa|11222333000181|"));
        Assert.Equal(TipoDeArquivo.EfdContribuicoes, Tipo("|0000|006|0|||01112026|30112026|Empresa|11222333000181|"));
        Assert.Equal(TipoDeArquivo.Xml, Tipo("\u00EF\u00BB\u00BF<?xml version=\"1.0\"?>"));
        Assert.Equal(TipoDeArquivo.Compactado, Tipo("PK\u0003\u0004"));
        Assert.Equal(TipoDeArquivo.Desconhecido, Tipo(""));
        Assert.Equal(TipoDeArquivo.Desconhecido, Tipo("\u0089PNG\r\n"));
        Assert.Equal(TipoDeArquivo.Desconhecido, Tipo("lixo|0000|LECD|"));
        Assert.All(Enum.GetValues<TipoDeArquivo>(), t => Assert.Equal(t is TipoDeArquivo.Ecd or TipoDeArquivo.EfdIcmsIpi or TipoDeArquivo.EfdContribuicoes, Reconhecedor.PorQueNao(t).Length == 0));
    }

    private static TipoDeArquivo Tipo(string texto)
    {
        var s = new MemoryStream(Encoding.Latin1.GetBytes(texto));
        var tipo = Reconhecedor.Reconhecer(s);
        Assert.Equal(0, s.Position);
        return tipo;
    }

    [Fact]
    public void Arquivo_cortado_diz_que_falta_o_fim()
    {
        Assert.Equal(ErroDoSped.Cortado, Erro((G with { ComFim = false }).Texto()));
        var inteiro = G.Texto();
        Assert.Equal(ErroDoSped.Cortado, Erro(inteiro[..(inteiro.IndexOf("|I155|", StringComparison.Ordinal) + 20)]));
        // Sem a quebra depois da última linha, ainda está inteiro.
        Assert.Equal(46, LeitorDaEcd.Ler(new MemoryStream(Encoding.Latin1.GetBytes(inteiro.TrimEnd()))).Contas.Count);
    }

    [Fact]
    public void Depois_do_9999_vem_a_assinatura_e_ninguem_le() =>
        Assert.Equal(46, LeitorDaEcd.Ler(new MemoryStream([.. G.Bytes(), .. Enumerable.Repeat((byte)0xFF, 200_000)])).Contas.Count);

    [Fact]
    public void Linha_sem_fim_e_recusada_depressa()
    {
        var relogio = Stopwatch.StartNew();
        Assert.Equal(ErroDoSped.NaoEhSped, Erro("|0000|LECD|" + new string('x', 1_000_000)));
        Assert.True(relogio.ElapsedMilliseconds < 1000);
    }

    [Theory]
    [InlineData("12.345,67")]
    [InlineData("abc")]
    [InlineData("1234567890123456789012345678901234,00")]
    public void Numero_ilegivel_diz_a_linha(string valor)
    {
        var texto = G.Texto();
        var onde = texto.IndexOf("|I155|", StringComparison.Ordinal);
        var linha = texto[..onde].Count(c => c == '\n') + 1;
        var erro = Erro(texto[..onde] + $"|I155|1.1.01||{valor}|D|0,00|0,00|0,00|D|\r\n" + texto[onde..]);
        Assert.Equal($"Não entendi o valor na linha {linha} (registro I155). O arquivo pode ter sido editado.", erro);
    }

    [Fact]
    public void O_que_o_programa_nao_le_vem_com_o_motivo()
    {
        Assert.Contains("livro auxiliar", Erro((G with { Forma = "A" }).Texto()));
        Assert.Contains("livro auxiliar", Erro((G with { Forma = "Z" }).Texto()));
        Assert.Contains("termina antes de começar", Erro(G.Texto().Replace("|LECD|01012025|31122025|", "|LECD|31122025|01012025|")));
        Assert.Contains("conta de participação", Erro((G with { Tipo = "2" }).Texto()));
        Assert.Contains("outra moeda", Erro((G with { OutraMoeda = "S" }).Texto()));
        Assert.Contains("grupo de empresas", Erro((G with { Consolidada = "S" }).Texto()));
        Assert.Contains("bancos", Erro((G with { Plano = "3" }).Texto()));
        Assert.Equal(ErroDoSped.NaoEhSped, Erro("|I010|G|9.00|\r\n|9999|2|\r\n"));
        Assert.Equal(ErroDoSped.Cortado, Erro(""));
    }

    [Fact]
    public void O_que_merece_aviso_avisa_e_le()
    {
        string[] Avisos(GeradorDeEcd g) => [.. Ler(g).Avisos.Select(a => a.Codigo)];
        Assert.Equal(["substituta"], Avisos(G with { Substituta = "1" }));
        Assert.Equal(["mudou-o-plano"], Avisos(G with { MudouPlano = "1" }));
        Assert.Equal(["leiaute-novo"], Avisos(G with { Leiaute = "10.00" }));
        Assert.Equal(["sem-resultado"], Avisos(G with { ComApuracao = false }));
        Assert.Equal("Este arquivo vai de 01/01 a 31/05/2025. Usei a média de 5 meses.", Assert.Single(Ler(G with { Meses = 5 }).Avisos).Texto);
    }

    [Fact]
    public void Cinco_meses_dividem_por_cinco() => Assert.Equal(240_000m, Montar(G with { Meses = 5 }).Empresa.Grupos.Single(g => g.Area == Area.Vendas).Operacao.Valor);

    /// <summary>O nome está só no histórico do lançamento, que o leitor não abre.</summary>
    [Fact]
    public void Nome_no_historico_nao_aparece()
    {
        var r = Montar(G with { Historico = "Pagamento a Fulana Inventada" });
        var tudo = string.Join('\n', Ler(G with { Historico = "Pagamento a Fulana Inventada" }).Contas.Select(c => c.ToString()).Concat(r.Itens.Select(i => i.ToString())))
            + ArquivoDaEmpresa.Escrever(new(r.Empresa, new()));
        Assert.DoesNotContain("Fulana", tudo);
    }

    [Fact]
    public void Acento_e_CNPJ_com_letras()
    {
        var g = G with { Nome = "Açaí & Pão Ltda", Cnpj = "12ABC34501DE35" };
        Assert.Equal(("Açaí & Pão Ltda", "12ABC34501DE35"), (Ler(g).Nome, Ler(g).Cnpj));
        Assert.Equal("Açaí & Pão Ltda", LeitorDaEcd.Ler(new MemoryStream([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(g.Texto())])).Nome);
    }

    [Fact]
    public void Cancelar_para_a_leitura() =>
        Assert.ThrowsAny<OperationCanceledException>(() => LeitorDaEcd.Ler(G.Arquivo(), null, new CancellationToken(canceled: true)));

    [Fact]
    public void Conta_dela_mesma_nao_trava() => Assert.Equal(46, LeitorDaEcd.Ler(new MemoryStream(Encoding.Latin1.GetBytes(G.Texto().Replace("|1.1.01|1.1|", "|1.1.01|1.1.01|")))).Contas.Count);

    /// <summary>Um arquivo de 60 MB quase todo de lançamentos, gerado na hora.</summary>
    [Fact]
    public void Arquivo_grande_nao_vai_para_a_memoria()
    {
        var texto = G.Texto();
        var onde = texto.IndexOf("|I250|", StringComparison.Ordinal);
        using var arquivo = new Repetido(Encoding.Latin1.GetBytes(texto[..onde]), Encoding.Latin1.GetBytes("|I250|1.1.03||10,00|D|||Histórico do lançamento||\r\n"), 1_200_000, Encoding.Latin1.GetBytes(texto[onde..]));
        var antes = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(46, LeitorDaEcd.Ler(arquivo).Contas.Count);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - antes, 0, 5_000_000);
    }

    private sealed class Repetido(byte[] comeco, byte[] meio, int vezes, byte[] fim) : Stream
    {
        private long _pos;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _pos; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = 0;
            while (n < count && _pos < comeco.Length + (long)meio.Length * vezes + fim.Length)
            {
                var noMeio = _pos - comeco.Length;
                var noFim = noMeio - (long)meio.Length * vezes;
                var (parte, de) = noMeio < 0 ? (comeco, _pos) : noFim < 0 ? (meio, noMeio % meio.Length) : (fim, noFim);
                var quantos = (int)Math.Min(count - n, parte.Length - de);
                Array.Copy(parte, de, buffer, offset + n, quantos);
                (n, _pos) = (n + quantos, _pos + quantos);
            }
            return n;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public void Quarenta_e_seis_contas_31_pelo_codigo_7_pelo_nome_8_por_perguntar()
    {
        var papeis = Ler(G).Contas.Select(Classificador.Classificar).ToList();
        Assert.Equal((31, 7, 8), (papeis.Count(p => p.Como == ComoSoube.Codigo), papeis.Count(p => p.Como == ComoSoube.Nome), papeis.Count(p => p.Como == ComoSoube.Ninguem)));
        Assert.Equal(8, papeis.Count(p => p.Papel == Papel.Pergunta));
    }

    /// <summary>A lista guardada saiu das tabelas da ECF, da Receita.</summary>
    [Fact]
    public void Todo_codigo_do_mapa_existe_na_tabela_oficial()
    {
        var oficiais = File.ReadAllLines(Path.Combine(Repositorio.Raiz, "testes", "Simulador.Testes", "Sped", "contas-oficiais.txt")).ToHashSet();
        var plano = PlanoReferencial.Carregar();
        Assert.All(plano.Contas, c => Assert.Contains(c.Codigo, oficiais));
        Assert.All(plano.Contas, c => Assert.Equal(c.Papel is "fora" or "pessoal" or "lucro", c.Motivo is not null));
        Assert.All(plano.Contas, c => Assert.Equal(c.Papel == "despesa", c.Compra is not null));
        Assert.All(plano.Nomes, n => Assert.Contains(plano.Contas, c => c.Codigo == n.Codigo));
    }

    [Theory]
    [InlineData("Conta de energia elétrica", 1, Papel.Despesa, TipoDeCompra.Energia)]
    [InlineData("FRETES S/ VENDAS", 1, Papel.Despesa, TipoDeCompra.Frete)]
    [InlineData("Água e esgoto", 1, Papel.Despesa, TipoDeCompra.Agua)]
    [InlineData("Férias", 1, Papel.Pessoal, null)]
    [InlineData("INSS sobre serviços", 1, Papel.Pessoal, null)]
    [InlineData("Juros recebidos", -1, Papel.Fora, null)]
    [InlineData("Juros recebidos", 1, Papel.Fora, null)]
    [InlineData("Revenda de mercadorias", -1, Papel.VendaDeMercadoria, null)]
    [InlineData("Despesas com revenda", 1, Papel.Pergunta, null)]
    [InlineData("Desaguamento", 1, Papel.Pergunta, null)]
    public void Conta_sem_codigo_vai_pelo_nome(string nome, int sinal, Papel papel, TipoDeCompra? compra)
    {
        var p = Classificador.Classificar(new("9", nome, "04", null, 0, 0, 0, 0, sinal));
        Assert.Equal((papel, compra), (p.Papel, p.Compra));
    }

    [Fact]
    public void Codigo_com_ponto_e_sem_ponto_e_o_mesmo() =>
        Assert.Equal(Classificador.Classificar(new("9", "x", "04", "3.01.01.07.01.36", 0, 0, 0, 0, 1)), Classificador.Classificar(new("9", "x", "04", "30101070136", 0, 0, 0, 0, 1)));

    [Fact]
    public void Empresa_do_exemplo_e_a_do_plano()
    {
        var e = Montar(G).Empresa;
        Assert.Equal(("Empresa de exemplo", RegimeVendedor.LucroPresumido, "SP", 2025), (e.Nome, e.Regime, e.Uf, e.AnoDosDados));
        Assert.Equal((120_000m, 30, 30), (e.Estoque, e.DiasParaReceber, e.DiasParaPagar));
        Assert.Equal([100_000m, 60_000m, 5_000m, 2_000m], e.Grupos.Select(g => g.Operacao.Valor));
        Assert.Equal((18m, 18m), (e.Grupos[0].Operacao.Hoje.Icms, e.Grupos[1].Operacao.Hoje.Icms));
        Assert.True(e.Grupos[2].FaltaResponder);
        Assert.All(e.Grupos, g => Assert.StartsWith("ECD", g.DeOnde));
    }

    /// <summary>Os mesmos números de E1, que o plano traz em Áreas da empresa.</summary>
    [Fact]
    public void Com_servicos_de_empresa_da_os_numeros_do_plano()
    {
        MesDaEmpresa Mes(ResultadoDaEmpresa r) => r.Periodos.Single(p => p.Periodo == "2027-03");
        var h = new Hipoteses();
        var daEcd = CalculoDaEmpresa.Calcular(Montar(G, (RascunhoDaEmpresa.ServicosDeEmpresa, 100)).Empresa, h, Casos.Tabelas);
        Assert.Equal((106466.74m, 67485.52m, 11305.66m, 27675.56m), (Mes(daEcd).Vendas, Mes(daEcd).Compras, Mes(daEcd).ARecolher, Mes(daEcd).Sobra));
    }

    [Fact]
    public void Resultado_e_impostos_conferem_com_a_ecd()
    {
        var r = Montar(G);
        Assert.Equal(["ICMS a recolher", "PIS e Cofins a recolher", "Resultado antes de IRPJ e CSLL"], r.Conferencias.Select(c => c.Nome));
        Assert.All(r.Conferencias, c => Assert.True(c.Bate, c.ToString()));
        // 12.252,00 no ano, mais os 27.792,00 de IRPJ e CSLL.
        Assert.Equal((12_252m + 27_792) / 12, decimal.Round(r.Conferencias[2].NoArquivo, 2));
        Assert.Equal(r.Conferencias[2].NoArquivo, r.Conferencias[2].NaConta, 2);
    }

    [Fact]
    public void Perguntas_vem_da_maior_para_a_menor_e_so_as_que_mudam_algo()
    {
        var perguntas = Montar(G).Perguntas;
        Assert.InRange(perguntas.Count, 1, 5);
        Assert.Equal(479.58m, perguntas.Single(p => p.Id == RascunhoDaEmpresa.ServicosDeEmpresa).EfeitoEmReais);
        Assert.Equal(perguntas.Where(p => p.Id != RascunhoDaEmpresa.ParaEmpresas).Select(p => p.EfeitoEmReais).OrderDescending(), perguntas.Where(p => p.Id != RascunhoDaEmpresa.ParaEmpresas).Select(p => p.EfeitoEmReais));
        Assert.DoesNotContain(perguntas, p => p.Id == RascunhoDaEmpresa.Material);
    }

    [Fact]
    public void Respostas_dividem_os_grupos()
    {
        var e = Montar(G, (RascunhoDaEmpresa.DoSimples, 25), (RascunhoDaEmpresa.ParaEmpresas, 40), (RascunhoDaEmpresa.ServicosDeEmpresa, 60), (RascunhoDaEmpresa.Crescimento, 10)).Empresa;
        Assert.Equal([66_000m, 44_000m, 49_500m, 16_500m, 3_000m, 2_000m, 2_000m], e.Grupos.Select(g => g.Operacao.Valor));
        Assert.DoesNotContain(e.Grupos, g => g.FaltaResponder);
        Assert.Equal(RegimeVendedor.SimplesNacional, e.Grupos[3].Operacao.Vendedor);
        Assert.NotNull(ArquivoDaEmpresa.Ler(ArquivoDaEmpresa.Escrever(new(e, new())), Casos.Tabelas));
    }

    /// <summary>Pessoa física não passa crédito nenhum, e a loja não toma o ICMS da luz.</summary>
    [Fact]
    public void Despesa_so_da_o_credito_que_a_regra_deixa()
    {
        var grupos = Montar(G).Empresa.Grupos;
        Assert.All(grupos.Where(g => g.Id.EndsWith(":pf", StringComparison.Ordinal)), g => Assert.Equal(new CreditosDaCompra(false, false, false), g.Operacao.Creditos));
        Assert.Contains(grupos, g => g.Id.EndsWith(":pf", StringComparison.Ordinal));
        Assert.Equal(new CreditosDaCompra(false, true, null), grupos.Single(g => g.Nome == "Energia elétrica").Operacao.Creditos);
    }

    [Fact]
    public void Devolucao_de_venda_diminui_a_venda()
    {
        // 120.000 no ano: a venda cai de 100.000 para 90.000 por mês.
        var volta = new ContaInventada("3.1.05", "(-) Devoluções de vendas", "04", "3.01.01.01.02.01", 0, 120_000, 0);
        var r = Montar(G with { Contas = [.. G.Contas, volta] });
        Assert.Equal(90_000m, r.Empresa.Grupos.Where(g => g.Area == Area.Vendas).Sum(g => g.Operacao.Valor));
    }

    [Fact]
    public void Conta_sem_area_so_entra_com_resposta()
    {
        var (antes, depois) = (Montar(G), Montar(G, ("conta:3.3.10", 100)));
        Assert.Equal(8, antes.Itens.Count(i => i.Conta is not null));
        Assert.Equal(3_000m, antes.Empresa.OutrasDespesas - (197_640m / 12));
        Assert.Equal(antes.Empresa.OutrasDespesas - 800, depois.Empresa.OutrasDespesas);
        Assert.Equal(800m, depois.Empresa.Grupos.Single(g => g.Nome == "Despesas gerais").Operacao.Valor);
        Assert.Equal(7, depois.Itens.Count(i => i.Conta is not null && i.Como == Como.FaltaResponder));
        Assert.Equal((Como.Lido, "3.3.10"), depois.Itens.Where(i => i.Nome == "Despesas gerais").Select(i => (i.Como, i.Conta)).Single());
        Assert.True(depois.Conferencias[^1].Bate);
    }

    [Fact]
    public void Sem_codigo_nenhum_funciona_pelo_nome()
    {
        var r = Montar(G with { ComReferencial = false });
        Assert.Equal(100_000m, r.Empresa.Grupos.Single(g => g.Area == Area.Vendas).Operacao.Valor);
        Assert.Contains(r.Empresa.Grupos, g => g.Nome == "Energia elétrica");
    }

    [Fact]
    public void Sem_apuracao_fica_so_o_balanco()
    {
        var r = Montar(G with { ComApuracao = false });
        Assert.Empty(r.Empresa.Grupos);
        Assert.Equal(120_000m, r.Empresa.Estoque);
        Assert.Empty(r.Conferencias);
    }

    [Fact]
    public void Plano_e_PIS_em_conflito_avisam()
    {
        Assert.Contains(Montar(G with { Plano = "1" }).Avisos, a => a.Codigo == "regime");
        Assert.Equal(RegimeVendedor.LucroPresumido, Montar(G with { Plano = "" }).Empresa.Regime);
        Assert.DoesNotContain(Montar(G).Avisos, a => a.Codigo == "regime");
    }

    [Fact]
    public void Folha_so_aparece_no_total()
    {
        var itens = Montar(G).Itens;
        Assert.Equal("15.120,00", itens.Single(i => i.Nome == "Pessoal e encargos").Valor);
        Assert.DoesNotContain(itens, i => i.Nome is "Salários" or "Pró-labore" or "FGTS");
    }

    [Fact]
    public void Fabrica_pergunta_quanto_do_custo_e_material()
    {
        ContaInventada[] contas = [.. G.Contas.Select(c => c.Codigo switch { "3.1.01" => c with { Referencial = "3.01.01.01.01.04" }, "3.2.01" => c with { Referencial = "3.01.01.03.01.01" }, _ => c })];
        var r = Montar(G with { Contas = contas });
        Assert.Contains(r.Perguntas, p => p.Id == RascunhoDaEmpresa.Material);
        Assert.Equal(PapelDoVendedor.Fabrica, r.Empresa.Grupos[0].Operacao.Papel);
        Assert.DoesNotContain(r.Empresa.Grupos, g => g.Area == Area.Compras);
        Assert.Equal(60_000m, Montar(G with { Contas = contas }, (RascunhoDaEmpresa.Material, 100)).Empresa.Grupos.Single(g => g.Area == Area.Compras).Operacao.Valor);
    }
}
