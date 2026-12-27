using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using Simulador.Motor;

namespace Simulador.Empresa;

/// <summary>
/// A conta de cada grupo em todos os períodos, guardada: com lista grande, mudar um não refaz os outros.
/// A chave é o próprio objeto do grupo, que não muda depois de criado, e o que a empresa e as hipóteses dizem dele.
/// A memória não fica: quem a abre faz a conta daquele grupo de novo.
/// </summary>
internal static class ContasGuardadas
{
    /// <summary>Repassando e segurando, e a anterior de cada uma, para quem volta atrás.</summary>
    private const int Condicoes = 4;

    /// <summary>Com menos que isto a fazer, dividir entre os processadores custa mais do que rende.</summary>
    private const int PoucasContas = 64;

    private static readonly ConditionalWeakTable<ITabelas, ConditionalWeakTable<Grupo, Guardada[]>> PorTabelas = [];

    private readonly record struct Condicao(RegimeVendedor Regime, DadosDoSimples? Simples, bool PorForaDoDas, decimal Repasse, Hipoteses Hipoteses)
    {
        /// <summary>O que a empresa responde por tipo de monofásico e entra neste grupo.</summary>
        public (PapelDoVendedor, TipoDeRevenda?, AtividadeDoComprador?) Monofasico { get; init; }

        public Condicao Para(Operacao op) => this with { Monofasico = (op.Papel, op.Revenda, op.AtividadeDoComprador) };
    }

    /// <param name="Linhas">Hoje e cada período.</param>
    /// <param name="Avisos">O que a venda tem a dizer, refeito só junto com a conta.</param>
    public readonly record struct Conta(CalculoDaEmpresa.Linha[] Linhas, IReadOnlyList<Aviso> Avisos);

    private sealed record Guardada(Condicao Condicao, Conta Conta);

    /// <summary>Hoje e cada período de cada grupo, na ordem em que vieram.</summary>
    /// <param name="grupos">O da empresa, que é a chave, e o mesmo grupo como a conta o vê.</param>
    public static Conta[] De(IReadOnlyList<(Grupo Original, Grupo DaConta)> grupos, DadosDaEmpresa e, Hipoteses h, ITabelas t)
    {
        var guardadas = PorTabelas.GetValue(t, _ => []);
        // Na compra o preço anda sempre com o imposto do fornecedor: repassar ou segurar não a muda.
        var venda = new Condicao(e.Regime, e.Simples, e.PorForaDoDas, 0, h);
        var compra = venda with { Repasse = e.RepasseDosFornecedores, Hipoteses = h with { Preco = HipoteseDePreco.RepassarTudo } };

        var contas = new Conta[grupos.Count];
        List<int> faltam = [];
        for (var i = 0; i < grupos.Count; i++)
        {
            var (original, daConta) = grupos[i];
            var condicao = (daConta.Area == Area.Vendas ? venda : compra).Para(daConta.Operacao);
            if (guardadas.TryGetValue(original, out var dele) && Array.Find(dele, g => g.Condicao == condicao) is { } achada)
            {
                contas[i] = achada.Conta;
            }
            else
            {
                faltam.Add(i);
            }
        }

        void Fazer(int i)
        {
            var (original, daConta) = grupos[i];
            var vende = daConta.Area == Area.Vendas;
            var condicao = (vende ? venda : compra).Para(daConta.Operacao);
            var feitas = vende ? CalculoDaEmpresa.DaVenda(daConta, e, h, t) : CalculoDaEmpresa.DaCompra(daConta, e, h, t);
            contas[i] = new([.. feitas.Select(l => l with { Memoria = [] })], vende ? Comparador.AvisosDaEmpresa(daConta.Operacao, h, t) : Comparador.AvisosDoCredito(daConta.Operacao, h, t));
            // Se duas linhas de execução guardarem ao mesmo tempo, uma se perde e é refeita depois.
            Guardada[] antes = guardadas.TryGetValue(original, out var dele) ? dele : [];
            guardadas.AddOrUpdate(original, [new(condicao, contas[i]), .. antes.Where(g => g.Condicao != condicao).Take(Condicoes - 1)]);
        }

        Dividir(faltam, Fazer, faltam.Count);
        return contas;
    }

    /// <summary>Faz cada um, dividindo entre os processadores quando a lista é grande.</summary>
    /// <param name="linhas">O tamanho da lista que cada um percorre.</param>
    public static void Dividir(IEnumerable<int> quais, Action<int> fazer, int linhas)
    {
        if (linhas <= PoucasContas)
        {
            foreach (var i in quais)
            {
                fazer(i);
            }
            return;
        }
        try
        {
            Parallel.ForEach(quais, fazer);
        }
        catch (AggregateException erros)
        {
            // Quem abre um arquivo trata o erro pelo tipo dele.
            ExceptionDispatchInfo.Throw(erros.InnerExceptions[0]);
        }
    }
}
