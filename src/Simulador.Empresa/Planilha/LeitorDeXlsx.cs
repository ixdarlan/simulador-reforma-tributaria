using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace Simulador.Empresa.Planilha;

/// <summary>
/// Lê os valores de um .xlsx ou .xlsm, que é um zip com um XML para cada aba. Só as partes de nome conhecido, sem extrair nada
/// para o disco. Macro e fórmula nunca são executadas: vale o resultado que o Excel guardou.
/// </summary>
internal sealed class LeitorDeXlsx : ArquivoDePlanilha
{
    private const long MaiorAberto = 300_000_000;
    private const int MaximoDePartes = 2_000, MaximoDeTextos = 1_000_000, MaximoDeCelulas = 5_000_000, LinhasDeTitulo = 20, MaiorTitulo = 5, AvisarACada = 500, MaiorTexto = 32_767;

    /// <summary>As letras de todas as células somadas: um texto repetido custa pouco no arquivo e muito na conta.</summary>
    private const long MaximoDeLetras = 50_000_000;

    private readonly byte[] _arquivo;
    private readonly List<(string Nome, string Parte)> _abas = [];
    private readonly bool _desde1904;
    private string[]? _textos;
    private Formato[]? _formatos;
    private string _parteDosTextos = "xl/sharedStrings.xml", _parteDosEstilos = "xl/styles.xml";
    private long _aberto;

    private enum Formato { Numero, Porcento, Data }

    public LeitorDeXlsx(byte[] arquivo)
    {
        _arquivo = arquivo;
        _desde1904 = Tentar(LerPasta);
    }

    public override IReadOnlyList<string> Abas => [.. _abas.Select(a => a.Nome)];

    public override AbaLida Ler(int aba, IProgress<int>? progresso = null, CancellationToken cancelar = default) => Tentar(zip =>
    {
        _textos ??= LerTextos(zip, cancelar);
        _formatos ??= LerFormatos(zip);
        return LerAba(zip, _abas[aba].Parte, progresso, cancelar);
    });

    private T Tentar<T>(Func<ZipArchive, T> ler)
    {
        try
        {
            _aberto = 0;
            using var zip = new ZipArchive(new MemoryStream(_arquivo, writable: false), ZipArchiveMode.Read);
            return zip.Entries.Count > MaximoDePartes ? throw new ErroDaPlanilha(ErroDaPlanilha.Grande) : ler(zip);
        }
        catch (Exception e) when (e is InvalidDataException or XmlException or IOException or NotSupportedException or FormatException or OverflowException or ArgumentException)
        {
            throw new ErroDaPlanilha(ErroDaPlanilha.Estragada);
        }
    }

    /// <summary>As abas, e se as datas contam desde 1904.</summary>
    private bool LerPasta(ZipArchive zip)
    {
        var pasta = Ligacoes(zip, "").Values.FirstOrDefault(l => l.Tipo.EndsWith("/officeDocument", StringComparison.Ordinal)).Parte;
        if (pasta is null || !pasta.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || !pasta.StartsWith("xl/", StringComparison.OrdinalIgnoreCase))
        {
            // O .ods e o .xlsb também são zip, e um .docx também tem documento.
            throw new ErroDaPlanilha(pasta?.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) == true || zip.GetEntry("content.xml") is not null ? ErroDaPlanilha.OutroFormato : ErroDaPlanilha.NaoEhPlanilha);
        }
        var ligacoes = Ligacoes(zip, pasta);
        foreach (var l in ligacoes.Values)
        {
            _parteDosTextos = l.Tipo.EndsWith("/sharedStrings", StringComparison.Ordinal) ? l.Parte : _parteDosTextos;
            _parteDosEstilos = l.Tipo.EndsWith("/styles", StringComparison.Ordinal) ? l.Parte : _parteDosEstilos;
        }
        var desde1904 = false;
        List<(string, string)> escondidas = [];
        using var xml = Abrir(zip, pasta) ?? throw new ErroDaPlanilha(ErroDaPlanilha.Estragada);
        while (xml.Read())
        {
            if (xml.NodeType != XmlNodeType.Element)
            {
                continue;
            }
            if (xml.LocalName == "workbookPr")
            {
                desde1904 = xml.GetAttribute("date1904") is "1" or "true";
            }
            else if (xml.LocalName == "sheet" && Atributo(xml, "id") is { } id && ligacoes.TryGetValue(id, out var l) && l.Tipo.EndsWith("/worksheet", StringComparison.Ordinal))
            {
                (xml.GetAttribute("state") is "hidden" or "veryHidden" ? escondidas : _abas).Add((xml.GetAttribute("name") ?? "", l.Parte));
            }
        }
        if (_abas.Count == 0)
        {
            _abas.AddRange(escondidas);
        }
        return _abas.Count > 0 ? desde1904 : throw new ErroDaPlanilha(ErroDaPlanilha.Estragada);
    }

    /// <summary>O id de cada ligação de uma parte, e a parte a que ela leva.</summary>
    private Dictionary<string, (string Tipo, string Parte)> Ligacoes(ZipArchive zip, string de)
    {
        var barra = de.LastIndexOf('/') + 1;
        var (pasta, nome) = (de[..barra], de[barra..]);
        Dictionary<string, (string, string)> ligacoes = [];
        using var xml = Abrir(zip, $"{pasta}_rels/{nome}.rels");
        while (xml?.Read() == true)
        {
            if (xml is { NodeType: XmlNodeType.Element, LocalName: "Relationship" } && xml.GetAttribute("Id") is { } id && xml.GetAttribute("Target") is { } alvo && xml.GetAttribute("TargetMode") != "External")
            {
                List<string> partes = alvo.StartsWith('/') ? [] : [.. pasta.Split('/', StringSplitOptions.RemoveEmptyEntries)];
                foreach (var parte in alvo.Split('/', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (parte == "..")
                    {
                        partes.RemoveRange(Math.Max(0, partes.Count - 1), Math.Min(1, partes.Count));
                    }
                    else if (parte != ".")
                    {
                        partes.Add(parte);
                    }
                }
                ligacoes[id] = (xml.GetAttribute("Type") ?? "", string.Join('/', partes));
            }
        }
        return ligacoes;
    }

    private string[] LerTextos(ZipArchive zip, CancellationToken cancelar)
    {
        List<string> textos = [];
        using var xml = Abrir(zip, _parteDosTextos);
        while (xml?.Read() == true)
        {
            if (xml is { NodeType: XmlNodeType.Element, LocalName: "si" })
            {
                cancelar.ThrowIfCancellationRequested();
                // Arrumado uma vez só: arrumar a cada célula copiaria o texto a cada uma.
                textos.Add(TextoEmLinhas.Limpar(TextoRico(xml)));
                if (textos.Count > MaximoDeTextos)
                {
                    throw new ErroDaPlanilha(ErroDaPlanilha.Grande);
                }
            }
        }
        return [.. textos];
    }

    /// <summary>Os trechos juntos, aos pedaços: uma célula de verdade não passa de 32.767 letras. A pronúncia, que o japonês guarda ao lado, não é o texto.</summary>
    private static string TextoRico(XmlReader xml)
    {
        if (xml.IsEmptyElement)
        {
            return "";
        }
        var (fundo, texto, pedaco) = (xml.Depth, new StringBuilder(), new char[512]);
        while (xml.Read() && xml.Depth > fundo)
        {
            if (xml is { NodeType: XmlNodeType.Element, LocalName: "rPh", IsEmptyElement: false })
            {
                var daPronuncia = xml.Depth;
                while (xml.Read() && xml.Depth > daPronuncia)
                {
                }
            }
            else if (xml.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace)
            {
                int lidas;
                while ((lidas = xml.ReadValueChunk(pedaco, 0, pedaco.Length)) > 0)
                {
                    texto.Append(pedaco, 0, lidas);
                    if (texto.Length > MaiorTexto)
                    {
                        throw new ErroDaPlanilha(ErroDaPlanilha.Grande);
                    }
                }
            }
        }
        return texto.ToString();
    }

    private Formato[] LerFormatos(ZipArchive zip)
    {
        Dictionary<int, Formato> proprios = [];
        List<Formato> formatos = [];
        var nasCelulas = false;
        using var xml = Abrir(zip, _parteDosEstilos);
        while (xml?.Read() == true)
        {
            if (xml.LocalName == "cellXfs")
            {
                nasCelulas = xml.NodeType == XmlNodeType.Element && !xml.IsEmptyElement;
            }
            else if (xml is { NodeType: XmlNodeType.Element, LocalName: "numFmt" } && int.TryParse(xml.GetAttribute("numFmtId"), out var id))
            {
                proprios[id] = PeloCodigo(xml.GetAttribute("formatCode") ?? "");
            }
            else if (nasCelulas && xml is { NodeType: XmlNodeType.Element, LocalName: "xf" })
            {
                _ = int.TryParse(xml.GetAttribute("numFmtId"), out var qual);
                formatos.Add(proprios.TryGetValue(qual, out var f) ? f : qual switch { 9 or 10 => Formato.Porcento, (>= 14 and <= 17) or 22 => Formato.Data, _ => Formato.Numero });
            }
        }
        return [.. formatos];
    }

    /// <summary>"dd/mm/yyyy" é data, e "0,00%" é porcentagem. O que está entre aspas ou colchetes é só enfeite: [Red], "R$".</summary>
    private static Formato PeloCodigo(string codigo)
    {
        var letras = new StringBuilder();
        for (var i = 0; i < codigo.Length; i++)
        {
            switch (codigo[i])
            {
                case '"' or '[':
                    var fim = codigo.IndexOf(codigo[i] == '"' ? '"' : ']', i + 1);
                    i = fim < 0 ? codigo.Length : fim;
                    break;
                case '\\' or '_' or '*':
                    i++;
                    break;
                default:
                    letras.Append(char.ToLowerInvariant(codigo[i]));
                    break;
            }
        }
        var limpo = letras.ToString();
        return limpo.Contains('%', StringComparison.Ordinal) ? Formato.Porcento
            : limpo.IndexOfAny(['d', 'y']) < 0 ? Formato.Numero : Formato.Data;
    }

    private AbaLida LerAba(ZipArchive zip, string parte, IProgress<int>? progresso, CancellationToken cancelar)
    {
        List<LinhaDaPlanilha> linhas = [];
        List<string> celulas = [];
        List<(int Linha, int De, int Ate)> mescladas = [];
        var (numero, coluna, oculta, total, letras, cortada) = (0, 0, false, 0, 0L, false);
        using var xml = Abrir(zip, parte) ?? throw new ErroDaPlanilha(ErroDaPlanilha.Estragada);
        while (xml.Read())
        {
            if (xml.NodeType == XmlNodeType.EndElement && xml.LocalName == "row")
            {
                Guardar();
            }
            if (xml.NodeType != XmlNodeType.Element)
            {
                continue;
            }
            switch (xml.LocalName)
            {
                case "row":
                    cancelar.ThrowIfCancellationRequested();
                    // O número pode faltar: então é a seguinte.
                    numero = int.TryParse(xml.GetAttribute("r"), out var n) && n > numero ? n : numero + 1;
                    (coluna, oculta, celulas) = (0, xml.GetAttribute("hidden") is "1" or "true", []);
                    cortada = numero > MaximoDeLinhas;
                    break;
                case "c" when !cortada:
                    // Célula vazia não vem no arquivo: o endereço diz a coluna.
                    var onde = Coluna(xml.GetAttribute("r")) ?? coluna;
                    var valor = Celula(xml);
                    coluna = onde + 1;
                    if (onde < MaximoDeColunas && valor.Length > 0)
                    {
                        while (celulas.Count <= onde)
                        {
                            celulas.Add("");
                        }
                        celulas[onde] = valor;
                    }
                    if (++total > MaximoDeCelulas || (letras += valor.Length) > MaximoDeLetras)
                    {
                        throw new ErroDaPlanilha(ErroDaPlanilha.Grande);
                    }
                    break;
                case "mergeCell" when xml.GetAttribute("ref")?.Split(':') is [var de, var ate] && Linha(de) == Linha(ate) && Linha(de) <= LinhasDeTitulo && Coluna(de) is { } a && Coluna(ate) is { } b && b - a < MaiorTitulo:
                    mescladas.Add((Linha(de), a, b));
                    break;
                default:
                    break;
            }
            if (cortada)
            {
                break;
            }
        }
        progresso?.Report(linhas.Count);
        return new([.. linhas.Select(l => Repetir(l, mescladas))], cortada);

        void Guardar()
        {
            var linha = new LinhaDaPlanilha(numero, celulas) { Oculta = oculta };
            if (!linha.Vazia)
            {
                linhas.Add(linha);
                if (linhas.Count % AvisarACada == 0)
                {
                    progresso?.Report(linhas.Count);
                }
            }
        }
    }

    /// <summary>Um título mesclado vale para as colunas que ele cobre. Nos dados, a célula coberta continua vazia.</summary>
    private static LinhaDaPlanilha Repetir(LinhaDaPlanilha linha, List<(int Linha, int De, int Ate)> mescladas)
    {
        if (linha.Numero > LinhasDeTitulo || mescladas.Find(m => m.Linha == linha.Numero) == default || linha.Celulas.Any(c => c.Length > 0 && !c.Any(char.IsLetter)))
        {
            return linha;
        }
        var celulas = linha.Celulas.ToList();
        foreach (var (_, de, ate) in mescladas.Where(m => m.Linha == linha.Numero && linha.Na(m.De).Length > 0))
        {
            while (celulas.Count <= ate)
            {
                celulas.Add("");
            }
            for (var i = de + 1; i <= ate; i++)
            {
                celulas[i] = celulas[i].Length > 0 ? celulas[i] : celulas[de];
            }
        }
        return linha with { Celulas = celulas };
    }

    private string Celula(XmlReader xml)
    {
        var (tipo, estilo) = (xml.GetAttribute("t") ?? "n", int.TryParse(xml.GetAttribute("s"), out var s) ? s : 0);
        if (xml.IsEmptyElement)
        {
            return "";
        }
        var (fundo, texto, temFormula, temValor) = (xml.Depth, "", false, false);
        while (xml.Read() && xml.Depth > fundo)
        {
            if (xml.NodeType == XmlNodeType.Element && xml.LocalName is "v" or "is")
            {
                (texto, temValor) = (TextoRico(xml), true);
            }
            else if (xml is { NodeType: XmlNodeType.Element, LocalName: "f" })
            {
                temFormula = true;
            }
        }
        if (texto.Length == 0)
        {
            return temFormula && !temValor ? FormulaSemValor : "";
        }
        return tipo switch
        {
            "s" => int.TryParse(texto, out var i) && i >= 0 && i < _textos!.Length ? _textos[i] : throw new ErroDaPlanilha(ErroDaPlanilha.Estragada),
            "b" => texto == "1" ? "Sim" : "Não",
            "n" => TextoEmLinhas.Limpar(Numero(texto, estilo >= 0 && estilo < _formatos!.Length ? _formatos[estilo] : Formato.Numero)),
            _ => TextoEmLinhas.Limpar(texto),
        };
    }

    /// <summary>Do jeito que se escreve no Brasil, para passar pelo mesmo leitor dos campos da tela.</summary>
    private string Numero(string texto, Formato formato)
    {
        if (!decimal.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
        {
            return texto;
        }
        static string Escrever(decimal n) => decimal.Round(n, 6).ToString("0.######", CultureInfo.InvariantCulture).Replace('.', ',');
        if (formato == Formato.Porcento)
        {
            return Escrever(n * 100) + "%";
        }
        const int UltimoDia = 2_958_465;
        // O Excel conta 29/02/1900, que não existiu.
        return formato == Formato.Data && n is >= 1 and <= UltimoDia
            ? (_desde1904 ? new DateOnly(1904, 1, 1) : new DateOnly(1899, 12, n < 60 ? 31 : 30)).AddDays((int)n).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
            : Escrever(n);
    }

    /// <summary>"C5" é a coluna 2.</summary>
    private static int? Coluna(string? endereco)
    {
        var (coluna, letras) = (0, 0);
        while (endereco is not null && letras < endereco.Length && letras < 4 && char.IsAsciiLetter(endereco[letras]))
        {
            coluna = coluna * 26 + (char.ToUpperInvariant(endereco[letras++]) - 'A' + 1);
        }
        return letras == 0 ? null : coluna - 1;
    }

    private static int Linha(string endereco) => int.TryParse(endereco.AsSpan().TrimStart("ABCDEFGHIJKLMNOPQRSTUVWXYZ"), out var n) ? n : 0;

    private static string? Atributo(XmlReader xml, string nome)
    {
        // O r:id muda de prefixo e de endereço entre as variantes do formato.
        for (var i = 0; i < xml.AttributeCount; i++)
        {
            xml.MoveToAttribute(i);
            if (xml.LocalName == nome && xml.Prefix.Length > 0)
            {
                var valor = xml.Value;
                xml.MoveToElement();
                return valor;
            }
        }
        xml.MoveToElement();
        return null;
    }

    private XmlReader? Abrir(ZipArchive zip, string parte) =>
        (zip.GetEntry(parte) ?? zip.Entries.FirstOrDefault(e => string.Equals(e.FullName, parte, StringComparison.OrdinalIgnoreCase))) is { } achada
            ? XmlReader.Create(new Contada(achada.Open(), n => _aberto = _aberto + n <= MaiorAberto ? _aberto + n : throw new ErroDaPlanilha(ErroDaPlanilha.Grande)),
                new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, CloseInput = true, MaxCharactersInDocument = MaiorAberto })
            : null;

    /// <summary>Conta o que sai do zip de verdade: o tamanho que ele declara pode mentir.</summary>
    private sealed class Contada(Stream dentro, Action<int> contar) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            var lidos = dentro.Read(buffer);
            contar(lidos);
            return lidos;
        }

        public override void Flush() { }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                dentro.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
