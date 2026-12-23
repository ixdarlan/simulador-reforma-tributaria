using System.Buffers.Binary;
using System.Text;

namespace Simulador.Relatorio.Pdf;

/// <summary>Uma fonte TrueType, lida só no que é preciso para embuti-la em um PDF.</summary>
internal sealed class FonteTtf
{
    private readonly ushort[] _avancos;
    private readonly Dictionary<char, ushort> _glifos = [];

    public FonteTtf(byte[] dados, string nome, int numero)
    {
        Dados = dados;
        Nome = nome;
        Recurso = $"/F{numero}";
        var tabelas = new Dictionary<string, int>();
        for (var i = 0; i < U16(4); i++)
        {
            var r = 12 + 16 * i;
            tabelas[Encoding.ASCII.GetString(dados, r, 4)] = (int)U32(r + 8);
        }
        var head = tabelas["head"];
        var hhea = tabelas["hhea"];
        UnidadesEm = U16(head + 18);
        Caixa = [I16(head + 36), I16(head + 38), I16(head + 40), I16(head + 42)];
        Ascendente = I16(hhea + 4);
        Descendente = I16(hhea + 6);
        var metricas = U16(hhea + 34);
        _avancos = new ushort[U16(tabelas["maxp"] + 4)];
        for (var g = 0; g < _avancos.Length; g++)
        {
            _avancos[g] = (ushort)U16(tabelas["hmtx"] + 4 * Math.Min(g, metricas - 1));
        }
        LerCaracteres(tabelas["cmap"]);
    }

    public byte[] Dados { get; }
    public string Nome { get; }
    public string Recurso { get; }
    public int UnidadesEm { get; }
    public int[] Caixa { get; }
    public int Ascendente { get; }
    public int Descendente { get; }

    /// <summary>Glifo e caractere de tudo o que foi escrito.</summary>
    public SortedDictionary<ushort, char> Usados { get; } = [];

    public double Largura(string texto, double tamanho) => texto.Sum(c => (long)_avancos[Glifo(c)]) * tamanho / UnidadesEm;

    public int Avanco1000(ushort glifo) => Em1000(_avancos[glifo]);

    public int Em1000(int valor) => (int)Math.Round(valor * 1000.0 / UnidadesEm);

    public string Codificar(string texto)
    {
        var hexa = new StringBuilder();
        foreach (var c in texto)
        {
            var g = Glifo(c);
            Usados.TryAdd(g, c);
            hexa.Append(g.ToString("X4", System.Globalization.CultureInfo.InvariantCulture));
        }
        return hexa.ToString();
    }

    private ushort Glifo(char c) => _glifos.TryGetValue(c, out var g) ? g : _glifos.GetValueOrDefault('?');

    private int U16(int o) => BinaryPrimitives.ReadUInt16BigEndian(Dados.AsSpan(o));

    private int I16(int o) => BinaryPrimitives.ReadInt16BigEndian(Dados.AsSpan(o));

    private uint U32(int o) => BinaryPrimitives.ReadUInt32BigEndian(Dados.AsSpan(o));

    private void LerCaracteres(int cmap)
    {
        // Só o formato 4, plataforma Windows, Unicode: é o que as fontes do sistema trazem.
        var tabela = Enumerable.Range(0, U16(cmap + 2)).Select(i => cmap + 4 + 8 * i)
            .Where(r => U16(r) == 3 && U16(r + 2) == 1).Select(r => cmap + (int)U32(r + 4)).First(s => U16(s) == 4);
        var x2 = U16(tabela + 6);
        int fim = tabela + 14, inicio = fim + x2 + 2, delta = inicio + x2, salto = delta + x2;
        for (var s = 0; s < x2; s += 2)
        {
            for (var c = U16(inicio + s); c <= U16(fim + s) && c != 0xFFFF; c++)
            {
                var r = U16(salto + s);
                var g = r == 0 ? c : U16(salto + s + r + 2 * (c - U16(inicio + s)));
                if (g != 0)
                {
                    _glifos[(char)c] = (ushort)(g + I16(delta + s));
                }
            }
        }
    }
}
