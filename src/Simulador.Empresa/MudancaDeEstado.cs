using Simulador.Motor;

namespace Simulador.Empresa;

public static class MudancaDeEstado
{
    /// <summary>
    /// A empresa passa a ser de outro estado. O que ela vende ou compra dentro do estado vai junto, com o ICMS de lá,
    /// a não ser que alguém tenha digitado outro.
    /// </summary>
    public static DadosDaEmpresa ComEstado(this DadosDaEmpresa e, string uf, ITabelas t)
    {
        if (uf == e.Uf)
        {
            return e;
        }
        Grupo Mudar(Grupo g)
        {
            var op = g.Operacao;
            string Novo(string estado) => estado == e.Uf ? uf : estado;
            var nova = op with { Origem = Novo(op.Origem), Destino = Novo(op.Destino) };
            var padrao = op.Tipo == TipoOperacao.Mercadoria && (op.Hoje.Icms, op.Hoje.Fcp) == (t.IcmsInterno(op.Destino).Valor, t.Fcp(op.Destino).Valor);
            return g with
            {
                Operacao = padrao ? nova with { Hoje = nova.Hoje with { Icms = t.IcmsInterno(nova.Destino).Valor, Fcp = t.Fcp(nova.Destino).Valor } } : nova,
            };
        }
        return e with { Uf = uf, Grupos = [.. e.Grupos.Select(Mudar)] };
    }
}
