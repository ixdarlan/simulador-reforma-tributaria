using System.Text;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.Empresa;

/// <param name="Conta">A venda por esse preço no período, com a memória.</param>
/// <param name="MudancaNaSobra">Quanto fica a mais ou a menos do que hoje, depois dos impostos da venda.</param>
public sealed record PrecoNovo(Apuracao Conta, decimal MudancaNaSobra)
{
    public string Periodo => Conta.Periodo;

    /// <summary>O da etiqueta: o que o comprador paga.</summary>
    public decimal Preco => Conta.PrecoFinal;
}

/// <param name="Hoje">Nulo quando o produto fica sem preço novo.</param>
/// <param name="Motivo">Por que não há preço novo. Vazio quando há.</param>
public sealed record LinhaDePreco(ProdutoDaLista Produto, ProdutoClassificado Classificado, Apuracao? Hoje, IReadOnlyList<PrecoNovo> Precos, string Motivo)
{
    public string Nome => Classificado.Nome;
}

/// <summary>
/// O preço novo de cada produto da loja em cada período, repassando o imposto: sobra o mesmo que hoje.
/// A venda é a da loja, ao consumidor final e no próprio estado, com o regime da venda que está aberta.
/// </summary>
public sealed record TabelaDePrecos(IReadOnlyList<string> Periodos, IReadOnlyList<LinhaDePreco> Linhas)
{
    public const string SemPrecoNovo = "sem preço novo";

    public const string Projecao = "Os preços de 2029 em diante são projeção.";

    public const string Premissas = "O preço da lista é lido como o de antes da CBS, com PIS e Cofins dentro. A conta não olha o crédito das compras nem o custo do produto.";

    private const int NomeNoPapel = 45;

    // O teto do Validador: acima disso os impostos não cabem na conta.
    private const decimal MaiorPreco = 999_999_999.99m;

    /// <param name="modelo">A venda aberta: dela vêm o regime, o estado e o ICMS de quem a lista não diz.</param>
    /// <param name="escolhas">Para o NCM com mais de uma regra, a escolhida de cada linha, pela posição na lista.</param>
    public static TabelaDePrecos Calcular(IReadOnlyList<ProdutoDaLista> produtos, Operacao modelo, Hipoteses h, bool terminarEm90,
        ITabelas t, BuscaDeProdutos busca, IReadOnlyDictionary<int, string>? escolhas = null)
    {
        h = h with { Preco = HipoteseDePreco.RepassarTudo };
        Periodo[] periodos = [.. t.Periodos(h.InicioDaCobranca).Where(p => !p.EhTeste)];
        var classificados = ClassificacaoEmLote.Classificar(produtos.Select(p => new ItemDoCadastro(p.Nome, p.Codigo)), busca);
        return new([.. periodos.Select(p => p.Id)], [.. produtos.Select((produto, i) =>
        {
            var c = classificados[i];
            if (escolhas?.GetValueOrDefault(i) is { } chave && c.Opcoes.FirstOrDefault(o => ClassificacaoEmLote.Chave(o) == chave) is { } escolhida)
            {
                c = c with { Escolhido = escolhida };
            }
            LinhaDePreco Sem(string motivo) => new(produto, c, null, [], motivo);

            if (produto.Preco is not { } preco)
            {
                return Sem("Sem preço na lista.");
            }
            if (preco > MaiorPreco)
            {
                return Sem("O programa calcula preços de até R$ 999.999.999,99.");
            }
            if (c.Escolhido is not { } e)
            {
                return Sem(c.Situacao switch
                {
                    SituacaoDoCadastro.SemCodigo => "Sem NCM.",
                    SituacaoDoCadastro.PedeEscolha => $"Este NCM tem {c.Opcoes.Count} regras: escolha qual é.",
                    _ => "Esse NCM não existe.",
                });
            }
            if (e.Servico)
            {
                return Sem("É um serviço: esta tabela é só de mercadorias. Use Uma venda.");
            }
            if (produto.IcmsIlegivel)
            {
                return Sem("Não entendi o ICMS desta linha.");
            }
            var venda = Venda(modelo, preco, produto.Icms, e);
            if (Comparador.MotivoSemConta(venda, h, t) is { } motivo)
            {
                return Sem(motivo);
            }
            var hoje = CalculoHoje.Calcular(venda, h, t);
            var contas = Comparador.Periodos(venda, h, t).ToDictionary(a => a.Periodo);
            return new(produto, c, hoje, [.. periodos.Select(p =>
            {
                var conta = contas[p.Id];
                if (terminarEm90 && TerminarEm90(conta.PrecoFinal) is var redondo && redondo != conta.PrecoFinal)
                {
                    conta = CalculoReforma.CalcularComPrecoFinal(redondo, venda, p, h, t);
                }
                return new PrecoNovo(conta, conta.PrecoLiquido - hoje.PrecoLiquido);
            })], "");
        })]);
    }

    /// <summary>A venda de uma unidade no balcão. O PIS e a Cofins e a classificação saem do produto, e não da venda aberta.</summary>
    private static Operacao Venda(Operacao modelo, decimal preco, decimal? icms, ProdutoEncontrado e) => modelo with
    {
        Tipo = TipoOperacao.Mercadoria,
        SemIss = null,
        Valor = preco,
        Frete = 0,
        Seguro = 0,
        Outras = 0,
        Desconto = 0,
        Revenda = modelo.Papel == PapelDoVendedor.Revende ? TipoDeRevenda.Varejo : null,
        Comprador = TipoComprador.ConsumidorFinal,
        CompradorRevende = false,
        AtividadeDoComprador = null,
        ProdutoImportado = false,
        Destino = modelo.Origem,
        Produto = e.Codigo,
        Classificacao = e.Classificacao.Codigo,
        CategoriaDoSeletivo = e.Seletivo?.Id,
        Creditos = null,
        Hoje = new TributosDeHoje { Icms = icms ?? modelo.Hoje.Icms, Fcp = icms is null ? modelo.Hoje.Fcp : 0 },
    };

    /// <summary>O primeiro preço terminado em ,90 que não fica abaixo deste: arredondar não tira da sobra.</summary>
    public static decimal TerminarEm90(decimal preco) => Math.Ceiling(preco - 0.90m) + 0.90m;

    public static bool EhProjecao(string periodo) => string.CompareOrdinal(periodo, "2029") >= 0;

    public static string Coluna(string periodo) => Textos.Curto(periodo) + (EhProjecao(periodo) ? " (projeção)" : "");

    public string Csv(string dataDasTabelas)
    {
        var texto = new StringBuilder("produto;NCM;preço hoje;ICMS (%)");
        foreach (var p in Periodos)
        {
            texto.Append(";preço em ").Append(Coluna(p)).Append(";sobra muda em ").Append(Textos.Curto(p));
        }
        texto.Append(";situação;tabelas de\r\n");
        foreach (var l in Linhas)
        {
            IEnumerable<string> precos = l.Precos.Count == 0 ? Enumerable.Repeat("", Periodos.Count * 2)
                : l.Precos.SelectMany(p => new[] { FormatoBr.Numero(p.Preco), FormatoBr.Numero(p.MudancaNaSobra) });
            string[] celulas =
            [
                l.Nome, l.Classificado.Codigo, l.Produto.Preco is { } preco ? FormatoBr.Numero(preco) : "", l.Produto.Icms is { } icms ? FormatoBr.SemZeros(icms) : "",
                .. precos, l.Motivo.Length == 0 ? "Calculado" : "Sem preço novo: " + l.Motivo, dataDasTabelas,
            ];
            texto.AppendJoin(';', celulas.Select(ClassificacaoEmLote.Celula)).Append("\r\n");
        }
        return texto.Append(ClassificacaoEmLote.Celula(Projecao)).Append("\r\n").Append(ClassificacaoEmLote.Celula(Premissas)).Append("\r\n").ToString();
    }

    /// <summary>A lista para imprimir, com o preço de um período. Só preços: nada de alíquota nem de receita de quem vende.</summary>
    /// <param name="periodo">O que a tabela não tem vira o primeiro: os períodos mudam com o começo da cobrança.</param>
    public FolhaDeTabela Folha(string periodo)
    {
        var indice = Math.Max(0, Periodos.ToList().IndexOf(periodo));
        periodo = Periodos[indice];
        var sem = Linhas.Where(l => l.Precos.Count == 0).ToList();
        return new(
            "Tabela de preços novos",
            $"Preços de {Textos.Curto(periodo)}, com o imposto repassado.",
            Linhas.Count - sem.Count == 1 ? "1 produto com preço novo." : $"{Linhas.Count - sem.Count} produtos com preço novo.",
            Projecao,
            ["Hoje", Coluna(periodo)],
            [.. Linhas.Select(l => (Cortar(l.Nome), (IReadOnlyList<string>)
                [l.Produto.Preco is { } preco ? FormatoBr.Numero(preco) : "", l.Precos.Count == 0 ? SemPrecoNovo : FormatoBr.Numero(l.Precos[indice].Preco)], false))],
            [
                .. sem.Count == 0 ? [] : new (string, IReadOnlyList<string>)[] { ("Sem preço novo", [.. sem.Select(l => $"{Cortar(l.Nome)}: {l.Motivo}")]) },
                ("Como ler", [Premissas]),
            ])
        {
            PrimeiraColuna = 300,
        };
    }

    private static string Cortar(string nome) => nome.Length <= NomeNoPapel ? nome : $"{nome[..NomeNoPapel]}…";
}
