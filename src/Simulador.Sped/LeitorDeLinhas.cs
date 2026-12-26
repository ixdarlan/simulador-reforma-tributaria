using System.Globalization;
using System.Text;
using System.Text.Unicode;

namespace Simulador.Sped;

/// <summary>
/// Lê um arquivo do SPED linha por linha, sem pôr o arquivo na memória. Só abre os registros pedidos:
/// dos outros, como os lançamentos com histórico, ele acha o fim da linha e segue, sem transformar o conteúdo em texto.
/// </summary>
public sealed class LeitorDeLinhas
{
    /// <summary>Nenhum registro usado chega perto disto. Quem passa não é do SPED, ou foi estragado.</summary>
    public const int MaiorLinha = 64 * 1024;

    internal const string FormatoDaData = "ddMMyyyy";

    /// <summary>Os três bytes da marca de UTF-8, vistos como ISO 8859-1.</summary>
    internal const string MarcaDeUtf8 = "\u00EF\u00BB\u00BF";

    private const string Fim = "9999";
    private const int TamanhoDoRegistro = 4;

    /// <summary>A barra, as quatro letras do registro e a outra barra.</summary>
    private const int Cabeca = TamanhoDoRegistro + 2;

    private const int MaiorNumero = 24;

    private static readonly NumberFormatInfo Virgula = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = " " };

    private readonly Stream _arquivo;
    private readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> _registros;
    private readonly IProgress<decimal>? _progresso;
    private readonly CancellationToken _cancelar;
    private readonly byte[] _bloco = new byte[64 * 1024], _linha = new byte[MaiorLinha];
    private readonly bool _temMarca;
    private readonly long _tamanho;
    private int _pos, _ate, _naLinha;
    private long _lidos;
    private decimal _avisado = -1;
    private bool _acabou;
    private string[] _campos = [];

    public LeitorDeLinhas(Stream arquivo, HashSet<string> registros, IProgress<decimal>? progresso = null, CancellationToken cancelar = default)
    {
        (_arquivo, _registros, _progresso, _cancelar) = (arquivo, registros.GetAlternateLookup<ReadOnlySpan<char>>(), progresso, cancelar);
        _tamanho = arquivo.CanSeek ? arquivo.Length : 0;
        Encher();
        var temMarca = Encoding.Latin1.GetString(_bloco, 0, Math.Min(_ate, MarcaDeUtf8.Length)) == MarcaDeUtf8;
        _pos = temMarca ? MarcaDeUtf8.Length : 0;
        _temMarca = temMarca;
    }

    // O manual pede Latin-1, mas quem salva no Bloco de Notas troca para UTF-8. Texto em Latin-1 com acento não é UTF-8 válido.
    private Encoding Letras(ReadOnlySpan<byte> linha) => _temMarca || (linha.ContainsAnyInRange((byte)0x80, (byte)0xFF) && Utf8.IsValid(linha)) ? Encoding.UTF8 : Encoding.Latin1;

    public string Registro { get; private set; } = "";

    /// <summary>O número da linha no arquivo, para a mensagem de erro.</summary>
    public long Numero { get; private set; }

    /// <summary>Avança até o próximo registro pedido. Falso depois do 9999: dali em diante é assinatura digital, e não texto.</summary>
    public bool Proxima()
    {
        while (!_acabou)
        {
            if (!LerLinha(out var pulada))
            {
                throw new ErroDoSped(ErroDoSped.Cortado);
            }
            Numero++;
            if (pulada)
            {
                continue;
            }
            _campos = Letras(_linha.AsSpan(0, _naLinha)).GetString(_linha, 0, _naLinha).TrimEnd('\r').Split('|');
            Registro = _campos[1];
            if (Registro == Fim)
            {
                _acabou = true;
                _progresso?.Report(1);
                return false;
            }
            return true;
        }
        return false;
    }

    /// <summary>Com o número do manual: o campo 01 é o próprio registro. Vazio quando a linha não tem o campo.</summary>
    public string Campo(int n) => n < _campos.Length ? _campos[n].Trim() : "";

    /// <summary>Campo vazio vale zero.</summary>
    public decimal Valor(int n)
    {
        var texto = Campo(n);
        return texto.Length == 0 ? 0
            : texto.Length <= MaiorNumero && decimal.TryParse(texto, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, Virgula, out var valor) ? valor
            : throw Ilegivel("o valor");
    }

    public DateOnly Data(int n) =>
        DateOnly.TryParseExact(Campo(n), FormatoDaData, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data) ? data : throw Ilegivel("a data");

    private ErroDoSped Ilegivel(string oQue) =>
        new($"Não entendi {oQue} na linha {Numero.ToString("#,0", new NumberFormatInfo { NumberGroupSeparator = "." })} (registro {Registro}). O arquivo pode ter sido editado.");

    /// <summary>Falso no fim do arquivo. Linha sem quebra no fim é linha cortada, a não ser a 9999.</summary>
    private bool LerLinha(out bool pulada)
    {
        _naLinha = 0;
        pulada = false;
        var decidiu = false;
        while (_pos < _ate || Encher())
        {
            var resto = _bloco.AsSpan(_pos, _ate - _pos);
            var quebra = resto.IndexOf((byte)'\n');
            var trecho = quebra < 0 ? resto : resto[..quebra];
            _pos += trecho.Length + (quebra < 0 ? 0 : 1);
            if (!decidiu)
            {
                var falta = Math.Min(Cabeca - _naLinha, trecho.Length);
                Guardar(trecho[..falta]);
                trecho = trecho[falta..];
                if (_naLinha == Cabeca || quebra >= 0)
                {
                    decidiu = true;
                    pulada = !Interessa();
                }
            }
            if (decidiu && !pulada)
            {
                Guardar(trecho);
            }
            if (quebra >= 0)
            {
                return true;
            }
        }
        return decidiu && !pulada && Encoding.Latin1.GetString(_linha, 1, TamanhoDoRegistro) == Fim;
    }

    private bool Interessa()
    {
        if (_naLinha < Cabeca || _linha[0] != '|' || _linha[Cabeca - 1] != '|')
        {
            return false;
        }
        // Sem criar texto: isto roda em cada linha, e o arquivo pode ter milhões.
        Span<char> registro = stackalloc char[TamanhoDoRegistro];
        Encoding.Latin1.GetChars(_linha.AsSpan(1, TamanhoDoRegistro), registro);
        return registro.SequenceEqual(Fim) || _registros.Contains(registro);
    }

    private void Guardar(ReadOnlySpan<byte> trecho)
    {
        if (_naLinha + trecho.Length > MaiorLinha)
        {
            throw new ErroDoSped(ErroDoSped.NaoEhSped);
        }
        trecho.CopyTo(_linha.AsSpan(_naLinha));
        _naLinha += trecho.Length;
    }

    private bool Encher()
    {
        _cancelar.ThrowIfCancellationRequested();
        (_pos, _ate) = (0, _arquivo.Read(_bloco));
        _lidos += _ate;
        if (_tamanho > 0 && _progresso is not null)
        {
            var parte = decimal.Round((decimal)_lidos / _tamanho, 2);
            if (parte != _avisado)
            {
                _avisado = parte;
                _progresso.Report(parte);
            }
        }
        return _ate > 0;
    }
}
