using System.Collections.ObjectModel;
using System.IO;
using Simulador.App.Base;
using Simulador.Empresa;
using Simulador.Empresa.Notas;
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

    public string RotuloDaConta => Conferencia.RotuloDaConta;

    public string RotuloDoArquivo => Conferencia.RotuloDoArquivo;

    public string Resultado => Bate ? Conferencia.SeBate : $"Diferença de {FormatoBr.Reais(Math.Abs(Conferencia.NaConta - Conferencia.NoArquivo))}. {Conferencia.SeNaoBate}";

    public override string ToString() =>
        $"{Nome}: {RotuloDaConta.ToLowerInvariant()} {NaConta}, {RotuloDoArquivo.ToLowerInvariant()} {NoArquivo}. {Resultado}";
}

/// <summary>Um dos três arquivos que o programa lê, com o que já veio dele.</summary>
public sealed record CartaoDoArquivo(string Titulo, string Situacao, string Arquivo, string Resumo)
{
    public bool TemArquivo => Arquivo.Length > 0;

    public override string ToString() => $"{Titulo}, {Situacao}. {Resumo}";
}

/// <summary>Um arquivo por ler. O caminho não fica guardado.</summary>
internal sealed record Entrada(string Nome, Func<Stream> Abrir);

/// <summary>
/// Importar: escolher os arquivos do SPED ou as notas em XML, ler e conferir. Nada muda na empresa aberta até a pessoa usar os números.
/// </summary>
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
    private readonly Dictionary<TipoDeArquivo, string> _nomes = [];
    private ArquivosLidos _arquivos = new();

    /// <summary>Não nulo quando o que se importa são notas, e não o SPED.</summary>
    private NotasLidas? _notas;
    private NotasSeparadas? _separadas;
    private Rascunho? _rascunho;
    private string _erro = "", _resposta = "", _erroDaResposta = "";
    private decimal _progresso;
    private bool _soFalta, _atualizar, _usada;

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

    /// <summary>A empresa aberta vai dar lugar a outra. Falso quando a pessoa desiste.</summary>
    internal Func<bool> PodeTrocar { get; set; } = () => true;

    public PassoDaImportacao Passo { get; private set; }

    /// <summary>As notas lidas e a empresa do mês que sai delas, para o mapa de clientes e fornecedores.</summary>
    internal (NotasSeparadas, DadosDaEmpresa)? DasNotas => _separadas is { } s && _rascunho is { } r ? (s, r.Empresa) : null;

    public bool TemNotas => DasNotas is not null;

    public bool Escolhendo => Passo == PassoDaImportacao.Escolher;

    public bool Lendo => Passo == PassoDaImportacao.Ler;

    public bool Conferindo => Passo == PassoDaImportacao.Conferir;

    public IReadOnlyList<CartaoDoArquivo> Cartoes => _separadas is { } notas ? [CartaoDasNotas(notas)] :
    [
        Cartao(TipoDeArquivo.Ecd, "ECD", _arquivos.Ecd is null ? 0 : 1, "O ano da contabilidade: receita, despesas, estoque e prazos.",
            () => $"{_arquivos.Ecd!.Nome}, {FormatoBr.Data(_arquivos.Ecd.Inicio)} a {FormatoBr.Data(_arquivos.Ecd.Fim)}."),
        Cartao(TipoDeArquivo.EfdContribuicoes, "EFD-Contribuições", _arquivos.Contribuicoes.Count, "O que se vende, produto a produto, com o PIS e a Cofins de cada um.", () => Meses(_arquivos.Contribuicoes.Select(e => e.Inicio))),
        Cartao(TipoDeArquivo.EfdIcmsIpi, "EFD ICMS/IPI", _arquivos.IcmsIpi.Count, "O que se compra, de quem, e o ICMS de cada nota.", () => Meses(_arquivos.IcmsIpi.Select(e => e.Inicio))),
    ];

    public string Erro => _erro;

    public bool TemErro => Erro.Length > 0;

    public decimal Progresso => _progresso;

    public string Situacao => Lendo ? $"lendo {FormatoBr.Porcento(decimal.Round(Progresso * 100))}" : Conferindo ? "lido" : TemErro ? "não serve" : "não escolhido";

    public string Titulo => _rascunho is { } r ? $"Média do mês{(r.Empresa.AnoDosDados is { } ano ? $" em {ano}" : "")}" : "";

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
        : p.Opcoes is not null ? $"{p.PorQue} A resposta muda a sobra em {FormatoBr.Reais(p.EfeitoEmReais)} por mês em 2027."
        : p.EmReais ? $"{p.PorQue} Com {FormatoBr.Reais(p.Exemplo)}, a sobra muda {FormatoBr.Reais(p.EfeitoEmReais)} por mês em 2027."
        : $"{p.PorQue} Com {FormatoBr.Porcento(p.Exemplo)}, a sobra muda {FormatoBr.Reais(p.EfeitoEmReais)} por mês em 2027.";

    /// <summary>As respostas prontas. Vazia quando a resposta é uma porcentagem.</summary>
    public IReadOnlyList<Opcao> Opcoes => Pergunta?.Opcoes ?? [];

    public bool TemOpcoes => TemPergunta && Opcoes.Count > 0;

    public bool PedeNumero => TemPergunta && Opcoes.Count == 0;

    /// <summary>A unidade do campo da resposta.</summary>
    public string UnidadeDaResposta => Pergunta?.EmReais == true ? "R$" : "%";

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
    public bool PodeAtualizar => _empresa.Dados is { } aberta && aberta.Grupos.Count > 0 && !Vazio && (aberta.Cnpj is null || MesmaDosArquivos(aberta.Cnpj));

    /// <summary>Os números de um CNPJ não entram na empresa de outro.</summary>
    public bool EhOutraEmpresa => Conferindo && _empresa.Dados is { Cnpj: { } aberta } && !MesmaDosArquivos(aberta);

    public string OutraEmpresa => EhOutraEmpresa ? $"{(_notas is not null ? "Estas notas não são" : _arquivos.Quantos == 1 ? "Este arquivo não é" : "Estes arquivos não são")} de {_empresa.Dados!.Nome}: o CNPJ é outro. Os números abrem uma empresa nova." : "";

    private bool Vazio => _notas is null && _arquivos.Vazio;

    // Das notas só fica um resumo do CNPJ. A planilha não diz de quem é, e vale a empresa aberta.
    private bool MesmaDosArquivos(string cnpj) => _separadas is { } notas
        ? notas.Empresa is null || LeitorDaNfe.ResumoDaEmpresa(cnpj) == notas.Empresa
        : ArquivosLidos.MesmaEmpresa(cnpj, _arquivos.Cnpj);

    public string NomeDaAberta => $"Atualizar {_empresa.Dados?.Nome}";

    public bool Atualizar { get => _atualizar && PodeAtualizar; set { if (Mudar(ref _atualizar, value)) { Avisar(nameof(CriarNova)); } } }

    public bool CriarNova { get => !Atualizar; set => Atualizar = !value; }

    private Hipoteses Hipoteses => _empresa.Dados is { Cnpj: { } cnpj } && MesmaDosArquivos(cnpj) ? _empresa.Hipoteses.Atual : new();

    /// <summary>Lê fora da linha da janela, que continua respondendo. O que já foi lido fica, e estes se juntam.</summary>
    public Task Ler(IReadOnlyList<string> caminhos) => caminhos.Any(SaoNotas)
        ? LerNotas((progresso, cancelar) => DosCaminhos(caminhos, progresso, cancelar))
        : Ler(caminhos.Select(c => new Entrada(Path.GetFileName(c), () => File.OpenRead(c))).ToList());

    /// <summary>Uma pasta, ou um XML: é o caminho das notas.</summary>
    internal static bool SaoNotas(string caminho) => Directory.Exists(caminho) || caminho.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);

    private static NotasLidas DosCaminhos(IReadOnlyList<string> caminhos, IProgress<decimal> progresso, CancellationToken cancelar)
    {
        List<ArquivoPorLer> arquivos = [];
        List<string> problemas = [];
        foreach (var caminho in caminhos)
        {
            try
            {
                if (Directory.Exists(caminho))
                {
                    arquivos.AddRange(PastaDeNotas.Arquivos(caminho).Select(PorLer));
                }
                else if (SaoNotas(caminho))
                {
                    arquivos.Add(PorLer(caminho));
                }
                else
                {
                    problemas.Add($"{Path.GetFileName(caminho)}: não é um XML. As notas e os arquivos do SPED se importam separados.");
                }
            }
            catch (ErroDaNota e)
            {
                problemas.Add($"{Path.GetFileName(caminho)}: {e.Message}");
            }
        }
        var lidas = PastaDeNotas.Ler(arquivos, progresso, cancelar);
        return lidas with { Problemas = [.. problemas, .. lidas.Problemas] };

        static ArquivoPorLer PorLer(string c) => new(Path.GetFileName(c), () => File.OpenRead(c));
    }

    /// <summary>A planilha de notas entra pelo caminho das notas em XML. O estado e o regime são os da empresa aberta.</summary>
    public Task LerPlanilhaDeNotas(Func<Stream> abrir)
    {
        var aberta = _empresa.Dados;
        return LerNotas((_, cancelar) =>
        {
            static NotasLidas So(string problema) => new([], new HashSet<string>(), [problema]);
            if (aberta is null)
            {
                return So("Crie ou abra a empresa antes: a planilha não diz o estado nem o regime dela.");
            }
            try
            {
                using var arquivo = abrir();
                var lida = PlanilhaDeNotas.Abrir(arquivo, new(aberta.Regime, aberta.Uf), _tabelas, cancelar);
                return lida.Erro.Length > 0 ? So(lida.Erro) : new(lida.Notas, new HashSet<string>(), lida.Avisos);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return So(PastaDeNotas.NaoAbriu);
            }
        });
    }

    /// <summary>Junta as notas às que já foram lidas e monta o mês. Serve também à planilha de notas.</summary>
    internal async Task LerNotas(Func<IProgress<decimal>, CancellationToken, NotasLidas> ler)
    {
        var (vez, progresso) = Comecar();
        var cancelar = vez.Token;
        try
        {
            var (hipoteses, aberta) = (_empresa.Hipoteses.Atual, _empresa.Dados);
            var respostas = new Dictionary<string, decimal>(_respostas);
            var (antes, separadasAntes) = (_notas ?? NotasLidas.Nenhuma, _separadas);
            var leitura = Task.Run<(NotasLidas? Juntas, NotasSeparadas? Separadas, Rascunho? Rascunho, string Erro)>(() =>
            {
                var novas = ler(progresso, cancelar);
                if (novas.Notas.Count == 0 && (antes.Notas.Count == 0 || novas.Canceladas.Count == 0))
                {
                    var porQue = novas.Problemas.Count > 0 ? string.Join(Environment.NewLine, novas.Problemas) : "Não há nenhuma nota nestes arquivos.";
                    return (null, null, null, porQue);
                }
                var juntas = (NotasDoMes.DeOutraEmpresa(separadasAntes, novas.Notas) ? NotasLidas.Nenhuma : antes).Com(novas);
                if (juntas.Notas.Count > PastaDeNotas.Maximo)
                {
                    return (null, null, null, PastaDeNotas.Demais);
                }
                cancelar.ThrowIfCancellationRequested();
                var montado = RascunhoDasNotas.Montar(juntas, aberta, respostas, hipoteses, _tabelas);
                return (juntas, RascunhoDasNotas.Separar(juntas, aberta, respostas), montado, "");
            }, CancellationToken.None);
            if (await Task.WhenAny(leitura, Task.Delay(Espera, CancellationToken.None)) != leitura && !cancelar.IsCancellationRequested)
            {
                IrAoPasso(PassoDaImportacao.Ler);
            }
            var (notas, separadas, rascunho, erro) = await leitura;
            if (cancelar.IsCancellationRequested)
            {
                return;
            }
            _erro = erro;
            if (rascunho is null)
            {
                IrAoPasso(Vazio ? PassoDaImportacao.Escolher : PassoDaImportacao.Conferir);
                Contou?.Invoke(_erro);
                return;
            }
            if (_notas is null)
            {
                _nomes.Clear();
                _respostas.Clear();
                _puladas.Clear();
            }
            (_arquivos, _notas, _separadas, _rascunho, _usada) = (new(), notas, separadas, rascunho, false);
            _atualizar = _empresa.Dados?.Cnpj is { } cnpj && MesmaDosArquivos(cnpj);
            AcertarAsLinhas();
            IrAoPasso(PassoDaImportacao.Conferir);
            var fora = notas!.Problemas.Count == 0 ? "" : notas.Notas.All(n => n.DePlanilha) ? " Veja os avisos." : " Há arquivos que não entraram: veja os avisos.";
            Contou?.Invoke($"{(notas.Notas.Count == 1 ? "1 nota lida" : $"{notas.Notas.Count} notas lidas")}.{fora} {(Faltam == 0 ? "Nada falta responder." : "Há o que responder.")}");
        }
        catch (ErroDaNota e)
        {
            _erro = e.Message;
            IrAoPasso(Vazio ? PassoDaImportacao.Escolher : PassoDaImportacao.Conferir);
            Contou?.Invoke(_erro);
        }
        catch (OperationCanceledException)
        {
            // Quem cancelou já voltou de onde veio.
        }
    }

    private CartaoDoArquivo CartaoDasNotas(NotasSeparadas s)
    {
        static string Quantas(int n, string uma, string varias) => n == 1 ? $"1 {uma}" : $"{n} {varias}";
        var devolucoes = s.Devolucoes.Count + s.DevolucoesDeCompra.Count;
        var resumo = $"{Quantas(s.Vendas.Count, "de venda", "de venda")}, {Quantas(devolucoes, "devolução", "devoluções")} e {Quantas(s.Compras.Count, "de compra", "de compra")}.";
        return new(NotasDoMes.DeOnde(_notas!.Notas), "lido", Quantas(_notas!.Notas.Count, "nota", "notas"), resumo);
    }

    private (CancellationTokenSource Vez, IProgress<decimal> Progresso) Comecar()
    {
        _lendo?.Cancel();
        var vez = _lendo = new();
        var cancelar = vez.Token;
        (_erro, _progresso) = ("", 0);
        Avisar();
        return (vez, new Progress<decimal>(p =>
        {
            if (!cancelar.IsCancellationRequested && Mudar(ref _progresso, p, nameof(Progresso)))
            {
                Avisar(nameof(Situacao));
            }
        }));
    }

    /// <summary>Os três arquivos inventados que vão dentro do programa.</summary>
    public Task LerExemplo()
    {
        Limpar();
        return Ler(new[] { "ecd-exemplo.txt", "efd-contribuicoes-exemplo.txt", "efd-icms-ipi-exemplo.txt" }
            .Select(n => new Entrada(n, () => typeof(ImportarVM).Assembly.GetManifestResourceStream($"exemplos/sped/{n}")!)).ToList());
    }

    internal Task Ler(string nome, Func<Stream> abrir) => Ler(new Entrada[] { new(nome, abrir) });

    internal async Task Ler(IReadOnlyList<Entrada> entradas)
    {
        if (entradas.Count == 0)
        {
            return;
        }
        var (vez, progresso) = Comecar();
        var cancelar = vez.Token;
        try
        {
            var hipoteses = _empresa.Hipoteses.Atual;
            var respostas = new Dictionary<string, decimal>(_respostas);
            var (antes, jaUsou) = (_arquivos, _usada);
            var leitura = Task.Run(() =>
            {
                var juntos = antes;
                List<string> erros = [];
                Dictionary<TipoDeArquivo, string> nomes = [];
                for (var i = 0; i < entradas.Count; i++)
                {
                    var ordem = i;
                    try
                    {
                        var (tipo, com) = LerUm(entradas[i], new Repasse(p => progresso.Report((ordem + p) / entradas.Count)), cancelar);
                        juntos = Juntar(juntos, com, recomecar: jaUsou && ReferenceEquals(juntos, antes));
                        nomes[tipo] = entradas[i].Nome;
                    }
                    catch (Exception e) when (e is ErroDoSped or IOException or UnauthorizedAccessException)
                    {
                        var porQue = e is ErroDoSped ? e.Message : NaoLeu;
                        erros.Add(entradas.Count == 1 ? porQue : $"{entradas[i].Nome}: {porQue}");
                    }
                }
                cancelar.ThrowIfCancellationRequested();
                var montado = nomes.Count == 0 ? null : RascunhoDaEmpresa.Montar(juntos, respostas, hipoteses, _tabelas, _classificador.Value);
                return (Juntos: juntos, Rascunho: montado, Nomes: nomes, Erros: erros);
            }, CancellationToken.None);
            if (await Task.WhenAny(leitura, Task.Delay(Espera, CancellationToken.None)) != leitura && !cancelar.IsCancellationRequested)
            {
                IrAoPasso(PassoDaImportacao.Ler);
            }
            var (juntos, rascunho, nomes, erros) = await leitura;
            if (cancelar.IsCancellationRequested)
            {
                return;
            }
            _erro = string.Join(Environment.NewLine, erros);
            if (rascunho is null)
            {
                IrAoPasso(_arquivos.Vazio ? PassoDaImportacao.Escolher : PassoDaImportacao.Conferir);
                Contou?.Invoke(_erro);
                return;
            }
            if (_notas is not null || (!_arquivos.Vazio && !ArquivosLidos.MesmaEmpresa(_arquivos.Cnpj, juntos.Cnpj)))
            {
                _nomes.Clear();
                _respostas.Clear();
                _puladas.Clear();
            }
            foreach (var (tipo, nome) in nomes)
            {
                _nomes[tipo] = nome;
            }
            (_arquivos, _notas, _separadas, _rascunho, _usada) = (juntos, null, null, rascunho, false);
            _atualizar = _empresa.Dados?.Cnpj is { } cnpj && ArquivosLidos.MesmaEmpresa(cnpj, juntos.Cnpj);
            AcertarAsLinhas();
            IrAoPasso(PassoDaImportacao.Conferir);
            Contou?.Invoke(TemErro ? _erro : $"{(entradas.Count == 1 ? "Arquivo lido" : $"{entradas.Count} arquivos lidos")}. {(Faltam == 0 ? "Nada falta responder." : $"{Faltam} esperam a sua resposta.")}");
        }
        catch (OperationCanceledException)
        {
            // Quem cancelou já voltou de onde veio.
        }
    }

    private static (TipoDeArquivo Tipo, Func<ArquivosLidos, ArquivosLidos> Com) LerUm(Entrada entrada, IProgress<decimal> progresso, CancellationToken cancelar)
    {
        using var arquivo = entrada.Abrir();
        var tipo = Reconhecedor.Reconhecer(arquivo);
        switch (tipo)
        {
            case TipoDeArquivo.Ecd:
                var ecd = LeitorDaEcd.Ler(arquivo, progresso, cancelar);
                return (tipo, a => a.Com(ecd));
            case TipoDeArquivo.EfdContribuicoes:
                var contribuicoes = LeitorDaEfdContribuicoes.Ler(arquivo, progresso, cancelar);
                return (tipo, a => a.Com(contribuicoes));
            case TipoDeArquivo.EfdIcmsIpi:
                var icms = LeitorDaEfdIcmsIpi.Ler(arquivo, progresso, cancelar);
                return (tipo, a => a.Com(icms));
            default:
                throw new ErroDoSped(Reconhecedor.PorQueNao(tipo));
        }
    }

    // Depois de usar os números, o arquivo de outra empresa começa outra importação em vez de ser recusado.
    private static ArquivosLidos Juntar(ArquivosLidos juntos, Func<ArquivosLidos, ArquivosLidos> com, bool recomecar)
    {
        try
        {
            return com(juntos);
        }
        catch (ErroDoSped) when (recomecar)
        {
            return com(new());
        }
    }

    private CartaoDoArquivo Cartao(TipoDeArquivo tipo, string titulo, int quantos, string oQueTem, Func<string> resumo) =>
        quantos == 0 ? new(titulo, "não escolhido", "", oQueTem) : new(titulo, "lido", quantos == 1 ? _nomes.GetValueOrDefault(tipo, "") : $"{quantos} arquivos", resumo());

    private static string Meses(IEnumerable<DateOnly> inicios)
    {
        static string Mes(DateOnly d) => $"{d.Month:00}/{d.Year}";
        var meses = inicios.Distinct().Order().ToList();
        return meses.Count == 1 ? $"Mês de {Mes(meses[0])}." : $"{meses.Count} meses, de {Mes(meses[0])} a {Mes(meses[^1])}. Vale a média.";
    }

    /// <summary>Avisa na hora, de qualquer linha: quem recebe é que volta para a da janela.</summary>
    private sealed class Repasse(Action<decimal> fazer) : IProgress<decimal>
    {
        public void Report(decimal value) => fazer(value);
    }

    /// <summary>Para a leitura, e fica o que já tinha sido lido. Sem leitura, descarta tudo. A empresa aberta continua como estava.</summary>
    public void Cancelar()
    {
        var lendo = Lendo;
        _lendo?.Cancel();
        if (lendo && !Vazio)
        {
            IrAoPasso(PassoDaImportacao.Conferir);
            return;
        }
        Limpar();
        IrAoPasso(PassoDaImportacao.Escolher);
    }

    /// <summary>Falso quando a resposta não é uma porcentagem que sirva.</summary>
    public bool Responder()
    {
        if (Pergunta is not { } p)
        {
            return false;
        }
        if (FormatoBr.Ler(Resposta) is not { } valor || !(p.EmReais ? RascunhoDasNotas.Aceita(p.Id, valor) : RascunhoDaEmpresa.Aceita(p.Id, valor)))
        {
            Mudar(ref _erroDaResposta, p.EmReais ? $"Vai de R$ 0,01 a {FormatoBr.Reais(Validador.LimiteDoSimples)}, o limite do Simples."
                : p.Id == RascunhoDaEmpresa.Crescimento ? "Use uma porcentagem maior que −100%. Se caiu, comece com −." : "Vai de 0% a 100%.", nameof(ErroDaResposta));
            return false;
        }
        _respostas[p.Id] = valor;
        Remontar();
        return true;
    }

    /// <summary>Responde com uma das opções prontas.</summary>
    public void Escolher(Opcao opcao)
    {
        if (Pergunta is { } p)
        {
            _respostas[p.Id] = opcao.Valor;
            Remontar();
        }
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
            _empresa.EmDia();
            if (!atualizou && !PodeTrocar())
            {
                return;
            }
            var ficou = _empresa.Importar(r.Empresa, atualizou, Faltam);
            _usada = true;
            Usou?.Invoke();
            var deOnde = _notas is null ? $"com os números de {r.Empresa.AnoDosDados}" : "com as notas";
            var naoTrazem = _notas is null ? "O arquivo não traz" : "As notas não trazem";
            Contou?.Invoke($"{(atualizou ? "Empresa atualizada" : "Empresa montada")} {deOnde}. {(ficou.Length > 0 ? $"{naoTrazem} {ficou}: ficou o que já estava. " : "")}Dá para desfazer.");
        }
    }

    private void Limpar()
    {
        (_arquivos, _rascunho, _erro, _resposta, _erroDaResposta, _progresso, _soFalta, _usada) = (new(), null, "", "", "", 0, false, false);
        (_notas, _separadas) = (null, null);
        _nomes.Clear();
        _respostas.Clear();
        _puladas.Clear();
        Linhas.Clear();
        Avisar();
    }

    private void Remontar()
    {
        if (_notas is { } notas)
        {
            // A resposta sobre o lado muda de quem é a pasta.
            _separadas = RascunhoDasNotas.Separar(notas, _empresa.Dados, _respostas);
            _rascunho = RascunhoDasNotas.Montar(notas, _empresa.Dados, _respostas, Hipoteses, _tabelas);
        }
        else
        {
            _rascunho = RascunhoDaEmpresa.Montar(_arquivos, _respostas, Hipoteses, _tabelas, _classificador.Value);
        }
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
