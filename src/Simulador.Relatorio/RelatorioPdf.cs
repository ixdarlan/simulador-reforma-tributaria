using Simulador.Motor;
using Simulador.Relatorio.Pdf;
using static Simulador.Relatorio.FormatoBr;

namespace Simulador.Relatorio;

/// <summary>O que vai no rodapé, para saber anos depois de onde o número saiu, e de quem o relatório fala.</summary>
public sealed record Identificacao(string VersaoDoPrograma, string VersaoDasTabelas, DateTime GeradoEm)
{
    public string? Cliente { get; init; }

    public string? Responsavel { get; init; }

    /// <summary>O nome do produto ou serviço escolhido. Nulo quando nenhum foi.</summary>
    public string? Produto { get; init; }

    /// <summary>"NCM 2202.10.00" ou "NBS 1.2201.11.00".</summary>
    public string? Codigo { get; init; }
}

/// <summary>Uma conta aberta, linha a linha, para ir depois da tabela.</summary>
public sealed record MemoriaDaFolha(string Titulo, IReadOnlyList<LinhaDeMemoria> Linhas);

/// <summary>Uma tabela com o que dizer antes e depois dela, para caber em uma página.</summary>
/// <param name="Linhas">O título e uma célula por coluna. As fortes são as dos totais.</param>
public sealed record FolhaDeTabela(string Titulo, string Descricao, string Resposta, string Complemento, IReadOnlyList<string> Colunas,
    IReadOnlyList<(string Titulo, IReadOnlyList<string> Celulas, bool Forte)> Linhas, IReadOnlyList<(string Titulo, IReadOnlyList<string> Textos)> Notas)
{
    public IReadOnlyList<MemoriaDaFolha> Memorias { get; init; } = [];

    /// <summary>A largura, em pontos, da coluna dos títulos das linhas.</summary>
    public double PrimeiraColuna { get; init; } = 92;
}

/// <summary>Páginas A4: a resposta, a conta de hoje até o período e tudo o que a sustenta.</summary>
public sealed class RelatorioPdf
{
    private const double Largura = 595.28, Altura = 841.89, Margem = 48, Util = Largura - 2 * Margem;
    private const string Tinta = "#1B1F24", Apoio = "#59616C", Fio = "#D9DDE3";

    private readonly DocumentoPdf _doc = new(Largura, Altura);
    private readonly FonteTtf _normal;
    private readonly FonteTtf _forte;
    private readonly Identificacao _id;
    /// <summary>
    /// No Simples, com o cliente identificado, sai o detalhe do DAS. O total sobre o preço ainda dá a alíquota:
    /// fica porque sem o resultado o relatório não serve (decisão de produto na 2.7.0).
    /// </summary>
    private bool _semDas;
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
    public static byte[] Gerar(Operacao op, Hipoteses h, Resultado r, string periodo, Func<Hipoteses, Resultado> calcular, Identificacao id, byte[] normal, byte[] forte)
    {
        if (r.Periodos.Count == 0)
        {
            throw new ArgumentException("Sem resultado não há relatório.", nameof(r));
        }
        var pdf = new RelatorioPdf(normal, forte, id)
        {
            _semDas = VaiParaUmCliente(op, id.Cliente),
        };
        var hipoteses = Textos.HipotesesUsadas(h, noPadrao => Textos.EfeitoNaVenda(r, calcular(noPadrao), periodo), r.Avisos.Any(a => a.Codigo == "monofasico-revenda"));
        pdf.Resposta(op, h, r, periodo, hipoteses);
        var ate = r.Periodos.TakeWhile(a => a.Periodo != periodo).Select(a => a.Periodo).Prepend(r.Hoje.Periodo).Append(periodo).Distinct();
        pdf.Memorias([.. ate.Select(p => new MemoriaDaFolha("Memória de cálculo: " + Textos.Longo(p), r.MemoriaDe(p)))]);
        pdf.Sustentacao(op, h, r, hipoteses);
        return pdf._doc.Gerar("Simulador da Reforma Tributária: " + Textos.DescreverVenda(op), "Simulador da Reforma Tributária " + id.VersaoDoPrograma, id.GeradoEm);
    }

    /// <summary>O que a tela diz antes de o PDF de uma venda sair. Vazio quando não há o que dizer.</summary>
    public static string AvisoAntesDoPdf(Operacao op, string? cliente) =>
        VaiParaUmCliente(op, cliente) ? "Os valores deste PDF permitem estimar a receita da empresa. Confira antes de enviar." : "";

    private static bool VaiParaUmCliente(Operacao op, string? cliente) =>
        op.Vendedor == RegimeVendedor.SimplesNacional && !string.IsNullOrWhiteSpace(cliente);

    /// <summary>A tabela em uma folha, para anexar a um pedido ou levar a uma conversa, e as contas dela, quando há.</summary>
    public static byte[] Gerar(FolhaDeTabela folha, Identificacao id, byte[] normal, byte[] forte)
    {
        var pdf = new RelatorioPdf(normal, forte, id);
        pdf.NovaPagina(folha.Titulo);
        pdf.Quem();
        pdf.Paragrafo(folha.Descricao, pdf._normal, 10.5, Apoio);
        pdf._y += 6;
        pdf.Paragrafo(folha.Resposta, pdf._forte, 14, Tinta);
        if (folha.Complemento.Length > 0)
        {
            pdf.Paragrafo(folha.Complemento, pdf._normal, 10.5, Tinta);
        }
        pdf._y += 18;
        pdf.Tabela(folha);
        foreach (var (titulo, textos) in folha.Notas)
        {
            pdf._y += 10;
            pdf.Titulo(titulo);
            foreach (var texto in textos)
            {
                pdf.Paragrafo(texto, pdf._normal, 9.5, Tinta);
            }
        }
        pdf.Memorias(folha.Memorias);
        return pdf._doc.Gerar("Simulador da Reforma Tributária: " + folha.Titulo, "Simulador da Reforma Tributária " + id.VersaoDoPrograma, id.GeradoEm);
    }

    private void Tabela(FolhaDeTabela folha)
    {
        const double tamanho = 9.5, passo = tamanho * 1.75;
        var primeira = folha.PrimeiraColuna;
        var coluna = (Util - primeira) / folha.Colunas.Count;
        void Linha(string titulo, IReadOnlyList<string> celulas, FonteTtf fonte)
        {
            Garantir(passo);
            _pagina.Texto(fonte, tamanho, Margem, _y, titulo, Tinta);
            for (var c = 0; c < celulas.Count; c++)
            {
                Direita(fonte, tamanho, Margem + primeira + coluna * (c + 1), _y, celulas[c], Tinta);
            }
        }
        Linha("", folha.Colunas, _forte);
        _y += 5;
        _pagina.Linha(Margem, _y, Margem + Util, _y, 0.6, Fio);
        _y += passo - 3;
        foreach (var (titulo, celulas, forte) in folha.Linhas)
        {
            Linha(titulo, celulas, forte ? _forte : _normal);
            _y += passo;
        }
    }

    private void Resposta(Operacao op, Hipoteses h, Resultado r, string periodo, IReadOnlyList<(string Texto, bool ForaDoPadrao)> hipoteses)
    {
        NovaPagina("Simulador da Reforma Tributária");
        Quem();
        Paragrafo(Textos.LinhaDoProduto(op, _id.Produto, _id.Codigo), _normal, 10.5, Tinta);
        Paragrafo(Textos.DescreverVenda(op) + ".", _normal, 10.5, Apoio);
        _y += 6;
        Paragrafo(Textos.Frase(r, h, periodo), _forte, 14, Tinta);
        foreach (var (texto, _) in hipoteses.Where(x => x.ForaDoPadrao))
        {
            Paragrafo(texto, _forte, 9.5, Tinta);
        }
        foreach (var aviso in r.Avisos)
        {
            Paragrafo(aviso.Texto, _normal, 9.5, Apoio);
        }
        _y += 22;
        if (_semDas)
        {
            Paragrafo(DasOmitido, _forte, 9.5, Tinta);
            _y += 10;
        }
        else
        {
            Regua(r);
            _y += 10;
        }
        Tabela(Mostravel(TabelaDoResultado.Montar(r, periodo)), 9.5, 230, comSituacao: true);

        if (op.CompradorEhEmpresa)
        {
            _y += 8;
            Titulo("Quem compra");
            Paragrafo(Textos.FraseDoComprador(r, op, periodo), _normal, 10, Tinta);
        }
    }

    private const string DasOmitido = "O detalhe do DAS foi omitido neste relatório, que identifica o cliente.";

    /// <summary>Sem as linhas por tributo nem a alíquota sobre o preço, que abrem o DAS.</summary>
    private TabelaDoResultado Mostravel(TabelaDoResultado t) =>
        _semDas ? t with { Linhas = [.. t.Linhas.Where(l => l.Tipo is TipoDeLinha.Total or TipoDeLinha.Preco)] } : t;

    private void Quem()
    {
        foreach (var (nome, valor) in new[] { ("Cliente", _id.Cliente), ("Responsável", _id.Responsavel) })
        {
            if (!string.IsNullOrWhiteSpace(valor))
            {
                Paragrafo($"{nome}: {valor.Trim()}", _forte, 10.5, Tinta);
            }
        }
    }

    private void Memorias(IReadOnlyList<MemoriaDaFolha> memorias)
    {
        foreach (var memoria in memorias)
        {
            NovaPagina(memoria.Titulo);
            if (_semDas)
            {
                Paragrafo(DasOmitido, _normal, 9.5, Apoio);
                _y += 5;
            }
            // Sem o DAS, ficam os resultados, sem a conta que leva a eles.
            string[] resultados = ["valorDaOperacao", "total", "precoLiquido", "precoFinal", "creditos", "custo"];
            foreach (var l in memoria.Linhas.Where(l => !_semDas || resultados.Contains(l.Id)))
            {
                Garantir(46);
                _pagina.Texto(_forte, 10, Margem, _y, l.Titulo, Tinta);
                Direita(_forte, 10, Margem + Util - 78, _y, Textos.Valor(l), Tinta);
                Direita(_normal, 9, Margem + Util, _y, l.Situacao.Nome(), Apoio);
                _y += 13;
                if (!_semDas)
                {
                    Paragrafo(Textos.Conta(l), _normal, 9.5, Apoio, Util - 150);
                }
                Paragrafo("Norma: " + string.Join("; ", l.Fontes.Select(f => f.Norma).Distinct()), _normal, 7.5, Apoio);
                _y += 5;
            }
        }
        if (memorias.Count > 0)
        {
            _y += 6;
            Titulo("Fontes destas contas");
            Fontes(memorias.SelectMany(m => m.Linhas).SelectMany(l => l.Fontes));
        }
    }

    private void Sustentacao(Operacao op, Hipoteses h, Resultado r, IReadOnlyList<(string Texto, bool ForaDoPadrao)> hipoteses)
    {
        NovaPagina("Todos os períodos");
        Tabela(Mostravel(TabelaDoResultado.Montar(r)), 6.9, 104, comSituacao: true);
        _y += 10;
        Titulo("Hipóteses usadas");
        foreach (var (texto, fora) in hipoteses)
        {
            Paragrafo(texto, fora ? _forte : _normal, 9.5, Tinta);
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
        const double altura = 120, passo = 4.2;
        Titulo(ReguaNoPapel.Titulo);
        _y += 14;
        var g = ReguaNoPapel.Montar(r, new(Margem, _y, Util, altura), passo);
        var chao = _y + altura;
        _pagina.Linha(Margem, chao, Margem + Util, chao, 0.5, Fio);
        foreach (var c in g.Colunas)
        {
            foreach (var f in c.Faixas)
            {
                _pagina.Quadrados(f.Quadrados, f.Camada.Cor());
            }
            Centro(_forte, 8, c.Meio, _y - 8, Numero(c.Valor), Tinta);
            Centro(_normal, 7.5, c.Meio, chao + 12, Textos.Curto(c.Periodo), Apoio);
            if (c.Projecao)
            {
                Centro(_normal, 6.5, c.Meio, chao + 21, "projeção", Apoio);
            }
        }
        _pagina.Linha(Margem, g.AlturaDeHoje, Margem + Util, g.AlturaDeHoje, 0.6, Tinta, tracejada: true);
        _y = chao + 40;
        var x = Margem;
        foreach (var c in g.Presentes)
        {
            _pagina.Quadrados([new(x, _y - 6.5, 7, 7)], c.Cor());
            _pagina.Texto(_normal, 8.5, x + 11, _y, c.Nome(), Apoio);
            x += 26 + _normal.Largura(c.Nome(), 8.5);
        }
        Direita(_normal, 8.5, Margem + Util, _y, g.Legenda, Apoio);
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
        var versaoDasTabelas = DateOnly.TryParseExact(_id.VersaoDasTabelas, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dia)
            ? FormatoBr.Data(dia)
            : _id.VersaoDasTabelas;
        var rodape = $"Programa {_id.VersaoDoPrograma} · Tabelas de {versaoDasTabelas} · Gerado em {_id.GeradoEm:dd/MM/yyyy HH:mm}";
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
        foreach (var palavra in Unidas(texto).SelectMany(Caber))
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

    /// <summary>"R$" fica junto do valor: sem isso, a quebra de linha separa o R$ do número.</summary>
    private static IEnumerable<string> Unidas(string texto)
    {
        var partes = texto.Split(' ');
        for (var i = 0; i < partes.Length; i++)
        {
            if (partes[i].EndsWith("R$", StringComparison.Ordinal) && i + 1 < partes.Length)
            {
                yield return partes[i] + " " + partes[++i];
            }
            else
            {
                yield return partes[i];
            }
        }
    }

    private void Direita(FonteTtf f, double tamanho, double x, double y, string texto, string cor) => _pagina.Texto(f, tamanho, x - f.Largura(texto, tamanho), y, texto, cor);

    private void Centro(FonteTtf f, double tamanho, double x, double y, string texto, string cor) => _pagina.Texto(f, tamanho, x - f.Largura(texto, tamanho) / 2, y, texto, cor);
}
