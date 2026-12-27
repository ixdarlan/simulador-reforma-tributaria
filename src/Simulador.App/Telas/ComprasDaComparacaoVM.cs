using System.Runtime.CompilerServices;
using Simulador.App.Base;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>As compras de Comparar: as mesmas nos dois lados.</summary>
public sealed class ComprasDaComparacaoVM : Observavel
{
    private const decimal MaiorValor = 999_999_999.99m;

    private string _valor = "", _icms = "";
    private bool _semPisCofins;
    private Dictionary<string, string> _erros = [];

    public event Action? Mudou;

    public string Valor { get => _valor; set => Gravar(ref _valor, value); }

    public string Icms { get => _icms; set => Gravar(ref _icms, value); }

    public bool SemPisCofins { get => _semPisCofins; set => Gravar(ref _semPisCofins, value); }

    public ErrosDoFormulario Erros => new(_erros);

    /// <summary>Os nomes que estão na tela.</summary>
    internal IReadOnlyList<string> CamposErrados =>
        [.. new[] { (nameof(Valor), "Compras"), (nameof(Icms), "ICMS das compras") }.Where(c => _erros.ContainsKey(c.Item1)).Select(c => c.Item2)];

    /// <summary>Nulo com campo errado. Sem valor, são compras de zero: a conta é só sobre a venda.</summary>
    internal ComprasDaVenda? Montar()
    {
        _erros = [];
        var valor = Ler(nameof(Valor), _valor, MaiorValor, "O programa calcula valores de até R$ 999.999.999,99.");
        var icms = Ler(nameof(Icms), _icms, 40, "Confira a alíquota: passou de 40%.");
        Avisar(nameof(Erros));
        return _erros.Count > 0 ? null : new(valor, icms, SemPisCofins);
    }

    private decimal Ler(string campo, string texto, decimal maior, string passou)
    {
        texto = texto.Trim();
        decimal? valor = texto.Length == 0 ? 0 : FormatoBr.Ler(texto);
        var erro = valor is null ? FormularioVM.NaoEntendi : valor < 0 ? "Use valores positivos." : valor > maior ? passou : null;
        if (erro is not null)
        {
            _erros[campo] = erro;
        }
        return valor ?? 0;
    }

    private void Gravar<T>(ref T campo, T valor, [CallerMemberName] string nome = "")
    {
        if (Mudar(ref campo, valor, nome))
        {
            Mudou?.Invoke();
        }
    }
}
