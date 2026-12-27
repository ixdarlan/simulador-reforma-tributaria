using Simulador.App.Base;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>O que se conclui em um ou mais períodos seguidos em que a resposta é a mesma.</summary>
public sealed record TrechoDosRegimes(string Quando, IReadOnlyList<string> Frases);

/// <summary>
/// A empresa nos quatro regimes, de hoje a 2033. Só tela. A conta só é feita com a página aberta, fora da linha da janela,
/// e usa cópias dos grupos: os números das outras páginas não mudam.
/// </summary>
public sealed class RegimesVM : Observavel
{
    private static readonly TimeSpan Pausa = TimeSpan.FromMilliseconds(300);

    private readonly ITabelas _tabelas;
    private CancellationTokenSource _cancelar = new();
    private (DadosDaEmpresa Empresa, Hipoteses Hipoteses)? _feita;
    private bool _aberta, _emDia;

    public RegimesVM(EmpresaVM empresa, ITabelas tabelas)
    {
        (Empresa, _tabelas) = (empresa, tabelas);
        empresa.Mudou += () => Atualizar(Pausa);
        empresa.Calculou += () => Atualizar(TimeSpan.Zero);
    }

    public EmpresaVM Empresa { get; }

    /// <summary>A conta em andamento, ou a última.</summary>
    public Task Conta { get; private set; } = Task.CompletedTask;

    public RegimesComparados? Comparados { get; private set; }

    /// <summary>No lugar da tabela, quando não há o que mostrar. Vazio quando há.</summary>
    public string Mensagem { get; private set; } = "";

    public bool Calculando { get; private set; }

    public IReadOnlyList<Quadro> Quadros { get; private set; } = [];

    public IReadOnlyList<TrechoDosRegimes> Trechos { get; private set; } = [];

    public IReadOnlyList<string> Avisos { get; private set; } = [];

    /// <summary>Só quem não está no Simples responde o Anexo e a receita para comparar.</summary>
    public bool PedeSimples => Empresa.Aberta && !Empresa.NoSimples;

    public bool SemEmpresa => !Empresa.Aberta;

    public bool PedeEncargos => Empresa.Aberta;

    public string NotaDoLucro => Empresa.NoSimples
        ? "Antes de IRPJ e CSLL, no regime de hoje, sem descontar os que vão dentro do DAS"
        : "Antes de IRPJ e CSLL, no regime de hoje";

    /// <summary>Só quem vende serviço escolhe a atividade da presunção.</summary>
    public bool PedeAtividade => Empresa.Dados?.Grupos.Any(g => g.Area == Area.Vendas && g.Operacao.Tipo == TipoOperacao.Servico) == true;

    public string Premissa => RegimesDaEmpresa.Premissa;

    public string NaoDiz => RegimesDaEmpresa.NaoDiz;

    public string Ressalva => $"{RegimesDaEmpresa.Ressalva} {PaginasDaEmpresa.Estimativa}";

    private decimal DozeMeses => 12 * (Empresa.Contas?.Resultado.Hoje.Vendas ?? 0);

    /// <summary>A sugestão só vale depois que a pessoa a usa.</summary>
    public string Sugestao => PedeSimples && DozeMeses > 0 ? $"Usar 12 × as vendas do mês: {FormatoBr.Reais(DozeMeses)}" : "";

    public bool TemSugestao => Sugestao.Length > 0;

    public void UsarSugestao() => Empresa.ReceitaParaComparar = FormatoBr.Numero(DozeMeses);

    public void Mostrar(bool aberta)
    {
        _aberta = aberta;
        if (aberta)
        {
            Atualizar(TimeSpan.Zero);
        }
        else
        {
            _cancelar.Cancel();
            Calculando = false;
        }
    }

    private void Atualizar(TimeSpan pausa)
    {
        // Pôr a empresa em dia avisa que ela foi calculada: é a mesma conta, que já está a caminho.
        if (!_aberta || _emDia)
        {
            return;
        }
        _cancelar.Cancel();
        _cancelar = new();
        Conta = Calcular(pausa, _cancelar.Token);
    }

    private async Task Calcular(TimeSpan pausa, CancellationToken cancelar)
    {
        try
        {
            if (pausa > TimeSpan.Zero)
            {
                await Task.Delay(pausa, cancelar);
            }
            // A conta da empresa é feita fora da linha da janela, como nas outras páginas.
            await Empresa.Adiantar();
            cancelar.ThrowIfCancellationRequested();
            _emDia = true;
            var certa = Empresa.EmDia();
            _emDia = false;
            if (Empresa.Dados is not { } e)
            {
                Limpar("Nenhuma empresa aberta. Abra ou digite uma em Visão geral.");
                return;
            }
            if (!certa)
            {
                Limpar($"Corrija {ErrosDoFormulario.Dizer(Empresa.CamposErrados)}.");
                return;
            }
            if (!e.Grupos.Any(g => g.Area == Area.Vendas))
            {
                Limpar("Falta dizer o que a empresa vende, em Vendas.");
                return;
            }
            // O preço fica igual nesta página: a hipótese de preço não a muda.
            var h = Empresa.Hipoteses.Atual with { Preco = HipoteseDePreco.SegurarPreco };
            if (_feita is { } f && ReferenceEquals(f.Empresa, e) && f.Hipoteses == h)
            {
                Calculando = false;
                Avisar();
                return;
            }
            Calculando = true;
            Mensagem = "";
            Avisar();
            var r = await Task.Run(() => RegimesDaEmpresa.Comparar(e, h, _tabelas, cancelar), cancelar);
            cancelar.ThrowIfCancellationRequested();
            if (r.PorQueSemVenda is { } porque)
            {
                Limpar(porque);
                return;
            }
            (_feita, Comparados, Calculando) = ((e, h), r, false);
            Montar(r);
            Avisar();
        }
        catch (OperationCanceledException)
        {
            // Outra mudança chegou, ou a pessoa saiu da página.
        }
    }

    private void Limpar(string mensagem)
    {
        (_feita, Comparados, Calculando, Mensagem, Quadros, Trechos, Avisos) = (null, null, false, mensagem, [], [], []);
        Avisar();
    }

    private void Montar(RegimesComparados r)
    {
        var situacoes = Empresa.Contas!.Resultado.Periodos.ToDictionary(p => p.Periodo, p => p.Situacao.Nome());
        IReadOnlyList<string> periodos = [.. r.Periodos.Select(p => p.Periodo)];
        IReadOnlyList<string> nomes = [.. periodos.Select(Textos.NaRegua)];
        var atual = r.Colunas.First(c => c.Atual);
        string Nome(ColunaDoRegime c) => c.Atual ? $"{c.Nome} (o de hoje)" : c.Nome;
        string SemValor(ColunaDoRegime c) => c.SemConta is null ? "não se aplica" : c.SemConta.StartsWith("Falta", StringComparison.Ordinal) ? "falta responder" : "não pode optar";
        Quadro Novo(string titulo, IEnumerable<ColunaDoRegime> colunas, Func<ValorDoRegime, decimal?> valor, params LinhaDoQuadro[] mais) => new(
            nomes,
            [.. colunas.Select(c => new LinhaDoQuadro(Nome(c), [.. r.Periodos.Select(p =>
                !p.Valores.TryGetValue(c.Regime, out var v) ? SemValor(c) : valor(v) is { } n ? FormatoBr.Numero(n) : "falta responder")], Forte: c.Atual)), .. mais],
            titulo)
        {
            Periodos = periodos,
        };
        var situacao = new LinhaDoQuadro("Situação", [.. periodos.Select(p => situacoes.GetValueOrDefault(p, ""))], Apoio: true);
        var diferencas = r.Colunas.Where(c => !c.Atual).Select(c => new LinhaDoQuadro(c.Nome, [.. r.Periodos.Select(p =>
            p.Valores.TryGetValue(c.Regime, out var v) && p.Valores.TryGetValue(atual.Regime, out var a) ? FormatoBr.ComSinal(v.Principal - a.Principal) : Quadro.Nada)]));
        var doSimples = r.Colunas.Where(c => c.Regime is RegimeComparado.SimplesDentro or RegimeComparado.SimplesPorFora);
        var foraDoSimples = r.Colunas.Where(c => c.Regime is RegimeComparado.Presumido or RegimeComparado.Real);
        // No Simples, só o Anexo IV paga CPP fora do DAS.
        var comFolhaPorFora = r.Colunas.Where(c => foraDoSimples.Contains(c)
            || r.Periodos.Any(p => p.Valores.TryGetValue(c.Regime, out var v) && (v.Encargos is not null || v.Falta != Falta.Nada)));
        Quadros =
        [
            Novo("Impostos sobre vendas e compras, por mês", r.Colunas, v => v.Principal, situacao),
            new(nomes, [.. diferencas], $"Diferença para {atual.Nome}, o regime de hoje") { Periodos = periodos },
            Novo("Só no DAS: IRPJ, CSLL e CPP", doSimples, v => v.SoDoDas),
            Novo("IRPJ e CSLL (estimativa)", foraDoSimples, v => v.IrpjCsll),
            Novo("CPP e encargos fora do DAS", comFolhaPorFora, v => v.Encargos),
            Novo("Total destas contas, já sem o saldo credor", r.Colunas, v => v.Falta == Falta.Nada ? v.Total : null),
            Novo("Saldo credor que sobra", r.Colunas, v => v.SaldoCredor),
            Novo("Crédito que os clientes recebem", r.Colunas, v => v.CreditoAosClientes),
        ];
        List<(List<string> Periodos, List<string> Frases)> trechos = [];
        foreach (var p in r.Periodos)
        {
            List<string> frases =
            [
                .. p.Titulo.Length > 0 ? new[] { p.Titulo } : [],
                .. p.Conclusoes,
                .. p.Motivos.Select(m => $"Não conclui porque: {m}"),
                .. p.Avisos,
            ];
            if (trechos.Count > 0 && trechos[^1].Frases.SequenceEqual(frases))
            {
                trechos[^1].Periodos.Add(p.Periodo);
            }
            else
            {
                trechos.Add(([p.Periodo], frases));
            }
        }
        Trechos = [.. trechos.Select(x => new TrechoDosRegimes(
            Textos.Maiusculo(x.Periodos.Count == 1 ? Textos.Longo(x.Periodos[0]) : $"{Textos.Longo(x.Periodos[0])} a {Textos.Longo(x.Periodos[^1])}"), x.Frases))];
        Avisos = [.. r.Avisos, .. r.Colunas.Select(c => c.SemConta).OfType<string>().Distinct(StringComparer.Ordinal)];
        Mensagem = "";
    }
}
