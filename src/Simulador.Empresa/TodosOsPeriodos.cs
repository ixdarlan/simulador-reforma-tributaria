using System.Globalization;
using System.Text;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.Empresa;

/// <summary>A transição inteira: um mês da empresa em cada período, lado a lado, na tela e em um arquivo.</summary>
public static partial class PaginasDaEmpresa
{
    /// <summary>Há o que a conta não calcula: os números não são o total da empresa.</summary>
    public static bool Parcial(ContasDaEmpresa c) =>
        c.Resultado.ForaDaConta.Count > 0
        || c.Empresa.VendasComStFora > 0 || c.Empresa.ComprasComStFora > 0
        || c.Resultado.Avisos.Any(a => a.Codigo is "sublimite" or "falta-responder");

    public static PaginaDaEmpresa Transicao(ContasDaEmpresa c, string periodo)
    {
        var meses = Meses(c);
        List<LinhaDaPagina> linhas = [.. LinhasDaTransicao(c).Select(l => new LinhaDaPagina(l.Titulo, [.. meses.Select(m => Do(m, l.Id))], Forte: l.Id == "sobra"))];
        var comSaldo = meses.Any(m => m.SaldoCredor > 0);
        if (comSaldo)
        {
            linhas.Add(new("Saldo credor", [.. meses.Select(m => Do(m, "saldoCredor"))]));
        }
        linhas.Add(new("Situação", [.. meses.Select(m => new Celula(m.Situacao.Nome()))], Apoio: true));
        TabelaDaPagina tabela = new("Por mês", [.. meses.Select(m => Textos.NaRegua(m.Periodo))], linhas);
        var resposta = $"De hoje a {meses[^1].Periodo}, um mês da empresa em cada período.";
        // A tabela vai de hoje ao fim, e a condição do preço é a de um período só: ela diz qual.
        var condicao = CondicaoDoPreco(c, periodo);
        if (condicao.Length > 0)
        {
            condicao = $"Em {Quando(c.Mes(periodo))}: {Minuscula(condicao)}";
        }
        return ComOSaldoDoEmpate(c, Avisar(c, new(Parcial(c) ? "Parcial: " + Minuscula(resposta) : resposta, condicao, Estimativa,
            IndicadoresDaEmpresa.DaEmpresa(c.Resultado, c.Empate, periodo), tabela)
        {
            DoArquivo = comSaldo ? ComASobraDeSempre(tabela, "Sobra", [.. meses.Select(m => new Celula(FormatoBr.Numero(m.SobraComSaldo)))], "Saldo credor") : null,
        }));
    }

    /// <summary>
    /// O arquivo com todos os períodos, com o que se precisa para ler os números fora do programa: a empresa, as premissas,
    /// o que ficou fora da conta e os avisos.
    /// </summary>
    public static string TransicaoEmCsv(ContasDaEmpresa c, string versaoDoPrograma, string dataDasTabelas)
    {
        var (e, meses) = (c.Empresa, Meses(c));
        var texto = new StringBuilder();
        void Linha(params string[] celulas) => texto.AppendJoin(';', celulas).Append("\r\n");
        static string T(string valor) => ClassificacaoEmLote.Celula(valor);
        static string N(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');

        Linha(Parcial(c) ? "Todos os períodos (parcial)" : "Todos os períodos");
        Linha("empresa", T(e.Nome));
        Linha("regime", e.Regime.Nome());
        Linha("estado", T(e.Uf));
        if (e.Simples is { } s)
        {
            Linha("receita em 12 meses", N(s.Receita12Meses));
            Linha("CBS e IBS", e.PorForaDoDas ? "por fora do DAS" : "dentro do DAS");
        }
        if (e.AnoDosDados is { } ano)
        {
            Linha("ano dos dados", ano.ToString(CultureInfo.InvariantCulture));
        }
        Linha("tabelas de", dataDasTabelas);
        Linha("programa", versaoDoPrograma);

        Linha();
        Linha("Premissas");
        Linha(T("Um mês médio, com a mesma quantidade vendida e comprada em todos os períodos."));
        Linha(T(e.Regime == RegimeVendedor.SimplesNacional ? "A conta mantém o preço de compra de hoje."
            : $"Da mudança de imposto dos fornecedores, {N(e.RepasseDosFornecedores)}% chega ao preço de compra."));
        foreach (var (premissa, _) in Textos.HipotesesUsadas(c.Hipoteses, _ => ""))
        {
            Linha(T(premissa.Trim()));
        }

        Linha();
        Linha(["R$ por mês", .. meses.Select(m => Textos.Curto(m.Periodo))]);
        foreach (var (titulo, id) in LinhasDaTransicao(c))
        {
            // A sobra do arquivo continua somando o saldo credor, como sempre somou.
            Linha([titulo, .. meses.Select(m => N(id == "sobra" ? m.SobraComSaldo : m.Valor(id)))]);
        }
        Linha(["situação", .. meses.Select(m => m.Situacao.Nome())]);
        if (meses.Any(m => m.SaldoCredor > 0))
        {
            Linha(["Saldo credor", .. meses.Select(m => N(m.SaldoCredor))]);
            Linha(["Sobra" + ComoNaTela, .. meses.Select(m => N(m.Sobra))]);
        }

        var fora = c.Resultado.ForaDaConta;
        if (fora.Count > 0 || e.VendasComStFora > 0 || e.ComprasComStFora > 0)
        {
            Linha();
            Linha("Fora da conta", "área", "R$ por mês", "motivo");
            foreach (var g in fora)
            {
                Linha(T(g.Nome), g.Area.ToString().ToLowerInvariant(), N(g.Operacao.ValorDaOperacao), T(CalculoDaEmpresa.MotivoSemConta(g, c.Hipoteses, c.Tabelas) ?? ""));
            }
            foreach (var (valor, area) in new[] { (e.VendasComStFora, "vendas"), (e.ComprasComStFora, "compras") })
            {
                if (valor > 0)
                {
                    Linha("Itens com ICMS-ST na EFD", area, N(valor.Value), "");
                }
            }
        }

        Linha();
        foreach (var aviso in Avisos(c))
        {
            Linha(T(aviso));
        }
        Linha(Estimativa);
        return texto.ToString();
    }

    private static List<MesDaEmpresa> Meses(ContasDaEmpresa c) => [c.Hoje, .. c.Resultado.Periodos];

    private static IEnumerable<(string Titulo, string Id)> LinhasDaTransicao(ContasDaEmpresa c)
    {
        yield return ("Vendas", "vendas");
        if (c.Grupos(Area.Compras).Any())
        {
            yield return ("Compras depois do crédito", "compras.custo");
        }
        if (c.Grupos(Area.Despesas).Any())
        {
            yield return ("Despesas depois do crédito", "despesas.custo");
        }
        yield return ("Créditos das compras", "creditos");
        yield return ("Impostos a recolher", "aRecolher");
        yield return ("Sobra", "sobra");
    }

    private static string Minuscula(string texto) => char.ToLowerInvariant(texto[0]) + texto[1..];
}
