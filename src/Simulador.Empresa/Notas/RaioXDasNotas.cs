using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.Empresa.Notas;

/// <summary>Uma nota da pasta com o que o Raio X achou nela.</summary>
/// <param name="Tipo">Venda, compra ou devolução, pelo lado da empresa.</param>
public sealed record NotaConferida(NotaFiscal Nota, string Tipo, RaioXDaNota RaioX)
{
    /// <summary>Uma nota com mais pontos que isto se lê inteira na página dela.</summary>
    private const int MaximoDeFrases = 5;

    private IEnumerable<Achado> Pontos => RaioX.Achados.Where(a => a.Gravidade != Gravidade.Informacao);

    public bool Difere => Pontos.Any(a => a.Gravidade == Gravidade.Difere);

    public bool TemPontos => Pontos.Any();

    public string Titulo => $"{Tipo}. Nota {Nota.Numero}, série {Nota.Serie}{(Nota.Emissao is { } d ? $", de {FormatoBr.Data(d)}" : "")}";

    public IReadOnlyList<string> Frases
    {
        get
        {
            var todas = Pontos.OrderBy(a => a.Gravidade).Select(a => a.Frase).ToList();
            var sobra = todas.Count - MaximoDeFrases;
            return sobra <= 0 ? todas : [.. todas.Take(MaximoDeFrases), sobra == 1 ? "E mais 1 ponto: abra a nota." : $"E mais {sobra} pontos: abra a nota."];
        }
    }
}

/// <summary>
/// O Raio X em todas as notas da pasta. Fica de fora o que não vale: a repetida, a cancelada, a que a Sefaz não
/// autorizou e a de teste. A planilha não traz os campos da reforma.
/// </summary>
/// <param name="ComPontos">Primeiro o que difere; entre iguais, as vendas.</param>
/// <param name="SoAvisos">Notas sem os campos da reforma, de quando ainda não eram obrigatórios.</param>
public sealed record RaioXDasNotas(IReadOnlyList<NotaConferida> ComPontos, int Conferidas, int SoAvisos)
{
    public string Resumo
    {
        get
        {
            if (Conferidas == 0)
            {
                return "Não há XML de nota para conferir.";
            }
            var notas = Conferidas == 1 ? "1 nota conferida." : $"{Conferidas} notas conferidas.";
            var pontos = ComPontos.Count == 0 ? "Nenhuma divergência." : $"{ComPontos.Count} com pontos para olhar.";
            var avisos = SoAvisos switch
            {
                0 => "",
                1 => " 1 nota sem os campos da reforma, de antes da data em que passam a valer.",
                _ => $" {SoAvisos} notas sem os campos da reforma, de antes da data em que passam a valer.",
            };
            return $"{notas} {pontos}{avisos}";
        }
    }

    public static RaioXDasNotas Conferir(NotasSeparadas s, TabelasEmbutidas tabelas, CancellationToken cancelar = default)
    {
        // A entrada que a própria empresa emite não é venda nem compra, mas é nota dela.
        var entradas = s.Outras.Select(o => o.Nota).Where(n => n is { Recusada: false, DeTeste: false } && n.Emitente is not null && n.Emitente == s.Empresa);
        (string Tipo, IEnumerable<NotaFiscal> Notas)[] grupos =
        [
            ("Venda", s.Vendas),
            ("Devolução de venda", s.Devolucoes),
            ("Entrada", entradas),
            ("Compra", s.Compras),
            ("Devolução de compra", s.DevolucoesDeCompra),
        ];
        List<NotaConferida> conferidas = [];
        foreach (var (tipo, notas) in grupos)
        {
            foreach (var nota in notas.Where(n => !n.DePlanilha))
            {
                cancelar.ThrowIfCancellationRequested();
                conferidas.Add(new(nota, tipo, RaioXDaNota.Conferir(nota, tabelas)));
            }
        }
        return new(
            [.. conferidas.Where(n => n.TemPontos).OrderByDescending(n => n.Difere)],
            conferidas.Count,
            conferidas.Count(n => !n.TemPontos && n.RaioX.Achados.Count > 0));
    }
}
