using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using Simulador.Empresa.Planilha;
using static Simulador.Testes.Notas.XmlDeTeste;

namespace Simulador.Testes.Planilha;

public class LeitorTestes
{
    private static AbaLida Ler(Xlsx x, int aba = 0) => ArquivoDePlanilha.Abrir(x.Gravar()).Ler(aba);

    private static string Escrita(AbaLida a) => string.Join(" / ", a.Linhas.Select(l => $"{l.Numero}: {string.Join('|', l.Celulas)}"));

    private static ArquivoDePlanilha Csv(string texto, Encoding? letras = null) => ArquivoDePlanilha.Abrir(new MemoryStream([.. (letras ?? new UTF8Encoding(false)).GetPreamble(), .. (letras ?? new UTF8Encoding(false)).GetBytes(texto)]));

    private static string Erro(byte[] bytes) => Assert.Throws<ErroDaPlanilha>(() => ArquivoDePlanilha.Abrir(new MemoryStream(bytes)).Ler(0)).Message;

    [Fact]
    public void Textos_numeros_e_vazios()
    {
        var x = new Xlsx { Textos = "<si><t>Produto</t></si><si><r><t>Arroz </t></r><r><t>branco</t></r><rPh sb=\"0\" eb=\"1\"><t>NAO</t></rPh></si><si/>" }
            .Aba("<row r=\"3\"><c r=\"A3\" t=\"s\"><v>0</v></c><c r=\"C3\" t=\"str\"><f>1</f><v>Valor</v></c></row>"
                + "<row><c t=\"s\"><v>1</v></c><c/><c><v>1234.5</v></c><c t=\"b\"><v>1</v></c><c t=\"s\"><v>2</v></c></row>"
                + "<row r=\"9\"><c r=\"B9\" s=\"0\"/></row><row r=\"10\"><c r=\"AB10\"><v>0.1</v></c></row>");
        Assert.Equal("3: Produto||Valor / 4: Arroz branco||1234,5|Sim / 10: " + new string('|', 27) + "0,1", Escrita(Ler(x)));
    }

    [Theory]
    [InlineData("<c s=\"1\"><v>0.18</v></c>", "18%")]
    [InlineData("<c s=\"1\"><v>0.0925</v></c>", "9,25%")]
    [InlineData("<c><v>0.18000000000000002</v></c>", "0,18")]
    [InlineData("<c><v>1.0063021E7</v></c>", "10063021")]
    [InlineData("<c s=\"2\"><v>46357</v></c>", "01/12/2026")]
    [InlineData("<c s=\"3\"><v>46357.75</v></c>", "01/12/2026")]
    [InlineData("<c s=\"2\"><v>59</v></c>", "28/02/1900")]
    [InlineData("<c s=\"2\"><v>61</v></c>", "01/03/1900")]
    [InlineData("<c s=\"4\"><v>500</v></c>", "500")]
    [InlineData("<c s=\"99\"><v>500</v></c>", "500")]
    [InlineData("<c><f>A1*2</f></c>", "#SEM RESULTADO")]
    [InlineData("<c><f>A1*2</f><v>7</v></c>", "7")]
    [InlineData("<c t=\"e\"><f>1/0</f><v>#DIV/0!</v></c>", "#DIV/0!")]
    [InlineData("<c t=\"d\"><v>2027-01-01</v></c>", "2027-01-01")]
    [InlineData("<c><v>-200</v></c>", "-200")]
    public void Uma_celula(string celula, string esperado) => Assert.Equal($"1: {esperado}", Escrita(Ler(new Xlsx().Aba($"<row>{celula}</row>"))));

    [Fact]
    public void Datas_desde_1904() =>
        Assert.Equal("1: 01/12/2026", Escrita(Ler(new Xlsx { PropriedadesDaPasta = "<workbookPr date1904=\"1\"/>" }.Aba("<row><c s=\"2\"><v>44895</v></c></row>"))));

    [Fact]
    public void Abas_escondidas_ficam_de_fora()
    {
        var x = new Xlsx().Aba(Xlsx.Linha(1, "a"), "Apoio", "hidden").Aba(Xlsx.Linha(1, "b"), "Novembro").Aba(Xlsx.Linha(1, "c"), "Dezembro");
        var arquivo = ArquivoDePlanilha.Abrir(x.Gravar());
        Assert.Equal(["Novembro", "Dezembro"], arquivo.Abas);
        Assert.Equal("1: b", Escrita(arquivo.Ler(0)));
        Assert.Equal("1: c", Escrita(arquivo.Ler(1)));
        // Só com abas escondidas, melhor mostrar que recusar.
        Assert.Equal(["Apoio"], ArquivoDePlanilha.Abrir(new Xlsx().Aba("", "Apoio", "veryHidden").Gravar()).Abas);
    }

    [Fact]
    public void Linha_escondida_vem_marcada()
    {
        var aba = Ler(new Xlsx().Aba("<row r=\"1\"><c><v>1</v></c></row><row r=\"2\" hidden=\"1\"><c><v>2</v></c></row>"));
        Assert.Equal([false, true], aba.Linhas.Select(l => l.Oculta));
        Assert.Equal(1, aba.Ocultas);
    }

    [Fact]
    public void Titulo_mesclado_vale_para_as_colunas_dele()
    {
        var x = new Xlsx().Aba(Xlsx.Linha(1, "Produto", "Valor") + Xlsx.Linha(2, "Arroz", 10) + Xlsx.Linha(3, "Sal", null, 5), depois: "<mergeCells><mergeCell ref=\"B1:C1\"/><mergeCell ref=\"B2:C2\"/><mergeCell ref=\"A2:A3\"/></mergeCells>");
        Assert.Equal("1: Produto|Valor|Valor / 2: Arroz|10 / 3: Sal||5", Escrita(Ler(x)));
    }

    [Theory]
    [InlineData("Produto;Valor\nArroz;1.500,00\n", "1: Produto|Valor / 2: Arroz|1.500,00")]
    [InlineData("Produto,Valor\nArroz,1500.5\n\"Sal, fino\",\"1,234.56\"\n", "1: Produto|Valor / 2: Arroz|1500,5 / 3: Sal, fino|1234,56")]
    [InlineData("Produto,Valor\nArroz,\"1.500,50\"\nSal,12.500\n", "1: Produto|Valor / 2: Arroz|1.500,50 / 3: Sal|12.500")]
    [InlineData("Produto\tValor\r\nArroz\t10\r\n", "1: Produto|Valor / 2: Arroz|10")]
    [InlineData("Produto|Valor\nArroz|10", "1: Produto|Valor / 2: Arroz|10")]
    [InlineData("sep=;\nProduto;Valor\nArroz;10", "2: Produto|Valor / 3: Arroz|10")]
    [InlineData("Produto;Valor\n\"Arroz\n\"\"tipo 1\"\"; 5 kg\";10\n\nSal;5", "1: Produto|Valor / 2: Arroz \"tipo 1\"; 5 kg|10 / 4: Sal|5")]
    public void Csv_de_todo_jeito(string texto, string esperado) => Assert.Equal(esperado, Escrita(Csv(texto).Ler(0)));

    [Fact]
    public void Acentos_em_todas_as_letras()
    {
        Encoding[] todas = [new UTF8Encoding(true), new UTF8Encoding(false), Encoding.Unicode, Encoding.BigEndianUnicode, CodePagesEncodingProvider.Instance.GetEncoding(1252)!];
        Assert.All(todas, l => Assert.Equal("1: Pão – café|10", Escrita(Csv("Pão – café;10", l).Ler(0))));
    }

    [Fact]
    public void Cada_arquivo_que_nao_serve_diz_por_que()
    {
        static byte[] Zip(string parte)
        {
            var m = new MemoryStream();
            using (var zip = new ZipArchive(m, ZipArchiveMode.Create, true))
            {
                using var e = zip.CreateEntry(parte).Open();
                e.Write("<x/>"u8);
            }
            return m.ToArray();
        }
        byte[] antigo = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0, 0, 0];
        var inteiro = new Xlsx().Aba(Xlsx.Linha(1, "a")).Gravar().ToArray();
        Assert.Equal(ErroDaPlanilha.Antiga, Erro(antigo));
        Assert.Equal(ErroDaPlanilha.ComSenha, Erro([.. antigo, .. Encoding.Unicode.GetBytes("EncryptedPackage")]));
        Assert.Equal(ErroDaPlanilha.OutroFormato, Erro(Zip("content.xml")));
        Assert.Equal(ErroDaPlanilha.OutroFormato, Erro(new Xlsx { Pasta = "xl/workbook.bin" }.Gravar().ToArray()));
        Assert.Equal(ErroDaPlanilha.NaoEhPlanilha, Erro(Zip("foto.jpg")));
        Assert.Equal(ErroDaPlanilha.NaoEhPlanilha, Erro(new Xlsx { Pasta = "word/document.xml" }.Gravar().ToArray()));
        Assert.Equal(ErroDaPlanilha.NaoEhPlanilha, Erro("%PDF-1.7"u8.ToArray()));
        Assert.Equal(ErroDaPlanilha.NaoEhPlanilha, Erro([1, 0, 2, 0, 3]));
        Assert.Equal(ErroDaPlanilha.Pagina, Erro(" <html><table>"u8.ToArray()));
        Assert.Equal(ErroDaPlanilha.Estragada, Erro(inteiro[..(inteiro.Length / 2)]));
        Assert.Equal(ErroDaPlanilha.Estragada, Erro(new Xlsx().Aba("<row><c t=\"s\"><v>7</v></c></row>").Gravar().ToArray()));
        var sped = Assert.Throws<ErroDaPlanilha>(() => Csv("|0000|LECD|01012026|"));
        Assert.True(sped.EhSped);
    }

    [Fact]
    public void O_XML_de_uma_nota_fiscal_e_reconhecido()
    {
        var erro = Assert.Throws<ErroDaPlanilha>(() => ArquivoDePlanilha.Abrir(Arquivo(Nota(Item()))));

        Assert.Equal((ErroDaPlanilha.Nota, true, false), (erro.Message, erro.EhNota, erro.EhSped));
    }

    [Theory]
    [InlineData("<?xml version=\"1.0\"?><cteProc xmlns=\"http://www.portalfiscal.inf.br/cte\"/>", ErroDaPlanilha.OutroDocumentoFiscal)]
    [InlineData("<?xml version=\"1.0\"?><Workbook xmlns=\"urn:schemas-microsoft-com:office:spreadsheet\"/>", ErroDaPlanilha.Pagina)]
    public void Outro_XML_nao_manda_abrir_a_nota(string xml, string esperado)
    {
        var erro = Assert.Throws<ErroDaPlanilha>(() => ArquivoDePlanilha.Abrir(Arquivo(xml)));

        Assert.Equal((esperado, false), (erro.Message, erro.EhNota));
    }

    [Fact]
    public void Xml_que_chama_de_fora_nao_abre()
    {
        var x = new Xlsx().Aba("").Parte("xl/worksheets/sheet1.xml", "<!DOCTYPE a [<!ENTITY b SYSTEM \"file:///C:/Windows/win.ini\">]><worksheet><sheetData><row><c t=\"str\"><v>&b;</v></c></row></sheetData></worksheet>");
        // A parte repetida é a segunda do zip: troca a primeira.
        using var m = x.Gravar();
        var bytes = new MemoryStream();
        using (var de = new ZipArchive(m))
        using (var para = new ZipArchive(bytes, ZipArchiveMode.Create, true))
        {
            foreach (var g in de.Entries.GroupBy(e => e.FullName))
            {
                using var a = g.Last().Open();
                using var b = para.CreateEntry(g.Key).Open();
                a.CopyTo(b);
            }
        }
        Assert.Equal(ErroDaPlanilha.Estragada, Erro(bytes.ToArray()));
    }

    [Fact]
    public void Bomba_para_no_limite()
    {
        var relogio = Stopwatch.StartNew();
        var antes = GC.GetTotalAllocatedBytes();
        // Um texto só, com 60 milhões de letras iguais, cabe em poucos KB.
        Assert.Equal(ErroDaPlanilha.Grande, Erro(new Xlsx { Textos = $"<si><t>{new string('a', 60_000_000)}</t></si>" }.Aba(Xlsx.Linha(1, "a")).Gravar().ToArray()));
        Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(20), relogio.Elapsed.ToString());
        Assert.True(GC.GetTotalAllocatedBytes() - antes < 900_000_000);
        Assert.Equal(ErroDaPlanilha.Grande, Assert.Throws<ErroDaPlanilha>(() => ArquivoDePlanilha.Abrir(new SemFim())).Message);
    }

    [Fact]
    public void Texto_grande_repetido_em_muitas_celulas_para_no_limite()
    {
        // O espaço no fim obrigava a copiar o texto a cada célula: 1,5 KB de arquivo passavam de 1 GB na memória.
        var x = new Xlsx { Textos = $"<si><t xml:space=\"preserve\">{new string('a', 32_000)} </t></si>" }
            .Aba(string.Concat(Enumerable.Range(1, 2_000).Select(i => $"<row r=\"{i}\">{string.Concat("ABCD".Select(c => $"<c r=\"{c}{i}\" t=\"s\"><v>0</v></c>"))}</row>"))).Gravar().ToArray();
        var antes = GC.GetAllocatedBytesForCurrentThread();

        var erro = Erro(x);

        Assert.Equal(ErroDaPlanilha.Grande, erro);
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - antes < 100_000_000);
    }

    [Fact]
    public void Linhas_e_colunas_demais()
    {
        var csv = Csv(string.Concat(Enumerable.Range(1, ArquivoDePlanilha.MaximoDeLinhas + 5).Select(i => $"p{i};1\n"))).Ler(0);
        Assert.True(csv.Cortada);
        Assert.Equal(ArquivoDePlanilha.MaximoDeLinhas, csv.Linhas.Count);
        var x = Ler(new Xlsx().Aba("<row r=\"200000\"><c><v>1</v></c></row><row r=\"200001\"><c><v>2</v></c></row>"));
        Assert.Equal("200000: 1", Escrita(x));
        Assert.True(x.Cortada);
        Assert.Equal(ArquivoDePlanilha.MaximoDeColunas, Csv(string.Join(';', Enumerable.Repeat("a", 300))).Ler(0).Linhas[0].Celulas.Count);
        Assert.Empty(Ler(new Xlsx().Aba("<row><c r=\"XFD1\"><v>1</v></c></row>")).Linhas);
    }

    [Fact]
    public void Cancelar_para_a_leitura()
    {
        using var cancelar = new CancellationTokenSource();
        cancelar.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => ArquivoDePlanilha.Abrir(new Xlsx().Aba(Xlsx.Linha(1, "a")).Gravar()).Ler(0, null, cancelar.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => Csv("a;b").Ler(0, null, cancelar.Token));
    }

    /// <summary>Um arquivo mexido só pode abrir ou dizer que não serve.</summary>
    [Fact]
    public void Bytes_trocados_nao_derrubam()
    {
        var inteiro = new Xlsx { Textos = "<si><t>Produto</t></si>" }.Aba(string.Concat(Enumerable.Range(1, 30).Select(i => Xlsx.Linha(i, "Produto", i * 1.5m)))).Gravar().ToArray();
        var sorte = new Random(7);
        for (var vez = 0; vez < 1_500; vez++)
        {
            var bytes = inteiro.ToArray();
            for (var i = 0; i < 1 + vez % 4; i++)
            {
                bytes[sorte.Next(2, bytes.Length)] = (byte)sorte.Next(256);
            }
            try
            {
                ArquivoDePlanilha.Abrir(new MemoryStream(bytes)).Ler(0);
            }
            catch (ErroDaPlanilha)
            {
            }
        }
    }

    private sealed class SemFim : MemoryStream
    {
        public override int Read(byte[] buffer, int offset, int count) => count;

        public override int Read(Span<byte> buffer) => buffer.Length;
    }
}
