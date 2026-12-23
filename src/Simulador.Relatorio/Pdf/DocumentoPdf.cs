using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Simulador.Relatorio.Pdf;

/// <summary>Página com a origem no canto de cima, à esquerda. Medidas em pontos.</summary>
internal sealed class PaginaPdf(double altura)
{
    public StringBuilder Conteudo { get; } = new();

    public void Texto(FonteTtf fonte, double tamanho, double x, double y, string texto, string cor) => Conteudo.Append(CultureInfo.InvariantCulture,
        $"BT {fonte.Recurso} {tamanho:0.##} Tf {Rgb(cor)} rg {x:0.##} {altura - y:0.##} Td <{fonte.Codificar(texto)}> Tj ET\n");

    public void Linha(double x1, double y1, double x2, double y2, double largura, string cor, bool tracejada = false) => Conteudo.Append(CultureInfo.InvariantCulture,
        $"q {(tracejada ? "[2 2] 0 d " : "")}{Rgb(cor)} RG {largura:0.##} w {x1:0.##} {altura - y1:0.##} m {x2:0.##} {altura - y2:0.##} l S Q\n");

    public void Bloco(Retangulo a, string cor, bool hachurado)
    {
        var area = string.Create(CultureInfo.InvariantCulture, $"{a.X:0.##} {altura - a.Base:0.##} {a.Largura:0.##} {a.Altura:0.##} re");
        if (!hachurado)
        {
            Conteudo.Append(CultureInfo.InvariantCulture, $"{Rgb(cor)} rg {area} f\n");
            return;
        }
        Conteudo.Append(CultureInfo.InvariantCulture, $"q {area} W n {Rgb(cor)} RG 1.2 w\n");
        for (var d = -a.Altura; d < a.Largura; d += 3.6)
        {
            Conteudo.Append(CultureInfo.InvariantCulture, $"{a.X + d:0.##} {altura - a.Base:0.##} m {a.X + d + a.Altura:0.##} {altura - a.Y:0.##} l S\n");
        }
        Conteudo.Append(CultureInfo.InvariantCulture, $"Q {Rgb(cor)} RG 0.6 w {area} S\n");
    }

    private static string Rgb(string cor)
    {
        var n = Convert.ToInt32(cor[1..], 16);
        return string.Create(CultureInfo.InvariantCulture, $"{(n >> 16) / 255.0:0.###} {(n >> 8 & 255) / 255.0:0.###} {(n & 255) / 255.0:0.###}");
    }
}

/// <summary>O mínimo de um PDF: páginas, texto com fonte embutida, linhas e blocos de cor.</summary>
internal sealed class DocumentoPdf(double largura, double altura)
{
    private readonly List<byte[]> _objetos = [[], []]; // 1 é o catálogo; 2, a lista de páginas.
    private readonly List<FonteTtf> _fontes = [];
    private readonly List<PaginaPdf> _paginas = [];

    public FonteTtf Fonte(byte[] ttf, string nome)
    {
        _fontes.Add(new FonteTtf(ttf, nome, _fontes.Count + 1));
        return _fontes[^1];
    }

    public PaginaPdf NovaPagina()
    {
        _paginas.Add(new PaginaPdf(altura));
        return _paginas[^1];
    }

    public byte[] Gerar(string titulo, string criador, DateTime criadoEm)
    {
        var recursos = string.Join(' ', _fontes.Select(f => $"{f.Recurso} {Fonte(f)} 0 R"));
        var filhas = new List<string>();
        foreach (var p in _paginas)
        {
            var conteudo = Fluxo("", Encoding.ASCII.GetBytes(p.Conteudo.ToString()));
            filhas.Add($"{Objeto(string.Create(CultureInfo.InvariantCulture, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {largura:0.##} {altura:0.##}] /Resources << /Font << {recursos} >> >> /Contents {conteudo} 0 R >>"))} 0 R");
        }
        _objetos[0] = Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R /Lang (pt-BR) >>");
        _objetos[1] = Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [{string.Join(' ', filhas)}] /Count {filhas.Count} >>");
        var info = Objeto($"<< /Title {Unicode(titulo)} /Creator {Unicode(criador)} /CreationDate (D:{criadoEm:yyyyMMddHHmmss}) >>");

        var saida = new MemoryStream();
        void Escrever(string texto) => saida.Write(Encoding.Latin1.GetBytes(texto));
        Escrever("%PDF-1.7\n%âãÏÓ\n");
        var posicoes = new List<long>();
        for (var i = 0; i < _objetos.Count; i++)
        {
            posicoes.Add(saida.Position);
            Escrever($"{i + 1} 0 obj\n");
            saida.Write(_objetos[i]);
            Escrever("\nendobj\n");
        }
        var indice = saida.Position;
        Escrever($"xref\n0 {_objetos.Count + 1}\n0000000000 65535 f \n");
        posicoes.ForEach(p => Escrever($"{p:D10} 00000 n \n"));
        Escrever($"trailer\n<< /Size {_objetos.Count + 1} /Root 1 0 R /Info {info} 0 R >>\nstartxref\n{indice}\n%%EOF\n");
        return saida.ToArray();
    }

    private static string Unicode(string texto) => $"<FEFF{string.Concat(texto.Select(c => $"{(int)c:X4}"))}>";

    private int Objeto(string texto)
    {
        _objetos.Add(Encoding.ASCII.GetBytes(texto));
        return _objetos.Count;
    }

    private int Fluxo(string dicionario, byte[] dados)
    {
        var comprimido = new MemoryStream();
        using (var z = new ZLibStream(comprimido, CompressionLevel.Optimal, leaveOpen: true))
        {
            z.Write(dados);
        }
        _objetos.Add([
            .. Encoding.ASCII.GetBytes($"<< {dicionario} /Filter /FlateDecode /Length {comprimido.Length} >>\nstream\n"),
            .. comprimido.ToArray(),
            .. "\nendstream"u8,
        ]);
        return _objetos.Count;
    }

    private int Fonte(FonteTtf f)
    {
        var arquivo = Fluxo($"/Length1 {f.Dados.Length}", f.Dados);
        var descritor = Objeto($"<< /Type /FontDescriptor /FontName /{f.Nome} /Flags 32 /FontBBox [{string.Join(' ', f.Caixa.Select(f.Em1000))}] /ItalicAngle 0 " +
            $"/Ascent {f.Em1000(f.Ascendente)} /Descent {f.Em1000(f.Descendente)} /CapHeight 700 /StemV 80 /FontFile2 {arquivo} 0 R >>");
        var larguras = string.Join(' ', f.Usados.Keys.Select(g => $"{g} [{f.Avanco1000(g)}]"));
        var cid = Objeto($"<< /Type /Font /Subtype /CIDFontType2 /BaseFont /{f.Nome} /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> " +
            $"/FontDescriptor {descritor} 0 R /CIDToGIDMap /Identity /DW 1000 /W [{larguras}] >>");

        // O mapa de volta para texto é o que permite buscar, copiar e ler o PDF em voz alta.
        var mapa = new StringBuilder("/CIDInit /ProcSet findresource begin 12 dict begin begincmap /CMapName /Texto def /CMapType 2 def\n1 begincodespacerange <0000> <FFFF> endcodespacerange\n");
        foreach (var bloco in f.Usados.Chunk(100))
        {
            mapa.Append(CultureInfo.InvariantCulture, $"{bloco.Length} beginbfchar\n");
            foreach (var (glifo, c) in bloco)
            {
                mapa.Append(CultureInfo.InvariantCulture, $"<{glifo:X4}> <{(int)c:X4}>\n");
            }
            mapa.Append("endbfchar\n");
        }
        var volta = Fluxo("", Encoding.ASCII.GetBytes(mapa.Append("endcmap end end").ToString()));
        return Objeto($"<< /Type /Font /Subtype /Type0 /BaseFont /{f.Nome} /Encoding /Identity-H /DescendantFonts [{cid} 0 R] /ToUnicode {volta} 0 R >>");
    }
}
