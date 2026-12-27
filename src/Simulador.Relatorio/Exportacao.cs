using System.Globalization;
using System.Security;
using System.Text;
using Simulador.Motor;

namespace Simulador.Relatorio;

/// <summary>O resultado em texto, planilha e desenho.</summary>
public static class Exportacao
{
    /// <summary>
    /// Uma linha por valor, com ponto e vírgula: abre direto no Excel em português. Os avisos da conta, os mesmos da
    /// tela e do PDF, vêm depois de uma linha em branco, um por linha.
    /// </summary>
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
        if (r.Avisos.Count > 0)
        {
            texto.Append("\r\n");
            foreach (var aviso in r.Avisos)
            {
                texto.Append(TextoNaCelula(aviso.Texto)).Append("\r\n");
            }
        }
        return texto.ToString();
    }

    // Uma frase inteira em uma célula só, que o Excel não leia como fórmula.
    private static string TextoNaCelula(string texto)
    {
        if (texto.Length > 0 && texto[0] is '=' or '+' or '-' or '@')
        {
            texto = "'" + texto;
        }
        return texto.AsSpan().IndexOfAny(";\"\r\n") >= 0 ? $"\"{texto.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : texto;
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
        // Vai para a área de transferência: um tab num nome vindo da planilha partiria a célula ao colar no Excel.
        return texto.ToString().Replace('\t', ' ');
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
        const double largura = 760, altura = 380, topo = 104, alto = 192, chao = topo + alto;
        const string tinta = "#1A191E", apoio = "#5C5B65";
        var g = ReguaNoPapel.Montar(r, new(16, topo, largura - 32, alto), 6);
        var s = new StringBuilder();
        static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string X(string t) => SecurityElement.Escape(t);
        void Texto(double x, double y, string t, string cor = tinta, int tamanho = 13, string ancora = "middle", string peso = "400") =>
            s.Append($"<text x=\"{N(x)}\" y=\"{N(y)}\" fill=\"{cor}\" font-size=\"{tamanho}\" font-weight=\"{peso}\" text-anchor=\"{ancora}\">{X(t)}</text>\n");
        void Quadrados(IEnumerable<Retangulo> quais, Camada c) => s.Append($"<path fill=\"{c.Cor()}\" fill-rule=\"evenodd\" d=\"")
            .AppendJoin("", quais.Select(q => $"M{N(q.X)} {N(q.Y)}h{N(q.Largura)}v{N(q.Altura)}h{N(-q.Largura)}z")).Append("\"/>\n");
        void Linha(double y, string cor, string traco = "") =>
            s.Append($"<line x1=\"16\" x2=\"{largura - 16}\" y1=\"{N(y)}\" y2=\"{N(y)}\" stroke=\"{cor}\"{traco}/>\n");

        s.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {largura} {altura}\" font-family=\"Segoe UI, system-ui, sans-serif\" role=\"img\" aria-label=\"{X(titulo)}\">\n");
        s.Append($"<rect width=\"{largura}\" height=\"{altura}\" fill=\"#FFFFFF\"/>\n");
        Texto(16, 28, titulo, tamanho: 16, ancora: "start", peso: "600");
        Texto(16, 50, ReguaNoPapel.Titulo, apoio, 13, "start");
        Linha(chao + 1, "#D9D8DE");
        foreach (var c in g.Colunas)
        {
            foreach (var f in c.Faixas)
            {
                Quadrados(f.Quadrados, f.Camada);
            }
            Texto(c.Meio, topo - 18, FormatoBr.Numero(c.Valor), peso: "600");
            Texto(c.Meio, chao + 20, Textos.Curto(c.Periodo), apoio, 12);
        }
        Linha(g.AlturaDeHoje, tinta, " stroke-dasharray=\"6 4\"");
        var x = 16.0;
        foreach (var c in g.Presentes)
        {
            Quadrados([new(x, 347, 10, 10)], c);
            Texto(x + 16, 356, c.Nome(), apoio, 12, "start");
            x += 36 + c.Nome().Length * 6.6;
        }
        Texto(largura - 16, 356, g.Legenda, apoio, 12, "end");
        return s.Append("</svg>\n").ToString();
    }
}
