using System.Text;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.Cli;

/// <summary>As páginas de docs/gerado. Nenhuma é escrita à mão, para nunca discordar do programa.</summary>
internal static class Documentos
{
    private const string Topo = "<!-- Gerado por `simulador tudo`. Não edite à mão. -->\n\n";

    public static IEnumerable<(string Nome, string Conteudo)> Gerar(TabelasEmbutidas t, string pastaDosExemplos)
    {
        yield return ("aliquotas.md", Aliquotas(t));
        var texto = new StringBuilder(Topo).Append("# Exemplos calculados\n\nCada um está em [`exemplos/`](../../exemplos). Valores em reais.\n");
        foreach (var arquivo in Directory.GetFiles(pastaDosExemplos, "*.json").Order(StringComparer.Ordinal))
        {
            var nome = Path.GetFileNameWithoutExtension(arquivo);
            var caso = ArquivoDeCaso.Ler(File.ReadAllText(arquivo), t) ?? throw new InvalidDataException($"{arquivo} não abre.");
            var r = Comparador.Comparar(caso.Operacao, caso.Hipoteses, t);
            texto.Append($"\n## {nome}\n\n{Textos.DescreverVenda(caso.Operacao)}.\n\n{Textos.Frase(r, caso.Hipoteses)}\n");
            if (r.Periodos.Count == 0)
            {
                continue;
            }
            texto.Append($"\n![Régua da transição de {nome}](figuras/{nome}.svg)\n\n{Tabela(TabelaDoResultado.Montar(r))}");
            yield return ($"figuras/{nome}.svg", Exportacao.ReguaSvg(r, Textos.DescreverVenda(caso.Operacao)));
        }
        yield return ("exemplos.md", texto.ToString());
    }

    public static string Aliquotas(TabelasEmbutidas t)
    {
        var texto = new StringBuilder(Topo).Append($"# Alíquotas do programa\n\nTabelas de {t.Versao}. São {t.Todos.Count} valores, cada um com vigência, situação e fonte.\n");
        foreach (var assunto in t.Todos.GroupBy(p => p.Assunto))
        {
            texto.Append($"\n## {assunto.Key}\n\n| Parâmetro | Valor | De | Até | Situação | Regra | Fonte |\n|---|--:|---|---|---|---|---|\n");
            foreach (var p in assunto)
            {
                var valor = p.Unidade == "%" ? FormatoBr.Porcento(p.Valor) : $"{FormatoBr.Aliquota(p.Valor)} {p.Unidade}";
                texto.Append($"| `{p.Id}` | {valor} | {FormatoBr.Data(p.De)} | {FormatoBr.Data(p.Ate)} | {p.Situacao.Nome()} | {p.Regra} | {string.Join("; ", p.Fontes.Select(f => $"[{f.Norma}]({f.Url})"))} |\n");
            }
        }
        return texto.ToString();
    }

    private static string Tabela(TabelaDoResultado t)
    {
        var texto = new StringBuilder("| | ").AppendJoin(" | ", t.Colunas).Append(" |\n|---|").Append(string.Concat(t.Colunas.Select(_ => "--:|"))).Append('\n');
        foreach (var linha in t.Linhas)
        {
            var forte = linha.Tipo == TipoDeLinha.Total ? "**" : "";
            texto.Append($"| {forte}{linha.Titulo}{forte} | ").AppendJoin(" | ", t.Colunas.Select((_, c) => forte + TabelaDoResultado.Escrever(linha, c) + forte)).Append(" |\n");
        }
        return texto.Append("| Situação | ").AppendJoin(" | ", t.SituacaoDasColunas.Select(s => s.Nome())).Append(" |\n").ToString();
    }
}
