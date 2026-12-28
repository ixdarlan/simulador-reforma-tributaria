using System.IO;
using Simulador.App.Base;
using Simulador.Empresa;
using Simulador.Empresa.Notas;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>
/// Uma NF-e aberta: como ela é hoje e a mesma nota em cada período. O arquivo é lido e esquecido; a nota fica só na
/// memória, fora dos recentes e da recuperação (decisões 10 e 13).
/// </summary>
public sealed class NotaVM : Observavel
{
    /// <summary>Com mais itens que isto, os últimos viram uma linha só: a tabela não cabe na cabeça nem na tela.</summary>
    private const int MaximoDeLinhas = 100;

    private const int MaiorNome = 40;

    private readonly TabelasEmbutidas _tabelas;
    private readonly HipotesesVM _hipoteses;
    private CancellationTokenSource _cancelar = new();
    private int _regime, _anexo, _comprador;
    private string _receita = "";
    private bool _revende;

    public NotaVM(TabelasEmbutidas tabelas, HipotesesVM hipoteses)
    {
        (_tabelas, _hipoteses) = (tabelas, hipoteses);
        hipoteses.Mudou += _ => Calcular();
    }

    public static IReadOnlyList<string> Regimes { get; } = ["Falta responder", "Lucro Presumido", "Lucro Real"];

    public static IReadOnlyList<string> Anexos { get; } = [.. Enum.GetValues<AnexoSimples>().Select(a => $"Anexo {a}")];

    private static readonly TipoComprador[] TiposDeComprador =
        [TipoComprador.ConsumidorFinal, TipoComprador.LucroReal, TipoComprador.LucroPresumido, TipoComprador.SimplesNacional, TipoComprador.Governo];

    public static IReadOnlyList<string> Compradores { get; } = [.. TiposDeComprador.Select(c => c.Nome())];

    /// <summary>A leitura ou a conta em andamento, ou a última.</summary>
    public Task Conta { get; private set; } = Task.CompletedTask;

    public NotaFiscal? Nota { get; private set; }

    public ContaCalculada? Calculada { get; private set; }

    public bool TemNota => Nota is not null;

    public bool SemNota => !TemNota;

    public bool Ocupada { get; private set; }

    public string Erro { get; private set; } = "";

    public bool TemErro => Erro.Length > 0;

    public bool PedeRegime => Nota is { Crt: 3, VendedorPessoa: false };

    public bool PedeSimples => Nota?.Crt is 1 or 2;

    public bool PedeRevenda => TiposDeComprador[_comprador] is not (TipoComprador.ConsumidorFinal or TipoComprador.Governo);

    public int Regime { get => _regime; set => Responder(ref _regime, value, Regimes.Count); }

    public int Anexo { get => _anexo; set => Responder(ref _anexo, value, Anexos.Count); }

    public int Comprador
    {
        get => _comprador;
        set
        {
            Responder(ref _comprador, value, Compradores.Count);
            Avisar(nameof(PedeRevenda));
        }
    }

    public bool CompradorRevende
    {
        get => _revende;
        set
        {
            if (Mudar(ref _revende, value))
            {
                Calcular();
            }
        }
    }

    public string Receita
    {
        get => _receita;
        set
        {
            if (Mudar(ref _receita, value ?? ""))
            {
                Avisar(nameof(ErroDaReceita));
                Calcular();
            }
        }
    }

    public string ErroDaReceita => _receita.Trim().Length > 0 && FormatoBr.Ler(_receita) is null ? "Use um valor como 600.000,00." : "";

    public string Cabecalho => Nota is { } n
        ? $"Nota {n.Numero}, série {n.Serie}{(n.Emissao is { } d ? $", de {d.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture)}" : "")}, de {n.UfDoEmitente} para {(n.UfDoDestino == "EX" ? "fora do país" : n.UfDoDestino)}."
        : "";

    /// <summary>A nota diz um total; aqui se vê onde cada real dele está.</summary>
    public string Fechamento => Nota is { } n && Calculada is { Falta.Count: 0 } c
        ? $"Total da nota: {FormatoBr.Reais(n.Total)}. Itens na conta: {FormatoBr.Reais(c.NaConta)}."
            + (c.ForaDaConta == 0 ? "" : $" Fora da conta: {FormatoBr.Reais(c.ForaDaConta)}.")
            + (c.Diferenca == 0 ? "" : $" Diferença para o total da nota: {FormatoBr.Reais(c.Diferenca)}. Pode ser desoneração de ICMS ou outro valor que só o total traz.")
        : "";

    public string Falta => Calculada is { } c ? string.Join(' ', c.Falta) : "";

    public IReadOnlyList<Quadro> Quadros { get; private set; } = [];

    public IReadOnlyList<string> Fora { get; private set; } = [];

    public IReadOnlyList<string> Avisos { get; private set; } = [];

    public string Ressalva => PaginasDaEmpresa.Estimativa;

    /// <summary>A revisão da nota como foi emitida. Não depende das respostas da conta.</summary>
    public string ResumoDoRaioX { get; private set; } = "";

    private IReadOnlyList<Achado> _achados = [];

    public IReadOnlyList<Achado> RaioX => _achados.Count > MaximoDeLinhas ? [.. _achados.Take(MaximoDeLinhas)] : _achados;

    public string SobraDoRaioX => _achados.Count > MaximoDeLinhas ? $"E mais {_achados.Count - MaximoDeLinhas} pontos." : "";

    public bool TemSobraDoRaioX => _achados.Count > MaximoDeLinhas;

    /// <summary>Lê o arquivo fora da linha da janela. O que der errado fica em <see cref="Erro"/>, e a nota anterior sai.</summary>
    public Task Abrir(string caminho) => Trocar(
        () =>
        {
            using var arquivo = File.OpenRead(caminho);
            return LeitorDaNfe.Ler(arquivo);
        },
        daPasta: false);

    /// <summary>Uma nota que já foi lida na pasta, e continua só na memória.</summary>
    public Task Mostrar(NotaFiscal nota) => Trocar(() => nota, daPasta: true);

    /// <summary>A nota aberta veio do Raio X das notas da pasta, e dá para voltar à lista.</summary>
    public bool DaPasta { get; private set; }

    private Task Trocar(Func<NotaFiscal> ler, bool daPasta)
    {
        _cancelar.Cancel();
        _cancelar = new();
        DaPasta = daPasta;
        return Conta = Ler(ler, _cancelar.Token);
    }

    private async Task Ler(Func<NotaFiscal> ler, CancellationToken cancelar)
    {
        (Nota, Calculada, Erro, Ocupada, Quadros, Fora, Avisos) = (null, null, "", true, [], [], []);
        (ResumoDoRaioX, _achados) = ("", []);
        Avisar("");
        try
        {
            var (nota, raioX) = await Task.Run(() =>
            {
                var lida = ler();
                return (lida, RaioXDaNota.Conferir(lida, _tabelas));
            }, cancelar);
            cancelar.ThrowIfCancellationRequested();
            // Nota denegada ou recusada não mostra número nenhum: não houve venda.
            if (nota.PorQueNaoVale is { } motivo)
            {
                (Erro, Ocupada) = (motivo, false);
                Avisar("");
                return;
            }
            (ResumoDoRaioX, _achados) = (raioX.Resumo, raioX.Achados);
            var sugeridas = RespostasDaNota.Sugeridas(nota);
            Nota = nota;
            (_regime, _anexo, _receita, _comprador, _revende) = (
                sugeridas.Regime switch { RegimeVendedor.LucroPresumido => 1, RegimeVendedor.LucroReal => 2, _ => 0 },
                (int)sugeridas.Anexo, "", Array.IndexOf(TiposDeComprador, sugeridas.Comprador), sugeridas.CompradorRevende);
            await Fazer(nota, cancelar);
        }
        catch (OperationCanceledException)
        {
            // Outra nota chegou.
        }
        catch (Exception e) when (e is ErroDaNota or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            (Erro, Ocupada) = (e is ErroDaNota ? e.Message : ErroDaNota.Presa, false);
            Avisar("");
        }
    }

    private void Responder(ref int campo, int valor, int opcoes)
    {
        // A lista sendo montada passa por -1.
        if (valor >= 0 && valor < opcoes && valor != campo)
        {
            campo = valor;
            Calcular();
        }
    }

    private void Calcular()
    {
        if (Nota is not { } nota)
        {
            return;
        }
        _cancelar.Cancel();
        _cancelar = new();
        Conta = Refazer(nota, _cancelar.Token);
    }

    private async Task Refazer(NotaFiscal nota, CancellationToken cancelar)
    {
        try
        {
            await Fazer(nota, cancelar);
        }
        catch (OperationCanceledException)
        {
            // Outra resposta chegou.
        }
    }

    private async Task Fazer(NotaFiscal nota, CancellationToken cancelar)
    {
        var respostas = new RespostasDaNota(
            _regime switch { 1 => RegimeVendedor.LucroPresumido, 2 => RegimeVendedor.LucroReal, _ => null },
            (AnexoSimples)_anexo, FormatoBr.Ler(_receita), TiposDeComprador[_comprador], _revende);
        var h = _hipoteses.Atual;
        Ocupada = true;
        Avisar("");
        var conta = await Task.Run(() => ContaDaNota.Calcular(nota, respostas, h, _tabelas), cancelar);
        cancelar.ThrowIfCancellationRequested();
        (Calculada, Ocupada) = (conta, false);
        Montar(conta, respostas.Comprador);
        Avisar("");
    }

    private void Montar(ContaCalculada c, TipoComprador comprador)
    {
        IReadOnlyList<string> periodos = c.Periodos;
        IReadOnlyList<string> nomes = [.. periodos.Select(Textos.NaRegua)];
        var situacao = new LinhaDoQuadro("Situação", [.. c.Situacoes.Select(s => s.Nome())], Apoio: true);
        LinhaDoQuadro Linha(string titulo, IReadOnlyList<ItemCalculado> itens, Func<ValoresDaNota, decimal> valor, bool forte = false) =>
            new(titulo, [.. periodos.Select((_, p) => FormatoBr.Numero(valor(ContaCalculada.Somar(itens, p))))], Forte: forte);
        IEnumerable<LinhaDoQuadro> PorItem(Func<ValoresDaNota, decimal> valor)
        {
            var sozinhos = c.Itens.Count > MaximoDeLinhas ? MaximoDeLinhas - 1 : c.Itens.Count;
            foreach (var i in c.Itens.Take(sozinhos))
            {
                yield return Linha($"{i.Item.Numero}. {Curto(i.Item.Nome)}", [i], valor);
            }
            if (sozinhos < c.Itens.Count)
            {
                yield return Linha($"Outros {c.Itens.Count - sozinhos} itens", [.. c.Itens.Skip(sozinhos)], valor);
            }
            yield return Linha("Nota inteira", c.Itens, valor, forte: true);
            yield return situacao;
        }
        Quadro Novo(string titulo, IEnumerable<LinhaDoQuadro> linhas) => new(nomes, [.. linhas], titulo) { Periodos = periodos };
        List<Quadro> quadros = [];
        if (c.Itens.Count > 0)
        {
            quadros.Add(Novo("Preço de cada item", PorItem(v => v.Preco)));
            quadros.Add(Novo("Imposto em cada item", PorItem(v => v.Imposto)));
            if (comprador is TipoComprador.LucroReal or TipoComprador.LucroPresumido)
            {
                quadros.Add(Novo("Para quem compra, na nota inteira", [
                    Linha("Preço pago", c.Itens, v => v.Preco),
                    Linha("Crédito", c.Itens, v => v.Credito),
                    Linha("Custo depois do crédito", c.Itens, v => v.Preco - v.Credito, forte: true),
                    situacao,
                ]));
            }
        }
        Quadros = quadros;
        var fora = c.Fora.Take(MaximoDeLinhas).Select(f => $"Item {f.Item.Numero}, {f.Item.Nome}: {FormatoBr.Reais(f.Item.NaNota)}. {f.Motivo}");
        Fora = c.Fora.Count > MaximoDeLinhas ? [.. fora, $"E mais {c.Fora.Count - MaximoDeLinhas} itens."] : [.. fora];
        Avisos = c.Avisos;
    }

    private static string Curto(string nome) => nome.Length <= MaiorNome ? nome : $"{nome[..(char.IsHighSurrogate(nome[MaiorNome - 2]) ? MaiorNome - 2 : MaiorNome - 1)]}…";
}
