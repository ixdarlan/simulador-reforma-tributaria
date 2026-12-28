using System.IO;
using System.Text;
using Simulador.App.Base;
using Simulador.Empresa;
using Simulador.Empresa.Planilha;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>A lista que recebe a planilha.</summary>
/// <param name="Trazer">Põe as linhas na lista. Verdadeiro para tirar antes o que havia. Devolve o que dizer à pessoa.</param>
/// <param name="Existe">Se o código está nas tabelas. Nulo quando ele não muda a conta.</param>
public sealed record ListaDaPlanilha(OndeColar Onde, string Titulo, string Um, string Varios, int JaTem, Func<IReadOnlyList<LinhaColada>, bool, string> Trazer, Func<string, bool>? Existe = null)
{
    /// <summary>Põe direto o que foi copiado, sem conferir. Devolve o que dizer à pessoa.</summary>
    public required Func<string, string> Colar { get; init; }

    public string Contar(int quantos) => quantos == 1 ? $"1 {Um}" : $"{FormatoBr.SemZeros(quantos)} {Varios}";
}

/// <summary>Um campo da lista e a coluna que o preenche.</summary>
public sealed class CampoDaPlanilha(Campo campo, string nome, bool obrigatorio, Action<CampoDaPlanilha> mudou, string dica = "") : Observavel
{
    public const int Nenhuma = -1;
    private int _coluna = Nenhuma;
    private string _erro = "";

    public Campo Campo => campo;

    public string Nome => nome;

    public bool Obrigatorio => obrigatorio;

    /// <summary>O que se escreve na coluna e onde achar.</summary>
    public string Dica => dica;

    public bool TemDica => Dica.Length > 0;

    public IReadOnlyList<Opcao<int>> Opcoes { get; private set; } = [];

    public int Coluna
    {
        get => _coluna;
        set
        {
            // A lista de colunas, ao ser trocada, devolve o que não está nela.
            if (value != _coluna && Opcoes.Any(o => o.Valor == value))
            {
                _coluna = value;
                Avisar();
                mudou(this);
            }
        }
    }

    public string Erro { get => _erro; internal set => Mudar(ref _erro, value); }

    /// <summary>O primeiro valor da coluna: é por ele que a pessoa vê se acertou.</summary>
    public string Exemplo => Opcoes.FirstOrDefault(o => o.Valor == Coluna)?.Detalhe ?? "";

    public string TextoDoExemplo => Exemplo.Length > 0 ? $"Exemplo: {Exemplo}" : "";

    public string Opcional => Obrigatorio ? "" : ", se houver";

    public string Leitura => $"Coluna de {Nome}, {(Obrigatorio ? "obrigatória" : "opcional")}{(Exemplo.Length > 0 ? $". Primeiro valor: {Exemplo}" : "")}";

    internal void Usar(IReadOnlyList<Opcao<int>> opcoes, int coluna)
    {
        (Opcoes, _coluna, _erro) = (opcoes, coluna, "");
        Avisar();
    }
}

/// <summary>Uma linha da planilha antes de entrar na lista. A marca é da pessoa.</summary>
public sealed class LinhaPorConferir(LinhaConferida linha, Action mudou) : Observavel
{
    private bool _entra = linha.Entra;

    public LinhaConferida Linha => linha;

    public int Numero => linha.Numero;

    public string Nome => linha.Nome.Length > 0 ? linha.Nome : linha.Codigo.Length > 0 ? linha.Codigo : "Sem nome";

    public string Codigo => linha.Codigo;

    public string Valor => linha.Linha is { Valor: > 0 } l ? FormatoBr.Numero(l.Valor) : linha.Valor;

    /// <summary>A devolução não vira venda nem marcada.</summary>
    public bool PodeEntrar => linha.Linha is not null && linha.Situacao != SituacaoDaLinha.DevolucaoDeVenda;

    public bool Entra
    {
        get => _entra;
        set
        {
            if (PodeEntrar && Mudar(ref _entra, value))
            {
                Avisar(nameof(Leitura));
                mudou();
            }
        }
    }

    /// <summary>Sem refazer a soma: quem marca muitas refaz no fim.</summary>
    internal void Marcar(bool entra) => _entra = entra && PodeEntrar;

    public bool TemProblema => linha.Situacao is SituacaoDaLinha.Aviso or SituacaoDaLinha.Problema;

    public string Motivo { get; } = linha.Situacao switch
    {
        SituacaoDaLinha.Total => "Parece um total.",
        SituacaoDaLinha.Fora => "Não costuma dar crédito. Some em Outras despesas, na Visão geral.",
        SituacaoDaLinha.Oculta => "Está escondida no Excel.",
        _ => string.Join(' ', linha.Problemas.Select(Textos.Maiusculo)),
    };

    public bool TemMotivo => Motivo.Length > 0;

    public string Leitura => $"Linha {Numero}, {Nome}{(Valor.Length > 0 ? $", {Valor}" : "")}. {(Entra ? "Vai entrar" : "Fica de fora")}.{(Motivo.Length > 0 ? $" {Motivo}" : "")}";

    public override string ToString() => Leitura;
}

/// <summary>Uma coluna da amostra, com o campo que ela preenche.</summary>
public sealed record ColunaDaPrevia(string Letra, string Titulo, string Campo, IReadOnlyList<string> Celulas);

public enum PassoDaPlanilha { Ler, Colunas, Conferir }

public enum LinhasAConferir { Todas, Entram, ComProblema, DeFora }

/// <summary>Abrir planilha: escolher as colunas e conferir. A lista só muda no fim, e de uma vez.</summary>
public sealed class PlanilhaVM : Observavel
{
    private const int LinhasDaPrevia = 6, ColunasDaPrevia = 30, LinhasDeTitulo = 20;

    /// <summary>Planilha comum abre antes disto, e o aviso de leitura nem aparece.</summary>
    private static readonly TimeSpan Espera = TimeSpan.FromMilliseconds(400);

    private readonly ListaDaPlanilha _lista;
    private readonly ColunasLembradas _lembradas;
    private readonly CancellationTokenSource _fechou = new();
    private ArquivoDePlanilha? _arquivo;
    private AbaLida _aba = new([]);
    private Palpite _palpite = new(-1, new Dictionary<Campo, int>(), []);
    private IReadOnlyList<LinhaPorConferir> _todas = [];
    private IReadOnlyList<LinhaColada> _entram = [], _somadas = [];
    private int _qualAba, _titulo = -1, _lidas;
    private bool? _fracao;
    private bool _somar, _comOcultas, _ocupada;
    private TipoDasCompras _tipo;
    private LinhasAConferir _mostra;

    public PlanilhaVM(ListaDaPlanilha lista, ColunasLembradas lembradas)
    {
        (_lista, _lembradas) = (lista, lembradas);
        _somar = lista.Onde is not (OndeColar.Contratos or OndeColar.Bens);
        CampoDaPlanilha Novo(Campo campo, string nome, bool obrigatorio = false) => new(campo, nome, obrigatorio, Escolheu, campo switch
        {
            Campo.Codigo => "NCM tem 8 números e NBS, 9. Vem na nota fiscal.",
            Campo.Aliquota when lista.Onde == OndeColar.Estoque => "Como 9,25. Com 0, o item não dá crédito.",
            Campo.Aliquota => "Como 18 ou 18%. Vazia, vale a padrão.",
            Campo.Cfop => "Como 5102. Diz se a nota é venda.",
            _ => "",
        });
        var codigo = Novo(Campo.Codigo, lista.Onde is OndeColar.Contratos ? "NBS ou NCM" : "NCM ou NBS");
        Campos = lista.Onde switch
        {
            OndeColar.Cadastros => [Novo(Campo.Nome, "Produto", true), codigo],
            OndeColar.Estoque => [Novo(Campo.Nome, "Item", true), Novo(Campo.Valor, "Custo", true), codigo, Novo(Campo.Aliquota, "Alíquota de PIS e Cofins")],
            OndeColar.Contratos => [Novo(Campo.Nome, "Contrato", true), Novo(Campo.Valor, "Valor do mês", true), codigo, Novo(Campo.Aliquota, "Alíquota de ISS ou ICMS"), Novo(Campo.Inicio, "Começa em"), Novo(Campo.Fim, "Acaba em")],
            OndeColar.Compras => [Novo(Campo.Nome, "Produto", true), Novo(Campo.Valor, "Valor do mês", true), codigo, Novo(Campo.Aliquota, "Alíquota de ICMS"), Novo(Campo.Cst, "CST ou CSOSN"), Novo(Campo.Tipo, "Mercadoria ou despesa")],
            OndeColar.Bens => [Novo(Campo.Nome, "Máquina", true), Novo(Campo.Valor, "Preço", true), codigo, Novo(Campo.Aliquota, "Alíquota de ICMS")],
            _ => [Novo(Campo.Nome, "Produto", true), Novo(Campo.Valor, "Valor do mês", true), codigo, Novo(Campo.Aliquota, "Alíquota de ICMS ou ISS"), Novo(Campo.Cst, "CST ou CSOSN"), Novo(Campo.Cfop, "CFOP")],
        };
    }

    /// <summary>O que foi copiado tem mais de uma coluna, e há o que perguntar ou avisar.</summary>
    public static bool PedeConferir(ListaDaPlanilha lista, string texto)
    {
        var copiadas = TextoEmLinhas.Ler(texto);
        if (lista.Onde == OndeColar.Cadastros)
        {
            return copiadas.Count > 0 && lista.JaTem > 0;
        }
        var (linhas, avisos) = Colagem.Ler(texto, lista.Onde);
        // A falta da coluna de código o recado diz: sozinha, não vale uma janela.
        // Com só "Preço", a janela deixa a pessoa conferir ou trocar a coluna.
        return linhas.Count == 0 ? copiadas.Any(l => l.Celulas.Count > 1)
            : lista.JaTem > 0 || avisos.Any(a => a != Colagem.SemColunaDeCodigo) || Colagem.PrecoLidoComoValor(texto, lista.Onde) is not null;
    }

    /// <summary>As linhas já estão na lista, ou a pessoa foi para outro lugar.</summary>
    public event Action? Acabou;

    /// <summary>O arquivo é do SPED: quem lê é outra página.</summary>
    public event Action? PediuSped;

    /// <summary>O arquivo é o XML de uma nota: quem lê é outra página.</summary>
    public event Action? PediuNota;

    /// <summary>O que dizer à pessoa depois de trazer. Vazio enquanto nada entrou.</summary>
    public string Recado { get; private set; } = "";

    public string Titulo => _lista.Titulo;

    public string NomeDoModelo => ModeloDePlanilha.Nome(_lista.Onde);

    /// <summary>A planilha de exemplo desta lista, com a marca que faz o Excel ler os acentos.</summary>
    public byte[] Modelo() => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(ModeloDePlanilha.Texto(_lista.Onde))];

    public string NomeDoArquivo { get; private set; } = "";

    /// <summary>Veio de um arquivo, que dá para trocar por outro. O que foi copiado, não.</summary>
    public bool EhArquivo { get; private set; }

    /// <summary>Quem abre o arquivo do SPED precisa saber onde ele está.</summary>
    public string Caminho { get; private set; } = "";

    public PassoDaPlanilha Passo { get; private set; }

    /// <summary>A leitura ou a conferência em andamento, ou a última.</summary>
    public Task Conta { get; private set; } = Task.CompletedTask;

    public bool Lendo => Passo == PassoDaPlanilha.Ler && !TemErro;

    public bool NasColunas => Passo == PassoDaPlanilha.Colunas;

    /// <summary>Lendo ou com erro, não há o que seguir.</summary>
    public bool TemConteudo => Passo != PassoDaPlanilha.Ler;

    public bool Conferindo => Passo == PassoDaPlanilha.Conferir;

    public string Situacao => _lidas == 0 ? "Lendo a planilha…" : $"Lendo a planilha… {FormatoBr.SemZeros(_lidas)} linhas";

    public string Erro { get; private set; } = "";

    public bool TemErro => Erro.Length > 0;

    public bool EhSped { get; private set; }

    public bool EhNota { get; private set; }

    // Passo 1: as colunas.
    public IReadOnlyList<Opcao<int>> Abas { get; private set; } = [];

    public bool TemAbas => Abas.Count > 1;

    public int QualAba
    {
        get => _qualAba;
        set
        {
            if (value >= 0 && value < Abas.Count && Mudar(ref _qualAba, value))
            {
                Conta = LerAba(value);
            }
        }
    }

    public bool AbaVazia => NasColunas && _aba.Linhas.Count == 0;

    public bool AbaCheia => !AbaVazia;

    /// <summary>As primeiras linhas, para a pessoa dizer qual tem os títulos.</summary>
    public IReadOnlyList<Opcao<int>> Titulos { get; private set; } = [];

    /// <summary>A posição entre as linhas lidas. −1 sem títulos.</summary>
    public int LinhaDoTitulo
    {
        get => _titulo;
        set
        {
            if (Titulos.Any(t => t.Valor == value) && Mudar(ref _titulo, value))
            {
                Adivinhar(Palpite.Com(_aba.Linhas, value, _lista.Onde));
            }
        }
    }

    public IReadOnlyList<CampoDaPlanilha> Campos { get; }

    public IReadOnlyList<ColunaDaPrevia> Previa { get; private set; } = [];

    /// <summary>O que o programa escolheu e a pessoa precisa saber.</summary>
    public string Avisos { get; private set; } = "";

    public bool TemAvisos => Avisos.Length > 0;

    /// <summary>0,18 pode ser 18% ou 0,18%.</summary>
    public bool PerguntaFracao => NasColunas && Conferidor.PareceFracao(_aba.Linhas, Escolhido());

    public bool EhFracao { get => _fracao != false; set => MudarFracao(value, true); }

    public bool NaoEhFracao { get => _fracao == false; set => MudarFracao(value, false); }

    /// <summary>Sem a coluna do tipo, só a pessoa sabe o que são as compras.</summary>
    public bool PerguntaTipo => _lista.Onde == OndeColar.Compras && Coluna(Campo.Tipo) == CampoDaPlanilha.Nenhuma;

    public static IReadOnlyList<Opcao<TipoDasCompras>> Tipos { get; } =
    [
        new(TipoDasCompras.PeloNome, "Misturado", "Energia, aluguel e serviços viram despesa pelo nome"),
        new(TipoDasCompras.Mercadorias, "Mercadorias", "Para revender ou usar na produção"),
        new(TipoDasCompras.Despesas, "Despesas", "Energia, serviços, aluguel"),
    ];

    public TipoDasCompras Tipo { get => _tipo; set => Mudar(ref _tipo, value); }

    // Passo 2: conferir.
    public IReadOnlyList<LinhaPorConferir> Linhas { get; private set; } = [];

    public bool NadaAqui => Linhas.Count == 0;

    public string Resposta => _somadas.Count == 0 ? "Nenhuma linha serve. Veja o que houve em cada uma."
        : _lista.Onde == OndeColar.Cadastros ? $"{_lista.Contar(_somadas.Count)}." : $"{_lista.Contar(_somadas.Count)}, {FormatoBr.Reais(_somadas.Sum(l => l.Valor))}.";

    public string Complemento => _lista.Onde == OndeColar.Cadastros || _somadas.Count == 0 ? "Desmarque o que não deve entrar."
        : $"{(EhVendaOuCompra ? "É o valor de um mês. " : "")}Confira com o total da sua planilha e desmarque o que não deve entrar.";

    /// <summary>O que muda a conta e não aparece olhando as primeiras linhas.</summary>
    public string Alertas { get; private set; } = "";

    public bool TemAlertas => Alertas.Length > 0;

    public string QuantasTodas => _todas.Count.ToString("0", null);

    public string QuantasEntram => _entram.Count.ToString("0", null);

    public string QuantasComProblema => _todas.Count(l => l.TemProblema).ToString("0", null);

    public string QuantasDeFora => _todas.Count(l => !l.Entra).ToString("0", null);

    public bool Todas { get => _mostra == LinhasAConferir.Todas; set => Mostrar(value, LinhasAConferir.Todas); }

    public bool SoAsQueEntram { get => _mostra == LinhasAConferir.Entram; set => Mostrar(value, LinhasAConferir.Entram); }

    public bool SoComProblema { get => _mostra == LinhasAConferir.ComProblema; set => Mostrar(value, LinhasAConferir.ComProblema); }

    public bool SoAsDeFora { get => _mostra == LinhasAConferir.DeFora; set => Mostrar(value, LinhasAConferir.DeFora); }

    public bool TemRepetidos { get; private set; }

    public string TextoDeSomar { get; private set; } = "";

    public bool Somar
    {
        get => _somar;
        set
        {
            if (Mudar(ref _somar, value))
            {
                Contar();
            }
        }
    }

    public bool TemOcultas => _aba.Ocultas > 0;

    public string TextoDasOcultas => _aba.Ocultas == 1 ? "Incluir 1 linha escondida no Excel" : $"Incluir {FormatoBr.SemZeros(_aba.Ocultas)} linhas escondidas no Excel";

    public bool ComOcultas
    {
        get => _comOcultas;
        set
        {
            if (Mudar(ref _comOcultas, value))
            {
                Conta = Conferir(_todas.Where(l => l.Entra != l.Linha.Entra).ToDictionary(l => l.Numero, l => l.Entra));
            }
        }
    }

    public bool TemLista => Conferindo && _lista.JaTem > 0;

    public string TextoDaLista => $"A lista já tem {_lista.Contar(_lista.JaTem)}:";

    /// <summary>Nenhuma das duas vem marcada: uma apaga o que a pessoa fez, e a outra pode repetir tudo.</summary>
    public bool? Trocar { get; private set; }

    public bool VaiTrocar { get => Trocar == true; set => Decidir(value, true); }

    public bool VaiJuntar { get => Trocar == false; set => Decidir(value, false); }

    /// <summary>O que ainda falta, ou o que vai ficar de fora por não caber.</summary>
    public string Falta
    {
        get
        {
            var cabem = GruposVM.Maximo - (Trocar == false ? _lista.JaTem : 0);
            return !Conferindo || _somadas.Count == 0 ? ""
                : TemLista && Trocar is null ? "Escolha se troca a lista ou se junta a ela."
                : _somadas.Count > cabem ? $"Só cabem {_lista.Contar(Math.Max(cabem, 0))}. {(_somadas.Count - cabem == 1 ? "O último fica" : $"Os últimos {FormatoBr.SemZeros(_somadas.Count - cabem)} ficam")} de fora."
                : _aba.Cortada ? $"A planilha passa de {FormatoBr.SemZeros(ArquivoDePlanilha.MaximoDeLinhas)} linhas. O resto não foi lido." : "";
        }
    }

    public string TextoDoBotao => Conferindo ? $"Trazer {_lista.Contar(Math.Min(_somadas.Count, GruposVM.Maximo))}" : "Conferir";

    public bool PodeSeguir => !_ocupada && (NasColunas ? !AbaVazia : Conferindo && _somadas.Count > 0 && (_lista.JaTem == 0 || Trocar is not null) && (Trocar != false || _lista.JaTem < GruposVM.Maximo));

    /// <summary>Lê fora da linha da janela, que continua respondendo.</summary>
    public Task Abrir(string caminho)
    {
        Caminho = caminho;
        return Abrir(Path.GetFileName(caminho), () => new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
    }

    internal Task Abrir(string nome, Func<Stream> abrir)
    {
        (NomeDoArquivo, EhArquivo) = (nome, true);
        return Conta = Ler(cancelar =>
        {
            using var arquivo = abrir();
            var planilha = ArquivoDePlanilha.Abrir(arquivo);
            // A primeira pode ser só a capa.
            var (qual, aba) = (0, planilha.Ler(0, Progresso(), cancelar));
            for (var i = 1; aba.Linhas.Count == 0 && i < planilha.Abas.Count; i++)
            {
                (qual, aba) = (i, planilha.Ler(i, Progresso(), cancelar));
            }
            return (planilha, aba.Linhas.Count == 0 ? 0 : qual, aba);
        });
    }

    /// <summary>O que foi copiado do Excel, quando há o que conferir. Sem dúvida nas colunas, vai direto para as linhas.</summary>
    public Task Colar(string texto)
    {
        (NomeDoArquivo, _arquivo) = ("O que você copiou", null);
        Usar(0, new(TextoEmLinhas.Ler(texto)));
        return Campos.All(c => !c.Obrigatorio || c.Coluna != CampoDaPlanilha.Nenhuma) ? Seguir() : Task.CompletedTask;
    }

    /// <summary>Conferir, e depois trazer.</summary>
    public async Task Seguir()
    {
        if (!PodeSeguir)
        {
            return;
        }
        if (Conferindo)
        {
            Trazer();
            return;
        }
        foreach (var c in Campos)
        {
            c.Erro = c.Obrigatorio && c.Coluna == CampoDaPlanilha.Nenhuma ? $"Escolha a coluna de {c.Nome}." : Repetida(c);
        }
        if (Campos.Any(c => c.Erro.Length > 0))
        {
            return;
        }
        await (Conta = Conferir());
    }

    public void Voltar()
    {
        Passo = PassoDaPlanilha.Colunas;
        Avisar();
    }

    public void Cancelar() => _fechou.Cancel();

    public void IrParaNota()
    {
        PediuNota?.Invoke();
        Acabou?.Invoke();
    }

    public void IrParaSped()
    {
        PediuSped?.Invoke();
        Acabou?.Invoke();
    }

    private Progress<int> Progresso() => new(n =>
    {
        if (Lendo && Mudar(ref _lidas, n, nameof(Situacao)))
        {
            Avisar(nameof(Situacao));
        }
    });

    private async Task LerAba(int qual)
    {
        var arquivo = _arquivo!;
        await Ler(cancelar => (arquivo, qual, arquivo.Ler(qual, Progresso(), cancelar)));
    }

    private async Task Ler(Func<CancellationToken, (ArquivoDePlanilha Arquivo, int Qual, AbaLida Aba)> ler)
    {
        (Erro, EhSped, EhNota, _lidas, _ocupada) = ("", false, false, 0, true);
        Avisar(nameof(PodeSeguir));
        try
        {
            var leitura = Task.Run(() => ler(_fechou.Token), CancellationToken.None);
            if (await Task.WhenAny(leitura, Task.Delay(Espera, CancellationToken.None)) != leitura)
            {
                Passo = PassoDaPlanilha.Ler;
                Avisar();
            }
            (_arquivo, var qual, var aba) = await leitura;
            if (!_fechou.IsCancellationRequested)
            {
                Usar(qual, aba);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception e) when (e is ErroDaPlanilha or IOException or UnauthorizedAccessException)
        {
            (Erro, EhSped, EhNota) = (e is ErroDaPlanilha ? e.Message : ErroDaPlanilha.Presa, e is ErroDaPlanilha { EhSped: true }, e is ErroDaPlanilha { EhNota: true });
            (Passo, _arquivo, _ocupada) = (PassoDaPlanilha.Ler, null, false);
            Avisar();
        }
    }

    private void Usar(int qual, AbaLida aba)
    {
        (_qualAba, _aba, _ocupada, _fracao, _comOcultas, Trocar) = (qual, aba, false, null, false, null);
        Abas = [.. (_arquivo?.Abas ?? [""]).Select((n, i) => new Opcao<int>(i, n))];
        Titulos = [new(-1, "Sem títulos"), .. aba.Linhas.Take(LinhasDeTitulo).Select((l, i) => new Opcao<int>(i, $"Linha {l.Numero}", string.Join(", ", l.Celulas.Where(c => c.Length > 0).Take(4))))];
        Passo = PassoDaPlanilha.Colunas;
        Adivinhar(Palpite.De(aba.Linhas, _lista.Onde));
    }

    /// <summary>Põe o palpite nos campos. Com os mesmos títulos da outra vez, vale o que a pessoa escolheu.</summary>
    private void Adivinhar(Palpite palpite)
    {
        (_palpite, _titulo) = (palpite, palpite.Titulo);
        var titulos = TitulosDe(palpite.Titulo);
        var lembrou = _lembradas.Achar(_lista.Onde, titulos);
        var dados = _aba.Linhas.Skip(palpite.Titulo + 1).ToList();
        // As colunas sem nada não aparecem.
        var largura = _aba.Linhas.Count == 0 ? 0 : _aba.Linhas.Max(l => l.Celulas.Count);
        List<Opcao<int>> colunas = [];
        for (var i = 0; i < largura; i++)
        {
            var titulo = i < titulos.Count ? titulos[i] : "";
            var exemplo = dados.Select(l => l.Na(i)).FirstOrDefault(c => c.Length > 0) ?? "";
            if (titulo.Length > 0 || exemplo.Length > 0)
            {
                colunas.Add(new(i, titulo.Length > 0 ? $"{Letra(i)}: {titulo}" : $"Coluna {Letra(i)}", exemplo));
            }
        }
        foreach (var c in Campos)
        {
            // Entre duas possibilidades, quem escolhe é a pessoa.
            var coluna = lembrou is not null ? lembrou.GetValueOrDefault(c.Campo, SemLembranca(c.Campo))
                : c.Campo == Campo.Valor && palpite.Duvida.Length > 0 ? CampoDaPlanilha.Nenhuma : palpite.Colunas.GetValueOrDefault(c.Campo, CampoDaPlanilha.Nenhuma);
            c.Usar(c.Obrigatorio && coluna == CampoDaPlanilha.Nenhuma ? [new(CampoDaPlanilha.Nenhuma, "Escolha a coluna"), .. colunas] : [new(CampoDaPlanilha.Nenhuma, "Não tem"), .. colunas], coluna);
        }
        Avisos = string.Join(' ', lembrou is not null ? ["Usei as colunas que você escolheu da última vez."]
            : palpite.Duvida.Length > 0 ? [$"{palpite.Duvida} Escolha a coluna do valor total de cada linha.", .. palpite.Avisos] : palpite.Avisos);
        Avisar();
        Amostra();

        // O que foi lembrado sem o CFOP, de antes de ele existir, não desliga a regra do que é venda.
        int SemLembranca(Campo campo) => campo == Campo.Cfop && palpite.Colunas.TryGetValue(campo, out var achada) && !lembrou.Values.Contains(achada)
            ? achada : CampoDaPlanilha.Nenhuma;
    }

    private void Escolheu(CampoDaPlanilha campo)
    {
        campo.Erro = Repetida(campo);
        foreach (var outro in Campos.Where(c => c != campo && c.Erro.Length > 0))
        {
            outro.Erro = Repetida(outro);
        }
        _fracao = campo.Campo == Campo.Aliquota ? null : _fracao;
        Amostra();
        foreach (var nome in (string[])[nameof(PerguntaFracao), nameof(EhFracao), nameof(NaoEhFracao), nameof(PerguntaTipo)])
        {
            Avisar(nome);
        }
    }

    private string Repetida(CampoDaPlanilha campo) =>
        campo.Coluna != CampoDaPlanilha.Nenhuma && Campos.FirstOrDefault(c => c != campo && c.Coluna == campo.Coluna) is { } outro ? $"Esta coluna já é a de {outro.Nome}. Escolha outra." : "";

    private void Amostra()
    {
        var titulos = TitulosDe(_titulo);
        var dados = _aba.Linhas.Skip(_titulo + 1).Take(LinhasDaPrevia).ToList();
        Previa = [new("Linha", "", "", [.. dados.Select(l => $"{l.Numero}")]), .. Campos[0].Opcoes.Where(o => o.Valor != CampoDaPlanilha.Nenhuma).Take(ColunasDaPrevia).Select(o => new ColunaDaPrevia(
            Letra(o.Valor), o.Valor < titulos.Count ? titulos[o.Valor] : "", Campos.FirstOrDefault(c => c.Coluna == o.Valor)?.Nome ?? "", [.. dados.Select(l => l.Na(o.Valor))]))];
        Avisar(nameof(Previa));
    }

    /// <param name="marcas">O que a pessoa já marcou ou desmarcou, pelo número da linha.</param>
    private async Task Conferir(Dictionary<int, bool>? marcas = null)
    {
        _ocupada = true;
        Avisar(nameof(PodeSeguir));
        var (linhas, escolhido, onde, escolhas, existe) = (_aba.Linhas, Escolhido(), _lista.Onde, new EscolhasDaPlanilha(_fracao, _tipo, _comOcultas), _lista.Existe);
        var conferidas = await Task.Run(() => ComAsTabelas(Conferidor.Conferir(linhas, escolhido, onde, escolhas), existe));
        _ocupada = false;
        if (_fechou.IsCancellationRequested)
        {
            return;
        }
        _todas = [.. conferidas.Select(l => new LinhaPorConferir(l, Contar))];
        foreach (var linha in _todas.Where(l => marcas?.ContainsKey(l.Numero) == true))
        {
            linha.Marcar(marcas![linha.Numero]);
        }
        Passo = PassoDaPlanilha.Conferir;
        _mostra = LinhasAConferir.Todas;
        Filtrar();
        Contar();
        Avisar();
    }

    private static List<LinhaConferida> ComAsTabelas(IReadOnlyList<LinhaConferida> linhas, Func<string, bool>? existe)
    {
        Dictionary<string, bool> vistos = [];
        bool NaoAchei(string? codigo)
        {
            if (codigo is null || existe is null)
            {
                return false;
            }
            if (!vistos.TryGetValue(codigo, out var ha))
            {
                vistos[codigo] = ha = existe(codigo);
            }
            return !ha;
        }
        return [.. linhas.Select(l => l.Entra && NaoAchei(l.Linha!.Codigo)
            ? l with { Situacao = SituacaoDaLinha.Aviso, Problemas = [.. l.Problemas, $"não achei o código {l.Codigo}: fica com a tributação integral."] } : l)];
    }

    private void Contar()
    {
        _entram = [.. _todas.Where(l => l.Entra).Select(l => l.Linha.Linha!)];
        var somadas = Conferidor.Somar(_entram);
        TemRepetidos = somadas.Count < _entram.Count;
        TextoDeSomar = $"{(_lista.Onde == OndeColar.Cadastros ? "Juntar" : "Somar")} os repetidos: {FormatoBr.SemZeros(_entram.Count)} linhas viram {_lista.Contar(somadas.Count)}";
        _somadas = Somar ? somadas : _entram;
        var daColuna = _todas.Where(l => l.Entra).Select(l => l.Linha.AvisoDaColuna).OfType<string>().Distinct();
        Alertas = string.Join('\n', daColuna.Concat(Conferidor.DoQueFicouDeFora(_todas.Where(l => !l.Entra).Select(l => l.Linha))).Concat(SemCodigo()));
        foreach (var nome in (string[])[nameof(Alertas), nameof(TemAlertas), nameof(Resposta), nameof(Complemento), nameof(QuantasEntram), nameof(QuantasDeFora), nameof(TemRepetidos), nameof(TextoDeSomar), nameof(Falta), nameof(TextoDoBotao), nameof(PodeSeguir)])
        {
            Avisar(nome);
        }
    }

    private bool EhVendaOuCompra => _lista.Onde is OndeColar.Vendas or OndeColar.Compras;

    /// <summary>Um resumo só, mesmo com milhares de linhas sem código.</summary>
    private IEnumerable<string> SemCodigo()
    {
        var sem = _somadas.Where(l => !l.Despesa && l.Codigo is null).ToList();
        if (!EhVendaOuCompra || sem.Count == 0)
        {
            yield break;
        }
        var parte = sem.Sum(l => l.Valor) * 100 / _somadas.Sum(l => l.Valor);
        // Arredondar não pode dizer "0%" de algo, nem "100%" do que não é tudo.
        var porcento = parte < 1 ? "menos de 1%" : parte > 99 && sem.Count < _somadas.Count ? "mais de 99%" : FormatoBr.Porcento(decimal.Round(parte, 0, MidpointRounding.AwayFromZero));
        yield return $"{_lista.Contar(sem.Count)} sem NCM ou NBS ({porcento} do valor): {(sem.Count == 1 ? "entra" : "entram")} com a tributação integral.";
    }

    private void Trazer()
    {
        if (_titulo >= 0)
        {
            _lembradas.Lembrar(_lista.Onde, TitulosDe(_titulo), Campos.Where(c => c.Coluna != CampoDaPlanilha.Nenhuma).ToDictionary(c => c.Campo, c => c.Coluna));
        }
        Recado = _lista.Trazer(_somadas, Trocar == true);
        Acabou?.Invoke();
    }

    private void Mostrar(bool acendeu, LinhasAConferir quais)
    {
        if (acendeu && _mostra != quais)
        {
            _mostra = quais;
            Filtrar();
            Avisar(nameof(Linhas));
            Avisar(nameof(NadaAqui));
        }
    }

    private void Filtrar() => Linhas = _mostra switch
    {
        LinhasAConferir.Entram => [.. _todas.Where(l => l.Entra)],
        LinhasAConferir.ComProblema => [.. _todas.Where(l => l.TemProblema)],
        LinhasAConferir.DeFora => [.. _todas.Where(l => !l.Entra)],
        _ => _todas,
    };

    private void MudarFracao(bool acendeu, bool valor)
    {
        if (acendeu)
        {
            _fracao = valor;
            Avisar(nameof(EhFracao));
            Avisar(nameof(NaoEhFracao));
        }
    }

    private void Decidir(bool acendeu, bool trocar)
    {
        if (acendeu)
        {
            Trocar = trocar;
            foreach (var nome in (string[])[nameof(VaiTrocar), nameof(VaiJuntar), nameof(Falta), nameof(PodeSeguir)])
            {
                Avisar(nome);
            }
        }
    }

    private Palpite Escolhido() => _palpite with { Colunas = Campos.Where(c => c.Coluna != CampoDaPlanilha.Nenhuma).ToDictionary(c => c.Campo, c => c.Coluna) };

    private int Coluna(Campo campo) => Campos.FirstOrDefault(c => c.Campo == campo)?.Coluna ?? CampoDaPlanilha.Nenhuma;

    private IReadOnlyList<string> TitulosDe(int linha) => linha >= 0 && linha < _aba.Linhas.Count ? _aba.Linhas[linha].Celulas : [];

    /// <summary>A, B… Z, AA: como o Excel chama a coluna.</summary>
    private static string Letra(int coluna) => coluna < 26 ? ((char)('A' + coluna)).ToString() : Letra(coluna / 26 - 1) + Letra(coluna % 26);
}
