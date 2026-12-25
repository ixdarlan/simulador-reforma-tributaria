using Simulador.App.Base;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>A página Em aberto: tudo o que a lei ainda não resolveu, com o que mexe na venda aberta em cima.</summary>
public sealed class PontosVM : Observavel
{
    public const string Documento = "https://github.com/ixdarlan/simulador-reforma-tributaria/blob/main/docs/pontos-em-aberto.md";

    public PontosVM(SimuladorVM venda)
    {
        Venda = venda;
        Venda.PropertyChanged += (_, _) => Avisar();
    }

    public SimuladorVM Venda { get; }

    /// <summary>De que venda e de que período são os efeitos em reais.</summary>
    public string DeQue => $"{Textos.NomeDaVenda(Venda.Operacao!)}. Trocar um ponto muda a conta na hora.";

    public IReadOnlyList<PontoDaLei> Outros => [.. PontoDaLei.Todos.Where(p => Venda.Abertos.All(a => a.Codigo != p.Codigo))];

    public string TituloDosOutros => $"Os outros {Outros.Count}";
}
