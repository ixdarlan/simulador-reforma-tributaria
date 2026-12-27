using Simulador.App.Base;

namespace Simulador.App.Telas;

/// <summary>Os nomes que o relatório em PDF leva. Ficam só enquanto o programa está aberto.</summary>
public sealed class IdentificacaoVM : Observavel
{
    private string _cliente = "", _responsavel = "";

    public string Cliente { get => _cliente; set => Mudar(ref _cliente, value); }

    public string Responsavel { get => _responsavel; set => Mudar(ref _responsavel, value); }
}
