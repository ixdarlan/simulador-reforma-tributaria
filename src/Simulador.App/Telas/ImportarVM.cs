using System.Collections.ObjectModel;
using System.IO;
using Simulador.App.Base;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;
using Simulador.Sped;

namespace Simulador.App.Telas;

public enum PassoDaImportacao { Escolher, Ler, Conferir }

/// <summary>Uma linha da tabela Conferir. O objeto continua o mesmo quando uma resposta muda o valor: quem está com o foco nela continua.</summary>
public sealed class LinhaImportada(ItemLido item) : Observavel
{
    private ItemLido _item = item;

    public ItemLido Item
    {
        get => _item;
        internal set
        {
            if (_item != value)
            {
                _item = value;
                Avisar();
            }
        }
    }

    public string Id => Item.Id;

    public string Grupo => Item.Grupo switch
    {
        GrupoDeItens.Empresa => "Empresa",
        GrupoDeItens.Vendas => "Vendas",
        GrupoDeItens.Compras => "Compras e despesas",
        GrupoDeItens.EstoqueEPrazos => "Estoque e prazos",
        _ => "Fora da conta",
    };

    public string Nome => Item.Nome;

    public string Valor => Item.Valor;

    public string DeOnde => Item.DeOnde;

    public string Motivo => Item.Motivo ?? "";

    public bool TemMotivo => Motivo.Length > 0;

    public bool Falta => Item.Como == Sped.Como.FaltaResponder;

    public string Como => Item.Como switch
    {
        Sped.Como.Lido => "lido",
        Sped.Como.Deduzido => "deduzido",
        Sped.Como.FaltaResponder => "falta responder",
        _ => "fora da conta",
    };

    public string Icone => Item.Como switch
    {
        Sped.Como.Lido => "IconePapel",
        Sped.Como.Deduzido => "IconeIgual",
        Sped.Como.FaltaResponder => "IconeInterrogacao",
        _ => "IconeTraco",
    };

    /// <summary>A conta que o programa não sabe classificar, à espera de um sim ou não.</summary>
    public bool Pergunta => Item.Conta is not null && Falta;

    /// <summary>A pessoa já disse, e pode mudar de ideia.</summary>
    public bool Respondida => Item.Conta is not null && !Falta;

    /// <summary>É o que o leitor de tela diz da linha.</summary>
    public string Leitura => $"{Nome}, {Valor}, {Como}. {DeOnde}{(TemMotivo ? $". {Motivo}" : "")}";

    public override string ToString() => Leitura;
}

/// <summary>O número da conta ao lado do que o arquivo traz.</summary>
public sealed record ConferenciaNaTela(Conferencia Conferencia)
{
    public string Nome => Conferencia.Nome;

    public string NaConta => FormatoBr.Numero(Conferencia.NaConta);

    public string NoArquivo => FormatoBr.Numero(Conferencia.NoArquivo);

    public bool Bate => Conferencia.Bate;

    public string Resultado => Bate ? "Confere." : $"Diferença de {FormatoBr.Reais(Math.Abs(Conferencia.NaConta - Conferencia.NoArquivo))}. {Conferencia.SeNaoBate}";

    public override string ToString() => $"{Nome}: {NaConta} na conta, {NoArquivo} no arquivo. {Resultado}";
}

/// <summary>Importar: escolher o arquivo, ler e conferir. Nada muda na empresa aberta até a pessoa usar os números.</summary>
public sealed class ImportarVM : Observavel
{
    public const string NaoLeu = "Não consegui ler o arquivo. Veja se ele está aberto em outro programa.";

    /// <summary>Arquivo comum termina antes disto, e a barra nem aparece.</summary>
    private static readonly TimeSpan Espera = TimeSpan.FromMilliseconds(400);

    private readonly TabelasEmbutidas _tabelas;
    private readonly EmpresaVM _empresa;
    private readonly Lazy<ClassificadorDeContas> _classificador = new(() => new(PlanoReferencial.Carregar()));
    private readonly Dictionary<string, decimal> _respostas = [];
    private readonly HashSet<string> _puladas = [];
    private CancellationTokenSource? _lendo;
    private Ecd? _ecd;
    private Rascunho? _rascunho;
    private string _nome = "", _erro = "", _resposta = "", _erroDaResposta = "";
    private decimal _progresso;
    private bool _soFalta, _atualizar;

    public ImportarVM(TabelasEmbutidas tabelas, EmpresaVM empresa)
    {
        (_tabelas, _empresa) = (tabelas, empresa);
        empresa.PropertyChanged += (_, _) =>
        {
            Avisar(nameof(PodeAtualizar));
            Avisar(nameof(NomeDaAberta));
            Avisar(nameof(OutraEmpresa));
            Avisar(nameof(EhOutraEmpresa));
        };
    }

    /// <summary>O que dizer à pessoa quando a leitura acaba ou quando os números são usados.</summary>
    public event Action<string>? Contou;

    /// <summary>A empresa montada está aberta.</summary>
    public event Action? Usou;

    public PassoDaImportacao Passo { get; private set; }

    public bool Escolhendo => Passo == PassoDaImportacao.Escolher;

    public bool Lendo => Passo == PassoDaImportacao.Ler;

    public bool Conferindo => Passo == PassoDaImportacao.Conferir;

    /// <summary>O nome do arquivo escolhido. O caminho não fica guardado.</summary>
    public string Nome => _nome;

    public bool TemNome => Nome.Length > 0;

    public string Erro => _erro;

    public bool TemErro => Erro.Length > 0;

    public decimal Progresso => _progresso;

    public string Situacao => Lendo ? $"lendo {FormatoBr.Porcento(decimal.Round(Progresso * 100))}" : Conferindo ? "lido" : TemErro ? "não serve" : "não escolhido";

    public string Resumo => _ecd is { } e ? $"{e.Nome}, {FormatoBr.Data(e.Inicio)} a {FormatoBr.Data(e.Fim)}." : "O ano da contabilidade: receita, despesas, estoque e prazos.";

    public string Titulo => _ecd is { } e ? $"Média do mês em {e.Fim.Year}" : "";

    public ObservableCollection<LinhaImportada> Linhas { get; } = [];

    public IReadOnlyList<ConferenciaNaTela> Conferencias => [.. (_rascunho?.Conferencias ?? []).Select(c => new ConferenciaNaTela(c))];

    public bool TemConferencias => Conferencias.Count > 0;

    public IReadOnlyList<string> Avisos => [.. (_rascunho?.Avisos ?? []).Select(a => a.Texto)];

    /// <summary>Quantas linhas esperam a pessoa.</summary>
    public int Faltam => _rascunho?.Itens.Count(i => i.Como == Como.FaltaResponder) ?? 0;

    public bool SoFalta
    {
        get => _soFalta;
        set
        {
            if (Mudar(ref _soFalta, value))
            {
                Avisar(nameof(Tudo));
                AcertarAsLinhas();
            }
        }
    }

    public bool Tudo { get => !SoFalta; set => SoFalta = !value; }

    public bool NadaFalta => Conferindo && SoFalta && Linhas.Count == 0;

    /// <summary>A de maior efeito entre as que a pessoa não respondeu nem pulou.</summary>
    public Pergunta? Pergunta => _rascunho?.Perguntas.FirstOrDefault(p => !_respostas.ContainsKey(p.Id) && !_puladas.Contains(p.Id));

    public bool TemPergunta => Conferindo && Pergunta is not null;

    public string Efeito => Pergunta is not { } p ? ""
        : p.Id == RascunhoDaEmpresa.ParaEmpresas ? $"{p.PorQue} Se for tudo, são {FormatoBr.Reais(p.EfeitoEmReais)} por mês."
        : $"{p.PorQue} Com {FormatoBr.Porcento(p.Exemplo)}, a sobra muda {FormatoBr.Reais(p.EfeitoEmReais)} por mês em 2027.";

    public bool PodePerguntarDeNovo => Conferindo && Pergunta is null && _rascunho!.Perguntas.Count > 0;

    public string Resposta
    {
        get => _resposta;
        set
        {
            if (Mudar(ref _resposta, value))
            {
                Mudar(ref _erroDaResposta, "", nameof(ErroDaResposta));
            }
        }
    }

    public string ErroDaResposta => _erroDaResposta;

    /// <summary>Com uma empresa aberta, dá para trocar só o que veio de arquivo. De outro CNPJ, nunca.</summary>
    public bool PodeAtualizar => _empresa.Dados is { } aberta && aberta.Grupos.Count > 0 && _ecd is { } ecd && (aberta.Cnpj is null || aberta.Cnpj == ecd.Cnpj);

    /// <summary>Os números de um CNPJ não entram na empresa de outro.</summary>
    public bool EhOutraEmpresa => Conferindo && _empresa.Dados is { Cnpj: { } aberta } && _ecd is { } ecd && aberta != ecd.Cnpj;

    public string OutraEmpresa => EhOutraEmpresa ? $"Este arquivo não é de {_empresa.Dados!.Nome}: o CNPJ é outro. Os números abrem uma empresa nova." : "";

    public string NomeDaAberta => $"Atualizar {_empresa.Dados?.Nome}";

    public bool Atualizar { get => _atualizar && PodeAtualizar; set { if (Mudar(ref _atualizar, value)) { Avisar(nameof(CriarNova)); } } }

    public bool CriarNova { get => !Atualizar; set => Atualizar = !value; }

    private Hipoteses Hipoteses => _empresa.Dados is { Cnpj: { } cnpj } && cnpj == _ecd?.Cnpj ? _empresa.Hipoteses.Atual : new();

    /// <summary>Lê o arquivo fora da linha da janela, que continua respondendo.</summary>
    public Task Ler(string caminho) => Ler(Path.GetFileName(caminho), () => File.OpenRead(caminho));

    /// <summary>A ECD inventada que vai dentro do programa.</summary>
    public Task LerExemplo() => Ler("ecd-exemplo.txt", () => typeof(ImportarVM).Assembly.GetManifestResourceStream("exemplos/sped/ecd-exemplo.txt")!);

    internal async Task Ler(string nome, Func<Stream> abrir)
    {
        _lendo?.Cancel();
        var vez = _lendo = new();
        var cancelar = vez.Token;
        Limpar();
        _nome = nome;
        var progresso = new Progress<decimal>(p =>
        {
            if (!cancelar.IsCancellationRequested && Mudar(ref _progresso, p, nameof(Progresso)))
            {
                Avisar(nameof(Situacao));
            }
        });
        try
        {
            var hipoteses = _empresa.Hipoteses.Atual;
            var leitura = Task.Run(() =>
            {
                using var arquivo = abrir();
                var tipo = Reconhecedor.Reconhecer(arquivo);
                if (tipo != TipoDeArquivo.Ecd)
                {
                    throw new ErroDoSped(tipo switch
                    {
                        TipoDeArquivo.EfdIcmsIpi => "Esta é a EFD ICMS/IPI. Esta versão do programa lê só a ECD.",
                        TipoDeArquivo.EfdContribuicoes => "Esta é a EFD-Contribuições. Esta versão do programa lê só a ECD.",
                        _ => Reconhecedor.PorQueNao(tipo),
                    });
                }
                var ecd = LeitorDaEcd.Ler(arquivo, progresso, cancelar);
                return (Ecd: ecd, Rascunho: RascunhoDaEmpresa.Montar(ecd, new Dictionary<string, decimal>(), hipoteses, _tabelas, _classificador.Value));
            }, CancellationToken.None);
            if (await Task.WhenAny(leitura, Task.Delay(Espera, CancellationToken.None)) != leitura && !cancelar.IsCancellationRequested)
            {
                IrAoPasso(PassoDaImportacao.Ler);
            }
            var (lida, rascunho) = await leitura;
            if (cancelar.IsCancellationRequested)
            {
                return;
            }
            (_ecd, _rascunho) = (lida, rascunho);
            _atualizar = _empresa.Dados?.Cnpj is { } cnpj && cnpj == lida.Cnpj;
            AcertarAsLinhas();
            IrAoPasso(PassoDaImportacao.Conferir);
            Contou?.Invoke($"ECD lida: {lida.Contas.Count} contas. {(Faltam == 0 ? "Nada falta responder." : $"{Faltam} esperam a sua resposta.")}");
        }
        catch (OperationCanceledException)
        {
            // Quem cancelou já voltou ao começo.
        }
        catch (Exception e) when (e is ErroDoSped or IOException or UnauthorizedAccessException)
        {
            if (!cancelar.IsCancellationRequested)
            {
                _erro = e is ErroDoSped ? e.Message : NaoLeu;
                IrAoPasso(PassoDaImportacao.Escolher);
                Contou?.Invoke(_erro);
            }
        }
    }

    /// <summary>Para a leitura, ou descarta o que foi lido. A empresa aberta continua como estava.</summary>
    public void Cancelar()
    {
        _lendo?.Cancel();
        Limpar();
        _nome = "";
        IrAoPasso(PassoDaImportacao.Escolher);
    }

    /// <summary>Falso quando a resposta não é uma porcentagem que sirva.</summary>
    public bool Responder()
    {
        if (Pergunta is not { } p)
        {
            return false;
        }
        if (FormatoBr.Ler(Resposta) is not { } valor || !RascunhoDaEmpresa.Aceita(p.Id, valor))
        {
            Mudar(ref _erroDaResposta, p.Id == RascunhoDaEmpresa.Crescimento ? "Use uma porcentagem maior que −100%. Se caiu, comece com −." : "Vai de 0% a 100%.", nameof(ErroDaResposta));
            return false;
        }
        _respostas[p.Id] = valor;
        Remontar();
        return true;
    }

    public void Pular()
    {
        if (Pergunta is { } p)
        {
            _puladas.Add(p.Id);
            Resposta = "";
            Avisar();
        }
    }

    public void PerguntarDeNovo()
    {
        _puladas.Clear();
        foreach (var p in _rascunho?.Perguntas ?? [])
        {
            _respostas.Remove(p.Id);
        }
        Remontar();
    }

    /// <summary>Diz se a conta sem área dá crédito. Nulo volta a perguntar.</summary>
    public void Dizer(LinhaImportada linha, bool? daCredito)
    {
        if (linha.Item.Conta is { } conta)
        {
            var id = RascunhoDaEmpresa.DaConta + conta;
            if (daCredito is { } sim)
            {
                _respostas[id] = sim ? 100 : 0;
            }
            else
            {
                _respostas.Remove(id);
            }
            Remontar();
        }
    }

    /// <summary>Abre a empresa montada. Dá para desfazer.</summary>
    public void Usar()
    {
        if (_rascunho is { } r)
        {
            var atualizou = Atualizar;
            _empresa.Importar(r.Empresa, atualizou, Faltam);
            Usou?.Invoke();
            Contou?.Invoke($"{(atualizou ? "Empresa atualizada" : "Empresa montada")} com a ECD de {r.Empresa.AnoDosDados}. Dá para desfazer.");
        }
    }

    private void Limpar()
    {
        (_ecd, _rascunho, _erro, _resposta, _erroDaResposta, _progresso, _soFalta) = (null, null, "", "", "", 0, false);
        _respostas.Clear();
        _puladas.Clear();
        Linhas.Clear();
        Avisar();
    }

    private void Remontar()
    {
        _rascunho = RascunhoDaEmpresa.Montar(_ecd!, _respostas, Hipoteses, _tabelas, _classificador.Value);
        (_resposta, _erroDaResposta) = ("", "");
        AcertarAsLinhas();
        Avisar();
    }

    private void IrAoPasso(PassoDaImportacao passo)
    {
        Passo = passo;
        Avisar();
    }

    // Troca só o que mudou: a linha que continua é a mesma na tela.
    private void AcertarAsLinhas()
    {
        var itens = (_rascunho?.Itens ?? []).Where(i => !SoFalta || i.Como == Como.FaltaResponder).OrderBy(i => i.Grupo).ToList();
        var ficam = itens.Select(i => i.Id).ToHashSet();
        for (var i = Linhas.Count - 1; i >= 0; i--)
        {
            if (!ficam.Contains(Linhas[i].Id))
            {
                Linhas.RemoveAt(i);
            }
        }
        for (var i = 0; i < itens.Count; i++)
        {
            if (i < Linhas.Count && Linhas[i].Id == itens[i].Id)
            {
                Linhas[i].Item = itens[i];
            }
            else
            {
                for (var j = Linhas.Count - 1; j > i; j--)
                {
                    if (Linhas[j].Id == itens[i].Id)
                    {
                        Linhas.RemoveAt(j);
                    }
                }
                Linhas.Insert(i, new(itens[i]));
            }
        }
        Avisar(nameof(NadaFalta));
    }
}
