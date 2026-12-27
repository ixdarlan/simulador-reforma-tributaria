using Simulador.App.Base;

namespace Simulador.App.Telas;

/// <summary>Os nomes que o relatório em PDF leva. Ficam só enquanto o programa está aberto.</summary>
public sealed class IdentificacaoVM : Observavel
{
    private string _cliente = "", _responsavel = "";
    private bool _aberta;

    /// <summary>Os campos ficam recolhidos até serem pedidos: o formulário da venda cabe sem rolar.</summary>
    public bool Aberta
    {
        get => _aberta;
        set
        {
            if (Mudar(ref _aberta, value))
            {
                Avisar(nameof(Acao));
            }
        }
    }

    public string Acao => Aberta ? "Fechar identificação" : "Identificar no PDF";

    public string Cliente { get => _cliente; set => Mudar(ref _cliente, value); }

    public string Responsavel { get => _responsavel; set => Mudar(ref _responsavel, value); }
}
