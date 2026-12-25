using System.Runtime.CompilerServices;
using Simulador.App.Base;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>O que a lei ainda não decidiu, com a escolha de quem usa.</summary>
public sealed class HipotesesVM : Observavel
{
    private const string Personalizado = "personalizado";
    private Hipoteses _h = new();
    private string _cbs = "8,80", _ibs = "17,70";
    private bool _aberta;

    /// <summary>Leva o nome do campo quando é texto digitado.</summary>
    public event Action<string>? Mudou;

    public Hipoteses Atual
    {
        get => _h;
        set => Usar(value, "");
    }

    /// <summary>A coluna está na tela, ao lado da conta.</summary>
    public bool Aberta { get => _aberta; set => Mudar(ref _aberta, value); }

    public bool RepassarTudo { get => _h.Preco == HipoteseDePreco.RepassarTudo; set => Se(value, _h with { Preco = HipoteseDePreco.RepassarTudo }); }

    public bool SegurarPreco { get => !RepassarTudo; set => Se(value, _h with { Preco = HipoteseDePreco.SegurarPreco }); }

    public bool EmMarco { get => _h.InicioDaCobranca == Hipoteses.Marco; set => Se(value, _h with { InicioDaCobranca = Hipoteses.Marco }); }

    public bool EmJaneiro { get => !EmMarco; set => Se(value, _h with { InicioDaCobranca = Hipoteses.Janeiro }); }

    public bool Teto { get => Cenario(); set => Cenario(value); }

    public bool Cgibs { get => Cenario(); set => Cenario(value); }

    public bool Mantida { get => Cenario(); set => Cenario(value); }

    public bool Outra { get => _h.Cenario == Personalizado; set => Se(value, Digitada(_h with { Cenario = Personalizado })); }

    public bool NovosDentro { get => _h.NovosNaBaseDoIcmsEIss; set => Se(value, _h with { NovosNaBaseDoIcmsEIss = true }); }

    public bool NovosFora { get => !NovosDentro; set => Se(value, _h with { NovosNaBaseDoIcmsEIss = false }); }

    public bool IssDentro { get => !_h.IssForaDoPisCofins; set => Se(value, _h with { IssForaDoPisCofins = false }); }

    public bool IssFora { get => _h.IssForaDoPisCofins; set => Se(value, _h with { IssForaDoPisCofins = true }); }

    public bool ParaPar { get => _h.Arredondamento == MidpointRounding.ToEven; set => Se(value, _h with { Arredondamento = MidpointRounding.ToEven }); }

    public bool ParaCima { get => !ParaPar; set => Se(value, _h with { Arredondamento = MidpointRounding.AwayFromZero }); }

    public string Cbs { get => _cbs; set => Digitar(ref _cbs, value); }

    public string Ibs { get => _ibs; set => Digitar(ref _ibs, value); }

    public string Erro => !Outra
        ? ""
        : (_cbs.Trim().Length > 0 && _h.CbsPersonalizada is null) || (_ibs.Trim().Length > 0 && _h.IbsPersonalizado is null)
            ? FormularioVM.NaoEntendi
            : _h is { CbsPersonalizada: >= 0 and <= 50, IbsPersonalizado: >= 0 and <= 50 }
                ? ""
                : "Informe a CBS e o IBS, de 0% a 50%.";

    /// <summary>Quantas estão fora do padrão.</summary>
    public int Trocadas => Textos.ForaDoPadrao(_h).Count;

    public bool TemMudanca => Trocadas > 0;

    /// <summary>A forma de preço não é uma dúvida da lei: voltar ao padrão não mexe nela.</summary>
    public void VoltarAoPadrao() => Atual = new Hipoteses { Preco = _h.Preco };

    /// <summary>Troca a escolha de um ponto em aberto pela outra possível.</summary>
    public void Trocar(string ponto) => Atual = ponto switch
    {
        "A1" => _h with { InicioDaCobranca = EmMarco ? Hipoteses.Janeiro : Hipoteses.Marco },
        "A4" => _h with { Cenario = _h.Cenario switch { "cgibs" => "mantida", "mantida" => "teto", _ => "cgibs" } },
        "A9" => _h with { NovosNaBaseDoIcmsEIss = !_h.NovosNaBaseDoIcmsEIss },
        "A14" => _h with { IssForaDoPisCofins = !_h.IssForaDoPisCofins },
        _ => _h with { Arredondamento = ParaPar ? MidpointRounding.AwayFromZero : MidpointRounding.ToEven },
    };

    private bool Cenario([CallerMemberName] string nome = "") => _h.Cenario == nome.ToLowerInvariant();

    private void Cenario(bool ligado, [CallerMemberName] string nome = "") => Se(ligado, _h with { Cenario = nome.ToLowerInvariant() });

    // Um botão de opção avisa também quando se apaga. Só interessa o que acendeu.
    private void Se(bool ligado, Hipoteses nova)
    {
        if (ligado)
        {
            Atual = nova;
        }
    }

    private void Digitar(ref string campo, string valor, [CallerMemberName] string nome = "")
    {
        if (campo != valor)
        {
            campo = valor;
            Usar(Digitada(_h), nome);
            Avisar(nameof(Erro));
        }
    }

    private void Usar(Hipoteses nova, string campo)
    {
        if (nova == _h)
        {
            return;
        }
        _h = nova;
        if (nova.Cenario == Personalizado)
        {
            Escrever(ref _cbs, nova.CbsPersonalizada);
            Escrever(ref _ibs, nova.IbsPersonalizado);
        }
        Avisar();
        Mudou?.Invoke(campo);
    }

    private Hipoteses Digitada(Hipoteses h) => h with { CbsPersonalizada = FormatoBr.Ler(_cbs), IbsPersonalizado = FormatoBr.Ler(_ibs) };

    // Não reescreve o que a pessoa está digitando: "8," e "8,0" valem o mesmo número.
    private static void Escrever(ref string campo, decimal? valor)
    {
        if (valor is { } v && FormatoBr.Ler(campo) != v)
        {
            campo = FormatoBr.Aliquota(v);
        }
    }
}
