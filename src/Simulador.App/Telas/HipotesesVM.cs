using System.Runtime.CompilerServices;
using Simulador.App.Base;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>Uma pergunta da coluna, com as opções e a marcada, para achar pelo nome.</summary>
public sealed record Escolha(string Nome, IReadOnlyList<string> Opcoes, string Atual);

/// <summary>O que a lei ainda não decidiu, com a escolha de quem usa.</summary>
public sealed class HipotesesVM : Observavel
{
    private const string Personalizado = "personalizado";
    private Hipoteses _h = new();
    private string _cbs = "8,80", _ibs = "17,70";
    private bool _aberta, _revendeMonofasicos;

    /// <summary>Leva o nome do campo quando é texto digitado.</summary>
    public event Action<string>? Mudou;

    public Hipoteses Atual
    {
        get => _h;
        set => Usar(value, "");
    }

    /// <summary>Falso em B, na página Comparar: os períodos das duas vendas precisam ser os mesmos.</summary>
    public bool EscolheOInicio { get; init; } = true;

    public string Titulo => EscolheOInicio ? "Hipóteses" : "Hipóteses de B";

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

    /// <summary>Quem calcula diz se a conta tem revenda de monofásico: sem ela, a pergunta do corte não aparece.</summary>
    public bool RevendeMonofasicos
    {
        get => _revendeMonofasicos;
        set
        {
            if (Mudar(ref _revendeMonofasicos, value))
            {
                Avisar();
            }
        }
    }

    public bool PerguntaDoCorte => RevendeMonofasicos || ComCorte;

    public bool SemCorte { get => !ComCorte; set => Se(value, _h with { CorteNaRevendaDeMonofasicos = null }); }

    public bool ComCorte { get => _h.CorteNaRevendaDeMonofasicos == true; set => Se(value, _h with { CorteNaRevendaDeMonofasicos = true }); }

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

    /// <summary>As perguntas da coluna, com os mesmos nomes de lá.</summary>
    public IReadOnlyList<Escolha> Escolhas =>
    [
        .. EscolheOInicio ? [Pergunta("Início da cobrança", ("Março de 2027, como no acordo do STF", EmMarco), ("Janeiro de 2027, como na lei", EmJaneiro))] : Array.Empty<Escolha>(),
        Pergunta("CBS e IBS somados, de 2029 a 2033", ("26,5%, o limite que a lei quer respeitar", Teto), ("27,91%, a estimativa do Comitê Gestor", Cgibs), ("29,2%, com a CBS de 2027 mantida", Mantida), ("Outra", Outra)),
        Pergunta("CBS e IBS na base do ICMS e do ISS", ("Entram", NovosDentro), ("Ficam fora", NovosFora)),
        Pergunta("ISS na base do PIS e da Cofins", ("Dentro", IssDentro), ("Fora", IssFora)),
        .. PerguntaDoCorte ? [Pergunta("Revenda de monofásicos", ("Alíquota zero, sem o corte (interpretação)", SemCorte), ("10% da alíquota normal, com o corte da LC 224", ComCorte))] : Array.Empty<Escolha>(),
        Pergunta("Metade de um centavo", ("Vai para o centavo par, como na calculadora oficial", ParaPar), ("Vai para cima", ParaCima)),
    ];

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
        "A41" => _h with { CorteNaRevendaDeMonofasicos = ComCorte ? null : true },
        _ => _h with { Arredondamento = ParaPar ? MidpointRounding.AwayFromZero : MidpointRounding.ToEven },
    };

    private static Escolha Pergunta(string nome, params (string Opcao, bool Marcada)[] opcoes) => new(nome, [.. opcoes.Select(o => o.Opcao)], opcoes.First(o => o.Marcada).Opcao);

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
