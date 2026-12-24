using Simulador.Motor;
using Simulador.Relatorio.Pdf;
using static Simulador.Relatorio.FormatoBr;

namespace Simulador.Relatorio;

/// <summary>O que vai no rodapé: para saber, anos depois, de onde o número saiu.</summary>
public sealed record Identificacao(string VersaoDoPrograma, string VersaoDasTabelas, DateTime GeradoEm);

/// <summary>Três páginas A4: a resposta, a conta do período e tudo o que a sustenta.</summary>
public sealed class RelatorioPdf
{
    private const double Largura = 595.28, Altura = 841.89, Margem = 48, Util = Largura - 2 * Margem;
    private const string Tinta = "#1B1F24", Apoio = "#59616C", Fio = "#D9DDE3";

    private readonly DocumentoPdf _doc = new(Largura, Altura);
    private readonly FonteTtf _normal;
    private readonly FonteTtf _forte;
    private readonly Identificacao _id;
    private PaginaPdf _pagina = null!;
    private int _numero;
    private double _y;

    private RelatorioPdf(byte[] normal, byte[] forte, Identificacao id)
    {
        _normal = _doc.Fonte(normal, "Texto");
        _forte = _doc.Fonte(forte, "TextoForte");
        _id = id;
    }

    /// <summary>As fontes vêm de quem chama. No Windows, são segoeui.ttf e seguisb.ttf.</summary>
    public static byte[] Gerar(Operacao op, Hipoteses h, Resultado r, string periodo, Identificacao id, byte[] normal, byte[] forte)
    {
        if (r.Periodos.Count == 0)
        {
            throw new ArgumentException("Sem resultado não há relatório.", nameof(r));
        }
        var pdf = new RelatorioPdf(normal, forte, id);
        pdf.Resposta(op, h, r, periodo);
        pdf.Memoria(r.Periodos.First(p => p.Periodo == periodo));
        pdf.Sustentacao(op, h, r);
        return pdf._doc.Gerar("Simulador da Reforma Tributária: " + Textos.DescreverVenda(op), "Simulador da Reforma Tributária " + id.VersaoDoPrograma, id.GeradoEm);
    }

    private void Resposta(Operacao op, Hipoteses h, Resultado r, string periodo)
    {
        NovaPagina("Simulador da Reforma Tributária");
        Paragrafo(Textos.DescreverVenda(op) + ".", _normal, 10.5, Apoio);
        _y += 6;
        Paragrafo(Textos.Frase(r, h, periodo), _forte, 14, Tinta);
        if (Textos.ForaDoPadrao(h) is { Count: > 0 } fora)
        {
            Paragrafo("Hipóteses trocadas: " + string.Join("; ", fora) + ".", _normal, 9.5, Apoio);
        }
        foreach (var aviso in r.Avisos)
        {
            Paragrafo(aviso.Texto, _normal, 9.5, Apoio);
        }
        _y += 22;
        Regua(r);
        _y += 10;
        Tabela(TabelaDoResultado.Montar(r, periodo), 9.5, 230, comSituacao: true);

        if (op.CompradorEhEmpresa)
        {
            _y += 8;
            Titulo("Quem compra");
            Paragrafo(Textos.FraseDoComprador(r, op, periodo), _normal, 10, Tinta);
        }
    }

    private void Memoria(Apuracao a)
    {
        NovaPagina("Memória de cálculo: " + Textos.Longo(a.Periodo));
        foreach (var l in a.Memoria)
        {
            Garantir(34);
            _pagina.Texto(_forte, 10, Margem, _y, l.Titulo, Tinta);
            Direita(_forte, 10, Margem + Util - 78, _y, Textos.Valor(l), Tinta);
            Direita(_normal, 9, Margem + Util, _y, l.Situacao.Nome(), Apoio);
            _y += 13;
            Paragrafo(Textos.Conta(l), _normal, 9.5, Apoio, Util - 150);
            _y += 5;
        }
        _y += 6;
        Titulo("Fontes desta conta");
        Fontes(a.Memoria.SelectMany(l => l.Fontes));
    }

    private void Sustentacao(Operacao op, Hipoteses h, Resultado r)
    {
        NovaPagina("Todos os períodos");
        Tabela(TabelaDoResultado.Montar(r), 6.9, 104, comSituacao: true);
        _y += 10;
        Titulo("Hipóteses usadas");
        foreach (var texto in new[]
        {
            $"Início da cobrança: {(h.InicioDaCobranca == Hipoteses.Marco ? "março" : "janeiro")} de 2027.",
            $"Alíquota de 2029 a 2033: {Textos.NomeDoCenario(h)} (projeção).",
            $"CBS e IBS na base do ICMS e do ISS: {(h.NovosNaBaseDoIcmsEIss ? "entram" : "ficam fora")}.",
            $"ISS na base do PIS e da Cofins: {(h.IssForaDoPisCofins ? "fora" : "dentro")}.",
            $"Preço: {(h.Preco == HipoteseDePreco.RepassarTudo ? "o imposto é todo repassado" : "o preço final é mantido")}.",
        })
        {
            Paragrafo(texto, _normal, 9.5, Tinta);
        }
        var abertos = Textos.Abertos(r, op, h);
        if (abertos.Count > 0)
        {
            _y += 8;
            Titulo("Pontos em aberto que mexem nesta venda");
            foreach (var p in abertos)
            {
                Garantir(40);
                Paragrafo(p.Titulo, _forte, 9.5, Tinta);
                Paragrafo(p.Explicacao + " " + p.Efeito, _normal, 9.5, Apoio);
                _y += 3;
            }
        }
    }

    private void Fontes(IEnumerable<Fonte> fontes)
    {
        foreach (var f in fontes.DistinctBy(f => f.Norma))
        {
            Paragrafo($"{f.Norma}. Lido em {Data(f.LidoEm)}. {f.Url}", _normal, 8.5, Apoio);
        }
    }

    private void Regua(Resultado r)
    {
        const double altura = 150;
        var g = GeometriaDaRegua.Montar(r, new(Margem, _y, Util, altura));
        foreach (var b in g.Barras)
        {
            foreach (var p in b.Pedacos)
            {
                _pagina.Bloco(p.Area, GeometriaDaRegua.Cor(p.Camada), p.Hachurado);
            }
            var meio = b.Alcance.X + b.Alcance.Largura / 2;
            Centro(_forte, 8, meio, g.BaseDoRotulo(b, 8, 4), Numero(b.PrecoFinal), Tinta);
            Centro(_normal, 7.5, meio, _y + altura + 12, Textos.Curto(b.Periodo), Apoio);
            if (b.Projecao)
            {
                Centro(_normal, 6.5, meio, _y + altura + 21, "projeção", Apoio);
            }
        }
        _pagina.Linha(Margem, g.AlturaDeHoje, Margem + Util, g.AlturaDeHoje, 0.6, Tinta, tracejada: true);
        _y += altura + 40;
        var x = Margem;
        foreach (var c in Enum.GetValues<Camada>().Where(c => g.Barras.Any(b => b.Pedacos.Any(p => p.Camada == c))))
        {
            _pagina.Bloco(new(x, _y - 7, 8, 8), GeometriaDaRegua.Cor(c), false);
            _pagina.Texto(_normal, 8.5, x + 12, _y, GeometriaDaRegua.Nome(c), Apoio);
            x += 28 + _normal.Largura(GeometriaDaRegua.Nome(c), 8.5);
        }
        Direita(_normal, 8.5, Margem + Util, _y, "Listrado: projeção · Pontilhado: preço de hoje", Apoio);
        _y += 18;
    }

    private void Tabela(TabelaDoResultado t, double tamanho, double primeira, bool comSituacao)
    {
        var coluna = (Util - primeira) / t.Colunas.Count;
        double Fim(int c) => Margem + primeira + coluna * (c + 1);
        var passo = tamanho * 1.75;
        // Com muitas colunas, "mar–dez/2027" vai em duas linhas.
        var estreita = coluna < 60;
        _y += estreita ? tamanho + 2 : 0;
        for (var c = 0; c < t.Colunas.Count; c++)
        {
            var partes = estreita ? t.Colunas[c].Split('/') : [t.Colunas[c]];
            Direita(_forte, tamanho, Fim(c), _y, partes[^1], Tinta);
            if (partes.Length > 1)
            {
                Direita(_forte, tamanho, Fim(c), _y - tamanho - 2, partes[0], Tinta);
            }
        }
        _y += 5;
        _pagina.Linha(Margem, _y, Margem + Util, _y, 0.6, Fio);
        _y += passo - 3;
        foreach (var linha in t.Linhas)
        {
            var fonte = linha.Tipo == TipoDeLinha.Total ? _forte : _normal;
            _pagina.Texto(fonte, tamanho, Margem, _y, linha.Titulo, Tinta);
            for (var c = 0; c < t.Colunas.Count; c++)
            {
                Direita(fonte, tamanho, Fim(c), _y, TabelaDoResultado.Escrever(linha, c), Tinta);
            }
            _y += passo;
        }
        if (comSituacao)
        {
            _pagina.Texto(_normal, tamanho, Margem, _y, "Situação", Apoio);
            for (var c = 0; c < t.Colunas.Count; c++)
            {
                Direita(_normal, tamanho, Fim(c), _y, t.SituacaoDasColunas[c].Nome(), Apoio);
            }
            _y += passo;
        }
    }

    private void NovaPagina(string titulo)
    {
        _pagina = _doc.NovaPagina();
        _numero++;
        _y = Margem + 12;
        _pagina.Texto(_forte, 16, Margem, _y, titulo, Tinta);
        _y += 22;
        var rodape = $"Programa {_id.VersaoDoPrograma} · Tabelas de {_id.VersaoDasTabelas} · Gerado em {_id.GeradoEm:dd/MM/yyyy HH:mm}";
        _pagina.Linha(Margem, Altura - 52, Margem + Util, Altura - 52, 0.6, Fio);
        _pagina.Texto(_normal, 7.5, Margem, Altura - 40, rodape, Apoio);
        Direita(_normal, 7.5, Margem + Util, Altura - 40, $"{_numero}", Apoio);
        _pagina.Texto(_normal, 7.5, Margem, Altura - 30, Textos.Aviso, Apoio);
    }

    private void Garantir(double altura)
    {
        if (_y + altura > Altura - 60)
        {
            NovaPagina("Continuação");
        }
    }

    private void Titulo(string texto)
    {
        Garantir(40);
        _pagina.Texto(_forte, 11.5, Margem, _y, texto, Tinta);
        _y += 16;
    }

    private void Paragrafo(string texto, FonteTtf fonte, double tamanho, string cor, double largura = Util)
    {
        var linha = "";
        void Soltar()
        {
            Garantir(tamanho * 1.4);
            _pagina.Texto(fonte, tamanho, Margem, _y, linha, cor);
            _y += tamanho * 1.4;
        }
        // Um link longo quebra onde couber.
        IEnumerable<string> Caber(string palavra) => fonte.Largura(palavra, tamanho) <= largura ? [palavra] : palavra.Chunk(80).Select(p => new string(p));
        foreach (var palavra in texto.Split(' ').SelectMany(Caber))
        {
            var tentativa = linha.Length == 0 ? palavra : linha + " " + palavra;
            if (linha.Length > 0 && fonte.Largura(tentativa, tamanho) > largura)
            {
                Soltar();
                linha = palavra;
            }
            else
            {
                linha = tentativa;
            }
        }
        Soltar();
    }

    private void Direita(FonteTtf f, double tamanho, double x, double y, string texto, string cor) => _pagina.Texto(f, tamanho, x - f.Largura(texto, tamanho), y, texto, cor);

    private void Centro(FonteTtf f, double tamanho, double x, double y, string texto, string cor) => _pagina.Texto(f, tamanho, x - f.Largura(texto, tamanho) / 2, y, texto, cor);
}
