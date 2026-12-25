using System.Globalization;
using System.Security;
using System.Text;
using Simulador.Motor;

namespace Simulador.Relatorio;

/// <summary>O resultado em texto, planilha e desenho.</summary>
public static class Exportacao
{
    /// <summary>Uma linha por valor, com ponto e vírgula: abre direto no Excel em português.</summary>
    public static string Csv(Resultado r)
    {
        var tabela = TabelaDoResultado.Montar(r);
        var texto = new StringBuilder("período;item;valor;unidade;situação\r\n");
        for (var c = 0; c < tabela.Colunas.Count; c++)
        {
            foreach (var linha in tabela.Linhas.Where(l => l.Valores[c] is not null))
            {
                var valor = linha.Valores[c]!.Value.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');
                texto.Append(tabela.Colunas[c]).Append(';').Append(linha.Titulo).Append(';').Append(valor).Append(';')
                    .Append(linha.Tipo == TipoDeLinha.Percentual ? "%" : "R$").Append(';').Append(linha.Situacoes[c]?.Nome()).Append("\r\n");
            }
        }
        return texto.ToString();
    }

    /// <summary>A tabela com tabulações, para colar em planilha ou e-mail.</summary>
    public static string TabelaParaColar(TabelaDoResultado t)
    {
        var texto = new StringBuilder("\t").AppendJoin('\t', t.Colunas).Append("\r\n");
        foreach (var linha in t.Linhas)
        {
            texto.Append(linha.Titulo).Append('\t').AppendJoin('\t', t.Colunas.Select((_, c) => TabelaDoResultado.Escrever(linha, c))).Append("\r\n");
        }
        return texto.Append("Situação\t").AppendJoin('\t', t.SituacaoDasColunas.Select(s => s.Nome())).Append("\r\n").ToString();
    }

    /// <summary>A conta de um período, ou a de "hoje", para colar.</summary>
    public static string MemoriaEmTexto(Resultado r, string periodo) => MemoriaEmTexto(Textos.Maiusculo(Textos.Longo(periodo)), r.MemoriaDe(periodo));

    public static string MemoriaEmTexto(string titulo, IEnumerable<LinhaDeMemoria> linhas)
    {
        var texto = new StringBuilder(titulo).Append("\r\n\r\n");
        foreach (var l in linhas)
        {
            texto.Append(l.Titulo).Append(" = ").Append(Textos.Conta(l)).Append(" = ").Append(Textos.Valor(l)).Append(" (").Append(l.Situacao.Nome()).Append("; ")
                .AppendJoin(", ", l.Fontes.Select(f => f.Norma).Distinct()).Append(")\r\n");
        }
        return texto.ToString();
    }

    /// <summary>Relatório para o terminal.</summary>
    public static string Terminal(Operacao op, Hipoteses h, Resultado r, string versaoDasTabelas)
    {
        var texto = new StringBuilder().Append(Textos.DescreverVenda(op)).Append('\n').Append(Textos.Frase(r, h)).Append("\n\n");
        if (r.Periodos.Count > 0)
        {
            var t = TabelaDoResultado.Montar(r);
            void Linha(string titulo, IEnumerable<string> celulas) =>
                texto.Append(titulo.PadRight(34)).AppendJoin("", celulas.Select(c => c.PadLeft(14))).Append('\n');
            Linha("", t.Colunas);
            foreach (var linha in t.Linhas)
            {
                Linha(linha.Titulo, t.Colunas.Select((_, c) => TabelaDoResultado.Escrever(linha, c)));
            }
            Linha("Situação", t.SituacaoDasColunas.Select(s => s.Nome()));
            var abertos = Textos.Abertos(r, op, h);
            texto.Append(abertos.Count > 0 ? "\nPontos em aberto que mexem nesta venda\n" : "");
            foreach (var p in abertos)
            {
                texto.Append("- ").Append(p.Titulo).Append(". ").Append(p.Efeito).Append('\n');
            }
            foreach (var aviso in r.Avisos)
            {
                texto.Append("- Atenção: ").Append(aviso.Texto).Append('\n');
            }
        }
        return texto.Append("\nTabelas de ").Append(versaoDasTabelas).Append(". ").Append(Textos.Aviso).Append('\n').ToString();
    }

    /// <summary>A régua em SVG, para a documentação.</summary>
    public static string ReguaSvg(Resultado r, string titulo)
    {
        const double largura = 760, altura = 380;
        var g = GeometriaDaRegua.Montar(r, new(16, 70, largura - 32, 230));
        var s = new StringBuilder();
        static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string X(string t) => SecurityElement.Escape(t);
        void Texto(double x, double y, string t, string cor = "#1B1F24", int tamanho = 13, string ancora = "middle", string peso = "400") =>
            s.Append($"<text x=\"{N(x)}\" y=\"{N(y)}\" fill=\"{cor}\" font-size=\"{tamanho}\" font-weight=\"{peso}\" text-anchor=\"{ancora}\">{X(t)}</text>\n");
        void Bloco(Retangulo a, Camada c, bool hachura) =>
            s.Append($"<rect x=\"{N(a.X)}\" y=\"{N(a.Y)}\" width=\"{N(a.Largura)}\" height=\"{N(a.Altura)}\" fill=\"{(hachura ? $"url(#h{(int)c})" : Camadas.Cor(c))}\"{(hachura ? $" stroke=\"{Camadas.Cor(c)}\"" : "")}/>\n");

        s.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {largura} {altura}\" font-family=\"Segoe UI, system-ui, sans-serif\" role=\"img\" aria-label=\"{X(titulo)}\">\n<defs>\n");
        foreach (var c in Enum.GetValues<Camada>())
        {
            s.Append($"<pattern id=\"h{(int)c}\" width=\"6\" height=\"6\" patternUnits=\"userSpaceOnUse\" patternTransform=\"rotate(45)\"><rect width=\"6\" height=\"6\" fill=\"#FFFFFF\"/><rect width=\"2\" height=\"6\" fill=\"{Camadas.Cor(c)}\"/></pattern>\n");
        }
        s.Append($"</defs>\n<rect width=\"{largura}\" height=\"{altura}\" fill=\"#FFFFFF\"/>\n");
        Texto(16, 28, titulo, tamanho: 16, ancora: "start", peso: "600");
        foreach (var b in g.Barras)
        {
            foreach (var p in b.Pedacos)
            {
                Bloco(p.Area, p.Camada, p.Hachurado);
            }
            var meio = b.Alcance.X + b.Alcance.Largura / 2;
            Texto(meio, g.BaseDoRotulo(b, 13, 6), FormatoBr.Numero(b.PrecoFinal), peso: "600");
            Texto(meio, 318, Textos.Curto(b.Periodo), "#59616C", 12);
        }
        s.Append($"<line x1=\"16\" x2=\"{largura - 16}\" y1=\"{N(g.AlturaDeHoje)}\" y2=\"{N(g.AlturaDeHoje)}\" stroke=\"#1B1F24\" stroke-dasharray=\"2 3\"/>\n");
        var x = 16.0;
        foreach (var c in Enum.GetValues<Camada>().Where(c => g.Barras.Any(b => b.Pedacos.Any(p => p.Camada == c))))
        {
            Bloco(new(x, 345, 12, 12), c, false);
            Texto(x + 18, 356, Camadas.Nome(c), "#59616C", 12, "start");
            x += 40 + Camadas.Nome(c).Length * 6.6;
        }
        Texto(largura - 16, 356, "Listrado: projeção · Pontilhado: preço de hoje", "#59616C", 12, "end");
        return s.Append("</svg>\n").ToString();
    }
}
