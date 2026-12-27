using System.Globalization;
using System.Text.RegularExpressions;
using Simulador.App.Base;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>Um lugar, um produto, um arquivo ou uma ação que se acha pelo nome.</summary>
public sealed record Destino(string Titulo, string Grupo, string? Detalhe, Action Ir)
{
    /// <summary>Outros nomes por que a pessoa pode procurar. Não aparecem na lista.</summary>
    public IReadOnlyList<string> Nomes { get; init; } = [];

    /// <summary>A linha inteira, para o leitor de tela.</summary>
    public string Leitura => $"{Titulo}{(Detalhe is null ? "" : $", {Detalhe}")}. {Grupo}";

    public static Destino Acao(string nome, string? tecla, Action fazer, params string[] nomes) => new(nome, "Ações", tecla, fazer) { Nomes = nomes };
}

/// <summary>"Ir para": acha qualquer coisa do programa pelo nome.</summary>
public sealed partial class IrParaVM(JanelaVM janela, TabelasEmbutidas tabelas) : Observavel
{
    public const int Maximo = 8;

    // Por mais que o resto ache, sobram estas linhas para os produtos.
    private const int LugarDosProdutos = 3;
    private const CompareOptions SemAcento = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    private static readonly HashSet<string> Ligacoes = new(["a", "o", "as", "os", "e", "de", "da", "do", "das", "dos", "em", "na", "no"], StringComparer.OrdinalIgnoreCase);

    private bool _aberto;
    private string _texto = "";
    private int _escolhido;

    /// <summary>O que só a janela sabe fazer: exportar, abrir uma caixa do Windows.</summary>
    public Func<IEnumerable<Destino>> DaJanela { get; set; } = () => [];

    public bool Aberto
    {
        get => _aberto;
        set
        {
            if (value && !_aberto)
            {
                _texto = "";
                Avisar(nameof(Texto));
                Procurar();
            }
            Mudar(ref _aberto, value);
        }
    }

    public string Texto
    {
        get => _texto;
        set
        {
            if (Mudar(ref _texto, value))
            {
                Procurar();
            }
        }
    }

    public IReadOnlyList<Destino> Achados { get; private set; } = [];

    /// <summary>A linha marcada: é para ela que o Enter vai.</summary>
    public int Escolhido { get => _escolhido; set => Mudar(ref _escolhido, value); }

    /// <summary>O que dizer quando nada tem esse nome. Vazio quando há.</summary>
    public string NadaAchado => Achados.Count > 0 ? "" : $"Não achei \"{Texto.Trim()}\". Tente o nome de uma página, um ano ou o código NCM.";

    /// <summary>Sem texto, os últimos arquivos e as páginas. Com texto, o que tem esse nome, e os produtos no fim.</summary>
    public IReadOnlyList<Destino> Buscar(string texto)
    {
        texto = texto.Trim();
        if (texto.Length == 0)
        {
            return [.. Arquivos().Take(3), .. Paginas()];
        }
        var palavras = Palavras(texto);
        // Exemplo só quando a pessoa escreve "exemplo". Quem digita "cerveja" quer o produto, e não trocar de venda.
        var querExemplo = palavras.Any(p => p.Length > 2 && "exemplos".StartsWith(p, StringComparison.OrdinalIgnoreCase));
        var produtos = texto.Length < 2 || querExemplo ? [] : Produtos(texto).ToList();
        var outros = new[] { Paginas(), Acoes(), Periodos(), Hipoteses(), Pontos(), Arquivos(), querExemplo ? Exemplos() : [] }.SelectMany(g => g)
            .Select(d => (Destino: d, Nota: Nota(d, texto, palavras)))
            .Where(d => d.Nota > 0)
            .OrderByDescending(d => d.Nota)
            .Select(d => d.Destino)
            .Take(Maximo - Math.Min(LugarDosProdutos, produtos.Count))
            .ToList();
        return [.. outros, .. produtos.Take(Maximo - outros.Count)];
    }

    private void Procurar()
    {
        Achados = Buscar(Texto);
        Avisar(nameof(Achados));
        Avisar(nameof(NadaAchado));
        // A lista nova apaga a marca da antiga.
        _escolhido = 0;
        Avisar(nameof(Escolhido));
    }

    private IEnumerable<Destino> Paginas() => janela.Menu.Select(i => new Destino(i.Nome, "Páginas", null, () => janela.IrAPagina(i.Pagina))
    {
        // O que se procura numa página sem saber o nome dela.
        Nomes = i.Pagina == Pagina.Cadastros ? ["ncm", "nbs", "cclasstrib", "classificação tributária", "código do produto"]
            // "das" é ligação, mas quem digita só "das" quer o Simples (DAS).
            : i.Pagina == Pagina.Nota ? ["xml", "nfe", "nf-e"]
            : i.Pagina == Pagina.Simples ? ["das"] : [],
    });

    private IEnumerable<Destino> Acoes()
    {
        var (arquivo, preferencias, hipoteses) = (janela.Arquivo, janela.Preferencias, janela.NaEmpresa ? janela.Empresa.Hipoteses : janela.Venda.Hipoteses);
        var daPagina = janela.Hipoteses;
        yield return Destino.Acao("Nova venda", "Ctrl+N", arquivo.Nova, "começar limpar");
        yield return Destino.Acao("Nova empresa", null, janela.NovaEmpresa, "começar loja");
        yield return Destino.Acao("Importar SPED", "Ctrl+I", () => janela.IrAPagina(Pagina.Importar), "ecd efd contribuições icms ipi contabilidade balanço arquivo empresa");
        if (janela.PodeDesfazer)
        {
            yield return Destino.Acao("Desfazer", "Ctrl+Z", janela.Desfazer, "voltar");
        }
        if (janela.PodeRefazer)
        {
            yield return Destino.Acao("Refazer", "Ctrl+Y", janela.Refazer);
        }
        yield return hipoteses.RepassarTudo
            ? Destino.Acao("Segurar o preço", null, () => hipoteses.SegurarPreco = true, "manter margem")
            : Destino.Acao("Repassar tudo", null, () => hipoteses.RepassarTudo = true, "preço margem");
        if (daPagina.TemMudanca)
        {
            yield return Destino.Acao("Voltar as hipóteses ao padrão", null, daPagina.VoltarAoPadrao);
        }
        foreach (var destino in DaJanela())
        {
            yield return destino;
        }
        foreach (var (nome, tema, outros) in new[]
        {
            ("Tema claro", TemaEscolhido.Claro, "branco"), ("Tema escuro", TemaEscolhido.Escuro, "preto noite"), ("Tema do Windows", TemaEscolhido.Windows, "automático"),
        })
        {
            if (preferencias.Tema != tema)
            {
                yield return Destino.Acao(nome, null, () => preferencias.Tema = tema, outros);
            }
        }
        if (Ampliacao.PodeAumentar(preferencias.Zoom))
        {
            yield return Destino.Acao("Aumentar o zoom", "Ctrl +", () => Ampliacao.Aumentar(preferencias), "letra maior ampliar tamanho");
        }
        if (Ampliacao.PodeDiminuir(preferencias.Zoom))
        {
            yield return Destino.Acao("Diminuir o zoom", "Ctrl −", () => Ampliacao.Diminuir(preferencias), "letra menor reduzir tamanho");
        }
        if (preferencias.Zoom != Ampliacao.Normal)
        {
            yield return Destino.Acao($"Zoom de {Ampliacao.Normal}%", "Ctrl 0", () => preferencias.Zoom = Ampliacao.Normal, "tamanho normal");
        }
    }

    private IEnumerable<Destino> Periodos() => janela.Venda.Resultado?.Periodos.Select(p =>
        new Destino(Textos.Maiusculo(Textos.Longo(p.Periodo)), "Períodos", null, () => janela.IrAoPeriodo(p.Periodo))) ?? [];

    private IEnumerable<Destino> Hipoteses() => janela.Hipoteses.Escolhas.Select(e =>
        new Destino(e.Nome, "Hipóteses", e.Atual, () => janela.IrAHipotese(e.Nome)) { Nomes = e.Opcoes });

    private IEnumerable<Destino> Pontos() => PontoDaLei.Todos.Select(p =>
        new Destino(p.Duvida, "Em aberto", p.Codigo, () => janela.IrAoPonto(p.Codigo)) { Nomes = [p.Codigo] });

    private IEnumerable<Destino> Arquivos() => janela.Arquivo.Recentes.Caminhos.Select(c => new ArquivoRecente(c)).Select(a =>
        new Destino(a.Nome, "Arquivos", a.Detalhe, () => janela.Arquivo.Abrir(a)));

    private IEnumerable<Destino> Exemplos() => Exemplo.Todos.Prepend(Exemplo.Loja).Select(e =>
        new Destino(e.Nome, "Exemplos", null, () => janela.Arquivo.Abrir(e)) { Nomes = ["exemplos"] });

    private IEnumerable<Destino> Produtos(string texto) => tabelas.Busca.Buscar(texto, Maximo).Select(p =>
        new Destino(p.Nome, "Produtos", FormularioVM.Detalhar(p), () => janela.IrAoProduto(p)));

    // 3: o nome começa assim, ou é um dos outros nomes. 2: as palavras estão no nome. 1: estão no detalhe ou em outro nome.
    private static int Nota(Destino d, string texto, string[] palavras)
    {
        var comparar = CultureInfo.InvariantCulture.CompareInfo;
        bool Tem(string onde)
        {
            var la = Palavras(onde);
            return palavras.All(p => la.Any(l => comparar.IsPrefix(l, p, SemAcento)));
        }
        return comparar.IsPrefix(d.Titulo, texto, SemAcento) || d.Nomes.Any(n => comparar.Compare(n, texto, SemAcento) == 0) ? 3
            : Tem(d.Titulo) ? 2
            : Tem(string.Join(' ', d.Nomes.Append(d.Detalhe).Prepend(d.Titulo))) ? 1
            : 0;
    }

    private static string[] Palavras(string texto)
    {
        var todas = LetrasOuNumeros().Matches(texto).Select(m => m.Value).ToArray();
        return todas.Where(p => !Ligacoes.Contains(p)).ToArray() is { Length: > 0 } certas ? certas : todas;
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex LetrasOuNumeros();
}
