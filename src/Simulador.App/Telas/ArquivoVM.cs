using System.IO;
using Simulador.App.Base;
using Simulador.Empresa;
using Simulador.Empresa.Notas;
using Simulador.Motor;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>O arquivo da simulação aberta e como ela estava quando foi gravada. Sem caminho, ainda não virou arquivo.</summary>
public sealed class Documento(string? caminho = null)
{
    public string? Caminho { get; set; } = caminho;

    public Caso? Salvo { get; set; }
}

/// <summary>O que o Desfazer guarda: a simulação e o arquivo dela. Assim, abrir outro arquivo também se desfaz.</summary>
public sealed record Estado(Caso Caso, Documento Documento);

/// <summary>O que a pessoa pode perder ao abrir outra coisa.</summary>
public enum Trabalho { Venda, Comparacao, Empresa, Cadastros }

/// <summary>O arquivo aberto: o que mudou nele, desfazer e refazer, os recentes e o que volta depois de uma queda.</summary>
public sealed class ArquivoVM : Observavel
{
    public const string NaoGravou = "Não consegui gravar o arquivo. Veja se ele está aberto em outro programa.";

    /// <summary>Uma simulação tem 1 mil letras. Acima disto, o arquivo é outra coisa.</summary>
    private const long MaiorArquivo = 20_000_000;

    /// <summary>Abaixo disto, a empresa tem poucas centenas de linhas, e ler na linha da janela não se nota.</summary>
    private const long ArquivoPequeno = 100_000;

    private readonly SimuladorVM _venda;
    private readonly EmpresaVM _empresa;
    private readonly CadastrosVM _cadastros;
    private readonly ITabelas _tabelas;
    private readonly Func<DateTimeOffset> _relogio;
    private readonly Historico<Estado> _historico = new();
    private readonly Recuperacao _recuperacao;
    private readonly Caso _inicial;
    private Documento _documento = new();
    private (string Json, EmpresaSalva Empresa, ContasDaEmpresa Contas)? _adiantada;
    private int _pedidos;
    private (Caso? Caso, EmpresaSalva? Empresa, Guardado Dados, CadastroSalvo? Cadastro, ListaGuardada? Lista)? _caida;
    private string _recado = "";

    public ArquivoVM(SimuladorVM venda, EmpresaVM empresa, CadastrosVM cadastros, ITabelas tabelas, PastaDoPrograma pasta, Preferencias preferencias, Func<DateTimeOffset> relogio)
    {
        (_venda, _empresa, _cadastros, _tabelas, _relogio, Preferencias) = (venda, empresa, cadastros, tabelas, relogio, preferencias);
        Recentes = new(pasta, preferencias);
        Colunas = new(pasta, preferencias);
        _recuperacao = new(pasta);
        _inicial = venda.Caso;
        _documento.Salvo = venda.Caso;
        _historico.Guardar(new(venda.Caso, _documento), "", relogio());
        venda.Calculou += Calculou;
        empresa.Calculou += () => Recado = "";
        preferencias.PropertyChanged += (_, _) =>
        {
            if (!preferencias.GuardarRecuperacao)
            {
                _recuperacao.Apagar();
            }
        };
        LerCaida();
    }

    /// <summary>O que fica em recuperacao-N.json: a venda e a empresa, no mesmo texto dos arquivos delas, e de onde vieram. Só a que mudou.</summary>
    private sealed record Guardado(string? Arquivo, DateTimeOffset Quando, string? Venda, string? Empresa = null, string? ArquivoDaEmpresa = null);

    /// <summary>O que fica em cadastro-N.json: a lista de produtos, no texto do arquivo dela.</summary>
    private sealed record ListaGuardada(string? Arquivo, DateTimeOffset Quando, string? Lista);

    public Preferencias Preferencias { get; }

    /// <summary>A janela pergunta se salva o que mudou. Falso quando a pessoa desiste, e tudo continua como está.</summary>
    internal Func<Trabalho, bool> PodeTrocar { get; set; } = _ => true;

    public Recentes Recentes { get; }

    public ColunasLembradas Colunas { get; }

    public string? Caminho => _documento.Caminho;

    /// <summary>"Loja.json", ou vazio quando a venda ainda não tem arquivo.</summary>
    public string Nome => Path.GetFileName(Caminho) ?? "";

    public string TituloDaJanela => Nome.Length > 0 ? $"{Nome} - Simulador da Reforma Tributária" : "Simulador da Reforma Tributária";

    public string DicaDeSalvar => Nome.Length > 0 ? $"Salvar em {Nome} (Ctrl+S)" : "Salvar esta venda (Ctrl+S)";

    /// <summary>O que está na tela é diferente do arquivo.</summary>
    public bool TemMudancas => _venda.Caso != _documento.Salvo;

    public string Situacao => TemMudancas ? "Alterações não salvas" : "";

    /// <summary>O que acabou de acontecer: salvou, copiou ou não abriu. Some na próxima conta.</summary>
    public string Recado { get => _recado; set => Mudar(ref _recado, value); }

    /// <summary>Com um campo errado, desfazer volta à última conta certa.</summary>
    public bool PodeDesfazer
    {
        get
        {
            _venda.EmDia();
            return _venda.Desatualizado || _historico.PodeDesfazer;
        }
    }

    public bool PodeRefazer => _historico.PodeRefazer;

    /// <summary>A oferta de recuperar o que outra janela não chegou a salvar. Vazia quando não há.</summary>
    public string Queda
    {
        get
        {
            if (_caida is not { } c)
            {
                return "";
            }
            static string De(string? arquivo) => arquivo is null ? "" : $" ({Path.GetFileName(arquivo)})";
            List<string> partes = [];
            if (c.Caso is { } caso)
            {
                partes.Add($"a venda de {FormatoBr.Reais(caso.Operacao.ValorDaOperacao)}{De(c.Dados.Arquivo)}");
            }
            if (c.Empresa is { } empresa)
            {
                partes.Add($"a empresa {empresa.Empresa.Nome}{De(c.Dados.ArquivoDaEmpresa)}");
            }
            if (c.Cadastro is { } cadastro)
            {
                var quantos = cadastro.Produtos.Count == 1 ? "1 produto" : $"{cadastro.Produtos.Count} produtos";
                partes.Add($"a lista de {quantos}{De(c.Lista!.Arquivo)}");
            }
            var quando = c.Caso is null && c.Empresa is null ? c.Lista!.Quando : c.Dados.Quando;
            var dia = quando.Date == _relogio().Date ? "" : $" em {FormatoBr.Data(DateOnly.FromDateTime(quando.Date))},";
            var ligadas = partes.Count > 1 ? $"{string.Join(", ", partes[..^1])} e {partes[^1]}" : partes[0];
            return $"O programa fechou antes de salvar {ligadas},{dia} às {quando:HH'h'mm}.";
        }
    }

    /// <summary>A venda da tela é outra: um arquivo aberto, uma nova ou a recuperada.</summary>
    public event Action? Trocou;

    /// <summary>O arquivo era de uma empresa, que já está aberta.</summary>
    public event Action? AbriuEmpresa;

    /// <summary>São arquivos do SPED: quem lê é a página Importar.</summary>
    public event Action<IReadOnlyList<string>>? AchouSped;

    /// <summary>É um XML: quem lê é a página Nota fiscal, que diz se é uma NF-e.</summary>
    public event Action<string>? AchouNota;

    /// <summary>É uma planilha: a janela sabe que lista a recebe.</summary>
    public event Action<string>? AchouPlanilha;

    /// <summary>O arquivo era de uma lista de produtos, que já está em Cadastros.</summary>
    public event Action? AbriuCadastro;

    /// <summary>O arquivo tinha duas vendas. A primeira já é a da tela, e esta é a outra.</summary>
    public event Action<Caso, string>? AbriuComparacao;

    public bool Abrir(string caminho)
    {
        var nome = Path.GetFileName(caminho);
        if (EhPlanilha(caminho))
        {
            AchouPlanilha?.Invoke(caminho);
            return false;
        }
        if (EhXml(caminho))
        {
            // Não entra nos recentes, como o SPED: o programa não guarda nada da nota, nem onde ela está.
            AchouNota?.Invoke(caminho);
            return true;
        }
        string json;
        try
        {
            caminho = Path.GetFullPath(caminho);
            if (EhSped(caminho))
            {
                // Não entra nos recentes: o programa não guarda nada do SPED, nem onde ele está.
                AchouSped?.Invoke([caminho]);
                return true;
            }
            if (new FileInfo(caminho).Length > MaiorArquivo)
            {
                Recado = ArquivoDeCaso.NaoAbriu;
                return false;
            }
            json = File.ReadAllText(caminho);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            Recado = $"{nome} não está mais nesta pasta.";
            return false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Recado = ArquivoDeCaso.NaoAbriu;
            return false;
        }
        if (!Carregar(json, caminho))
        {
            return false;
        }
        Lembrar(caminho);
        return true;
    }

    /// <summary>Abrir, com a leitura e a conta de uma empresa fora da linha da janela. Vale o último arquivo pedido.</summary>
    public async Task AbrirSemTravar(string caminho)
    {
        var pedido = ++_pedidos;
        if (Grande(caminho))
        {
            Recado = $"Abrindo {Path.GetFileName(caminho)}…";
            var lida = await Task.Run(() => LerAdiantado(caminho));
            if (pedido != _pedidos)
            {
                return;
            }
            (Recado, _adiantada) = ("", lida);
        }
        Abrir(caminho);
        _adiantada = null;
    }

    /// <summary>Como <see cref="Abrir(ArquivoRecente)"/>, sem travar a janela.</summary>
    public async Task AbrirSemTravar(ArquivoRecente recente)
    {
        if (recente.Sumiu)
        {
            Recentes.Tirar(recente.Caminho);
        }
        else
        {
            await AbrirSemTravar(recente.Caminho);
        }
    }

    // Só o que é de empresa: a venda e a comparação são pequenas.
    private static bool Grande(string caminho)
    {
        var arquivo = new FileInfo(caminho);
        return caminho.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && arquivo.Exists && arquivo.Length is > ArquivoPequeno and <= MaiorArquivo;
    }

    // O que não der para ler, quem diz é o Abrir.
    private (string, EmpresaSalva, ContasDaEmpresa)? LerAdiantado(string caminho)
    {
        try
        {
            var json = File.ReadAllText(caminho);
            if (ArquivoDaEmpresa.Ler(json, _tabelas) is not { } empresa)
            {
                return null;
            }
            var contas = new ContasDaEmpresa(empresa.Empresa, empresa.Hipoteses, _tabelas);
            contas.Adiantar();
            return (json, empresa, contas);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>O que ainda existe abre. O que sumiu sai da lista.</summary>
    public void Abrir(ArquivoRecente recente)
    {
        if (recente.Sumiu)
        {
            Recentes.Tirar(recente.Caminho);
        }
        else
        {
            Abrir(recente.Caminho);
        }
    }

    public void Abrir(Exemplo exemplo)
    {
        if (Carregar(exemplo.Ler()))
        {
            Recado = $"Exemplo aberto: {exemplo.Nome}.";
        }
    }

    /// <summary>O que a pessoa soltou na janela. Do SPED e as notas, todos. Entre vários outros, o que tem nome de simulação.</summary>
    public void Soltar(IReadOnlyList<string> caminhos)
    {
        var arquivos = caminhos.Where(File.Exists).ToList();
        // Uma pasta, ou várias notas: o mês é somado em Importar. Uma nota só abre na página dela.
        if (caminhos.Any(PastaComNotas) || (arquivos.Count(EhXml) > 1 && !arquivos.Exists(a => a.EndsWith(".json", StringComparison.OrdinalIgnoreCase))))
        {
            AchouSped?.Invoke(caminhos);
            return;
        }
        var simulacao = arquivos.Find(a => a.EndsWith(".json", StringComparison.OrdinalIgnoreCase));
        if (simulacao is null && arquivos.Count > 1 && arquivos.Exists(PareceSped))
        {
            // Os que não servem vão junto: Importar diz o motivo de cada um.
            AchouSped?.Invoke(arquivos);
            return;
        }
        if ((simulacao ?? arquivos.FirstOrDefault()) is not { } escolhido)
        {
            Recado = ArquivoDeCaso.NaoAbriu;
        }
        else if (Abrir(escolhido) && caminhos.Count > 1)
        {
            Recado = $"Abri só {Path.GetFileName(escolhido)}: cabe {(EhXml(escolhido) ? "uma nota" : "uma simulação")} por vez.";
        }
    }

    /// <summary>Falso quando o texto não é uma simulação que o programa entenda, ou a pessoa desistiu: a da tela continua.</summary>
    public bool Carregar(string json, string? caminho = null)
    {
        var adiantada = _adiantada is { } lida && lida.Json == json ? lida : ((string Json, EmpresaSalva Empresa, ContasDaEmpresa Contas)?)null;
        if ((adiantada?.Empresa ?? ArquivoDaEmpresa.Ler(json, _tabelas)) is { } empresa)
        {
            _empresa.EmDia();
            if (!PodeTrocar(Trabalho.Empresa))
            {
                return false;
            }
            _empresa.Abrir(empresa, caminho, adiantada?.Contas);
            AbriuEmpresa?.Invoke();
            return true;
        }
        if (_cadastros.Ler(json) is { } cadastro)
        {
            if (!PodeTrocar(Trabalho.Cadastros))
            {
                return false;
            }
            _cadastros.Abrir(cadastro, caminho);
            AbriuCadastro?.Invoke();
            if (_cadastros.Recado.Length > 0)
            {
                Recado = _cadastros.Recado;
            }
            return true;
        }
        var comparacao = caminho is null ? null : ArquivoDeCaso.LerComparacao(json, _tabelas);
        if ((comparacao?.A ?? ArquivoDeCaso.Ler(json, _tabelas)) is not { } caso)
        {
            Recado = ArquivoDeCaso.PorQueNao(json);
            return false;
        }
        _venda.EmDia();
        if (!PodeTrocar(Trabalho.Venda) || (comparacao is not null && !PodeTrocar(Trabalho.Comparacao)))
        {
            return false;
        }
        // Outra venda pode ser de outro cliente. Quem assina continua o mesmo.
        _venda.Relatorio.Cliente = "";
        // O arquivo é da comparação, e não da venda A: salvar a venda não pode escrever por cima dele.
        Usar(caso, new(comparacao is null ? caminho : null));
        _documento.Salvo = _venda.Caso;
        AvisarTudo();
        Trocou?.Invoke();
        if (comparacao is { } c)
        {
            AbriuComparacao?.Invoke(c.B, caminho!);
        }
        return true;
    }

    public void Nova()
    {
        _venda.EmDia();
        if (!PodeTrocar(Trabalho.Venda))
        {
            return;
        }
        _venda.Relatorio.Cliente = "";
        if (Caminho is not null || _venda.Caso != _inicial || _venda.Desatualizado)
        {
            Usar(_inicial, new() { Salvo = _inicial });
        }
        Trocou?.Invoke();
    }

    /// <summary>Grava no arquivo aberto, ou neste, que passa a ser o aberto.</summary>
    public bool Salvar(string? caminho = null)
    {
        caminho ??= Caminho ?? throw new InvalidOperationException("Sem arquivo aberto, é preciso dizer onde salvar.");
        _venda.EmDia();
        try
        {
            Arquivos.Gravar(caminho, _venda.ParaSalvar());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Recado = NaoGravou;
            return false;
        }
        (_documento.Caminho, _documento.Salvo) = (caminho, _venda.Caso);
        // A empresa pode continuar por salvar.
        Proteger();
        Lembrar(caminho);
        AvisarTudo();
        Recado = _venda.Desatualizado ? $"Salvo em {Nome}, sem o campo com erro." : $"Salvo em {Nome}.";
        return true;
    }

    /// <summary>Grava as duas vendas em um arquivo só. A venda aberta continua com o dela.</summary>
    public bool Salvar(CompararVM comparacao, string? caminho = null)
    {
        caminho ??= comparacao.Caminho ?? throw new InvalidOperationException("Sem arquivo aberto, é preciso dizer onde salvar.");
        comparacao.EmDia();
        try
        {
            Arquivos.Gravar(caminho, comparacao.ParaSalvar());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Recado = NaoGravou;
            return false;
        }
        comparacao.Salvou(caminho);
        Lembrar(caminho);
        Recado = $"Salvo em {Path.GetFileName(caminho)}{(comparacao.Desatualizado ? ", sem o campo com erro" : "")}.";
        return true;
    }

    /// <summary>Grava a empresa no arquivo dela, ou neste.</summary>
    public bool Salvar(EmpresaVM empresa, string? caminho = null)
    {
        caminho ??= empresa.Caminho ?? throw new InvalidOperationException("Sem arquivo aberto, é preciso dizer onde salvar.");
        try
        {
            Arquivos.Gravar(caminho, empresa.ParaSalvar());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Recado = NaoGravou;
            return false;
        }
        empresa.Salvou(caminho);
        Proteger();
        Lembrar(caminho);
        Recado = $"Salvo em {Path.GetFileName(caminho)}{(empresa.EmDia() ? "" : ", sem o campo com erro")}.";
        return true;
    }

    /// <summary>Grava a lista de produtos no arquivo dela, ou neste.</summary>
    public bool Salvar(CadastrosVM cadastros, string? caminho = null)
    {
        caminho ??= cadastros.Caminho ?? throw new InvalidOperationException("Sem arquivo aberto, é preciso dizer onde salvar.");
        try
        {
            Arquivos.Gravar(caminho, cadastros.ParaSalvar());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Recado = NaoGravou;
            return false;
        }
        cadastros.Salvou(caminho);
        Proteger();
        Lembrar(caminho);
        Recado = $"Salvo em {Path.GetFileName(caminho)}.";
        return true;
    }

    public void Desfazer()
    {
        _venda.EmDia();
        Restaurar(_venda.Desatualizado ? _historico.Atual : _historico.Desfazer());
    }

    public void Refazer()
    {
        _venda.EmDia();
        Restaurar(_historico.Refazer());
    }

    /// <summary>Guarda o que não foi salvo, para o caso de o programa cair. A janela chama pouco depois da última mudança.</summary>
    public void Proteger()
    {
        _venda.EmDia();
        _empresa.EmDia();
        var guardar = Preferencias.GuardarRecuperacao;
        _recuperacao.Guardar(guardar && (TemMudancas || _empresa.TemMudancas)
            ? Json.Escrever(new Guardado(Caminho, _relogio(), TemMudancas ? _venda.ParaSalvar() : null,
                _empresa.TemMudancas ? _empresa.ParaSalvar() : null, _empresa.TemMudancas ? _empresa.Caminho : null))
            : null);
        _recuperacao.GuardarCadastro(guardar && _cadastros.TemMudancas
            ? Json.Escrever(new ListaGuardada(_cadastros.Caminho, _relogio(), _cadastros.ParaSalvar()))
            : null);
    }

    public void Recuperar()
    {
        if (_caida is { } c)
        {
            _venda.EmDia();
            _empresa.EmDia();
            if ((c.Caso is not null && !PodeTrocar(Trabalho.Venda)) || (c.Empresa is not null && !PodeTrocar(Trabalho.Empresa))
                || (c.Cadastro is not null && !PodeTrocar(Trabalho.Cadastros)))
            {
                return;
            }
            if (c.Caso is { } caso)
            {
                Usar(caso, new(c.Dados.Arquivo));
            }
            if (c.Empresa is { } empresa)
            {
                _empresa.Recuperar(empresa, c.Dados.ArquivoDaEmpresa);
            }
            if (c.Cadastro is { } cadastro)
            {
                _cadastros.Recuperar(cadastro, c.Lista!.Arquivo);
            }
            // Primeiro guarda como desta janela, só depois esquece a que caiu.
            Proteger();
            Descartar();
            (c.Caso is not null ? Trocou : c.Empresa is not null ? AbriuEmpresa : AbriuCadastro)?.Invoke();
        }
    }

    public void Descartar()
    {
        _recuperacao.EsquecerCaida();
        LerCaida();
        Avisar(nameof(Queda));
    }

    /// <summary>Esquece as preferências, os recentes e o que estava guardado para recuperar.</summary>
    public void ApagarTudo()
    {
        while (_caida is not null)
        {
            Descartar();
        }
        _recuperacao.Apagar();
        Recentes.Apagar();
        Colunas.Apagar();
        Preferencias.Apagar();
    }

    /// <summary>A janela fechou por vontade da pessoa: não há o que recuperar.</summary>
    public void Fechar()
    {
        _recuperacao.Apagar();
        _recuperacao.Dispose();
    }

    /// <summary>O programa acaba sem se despedir. O que estava guardado fica.</summary>
    public void Cair() => _recuperacao.Dispose();

    private static bool EhPlanilha(string caminho) => Path.GetExtension(caminho).ToLowerInvariant() is ".xlsx" or ".xlsm" or ".xls" or ".ods" or ".csv";

    private static bool EhXml(string caminho) => Path.GetExtension(caminho).Equals(".xml", StringComparison.OrdinalIgnoreCase);

    // Todo SPED começa assim. Pode ter gigabytes: basta ler o começo.
    private static bool PastaComNotas(string caminho)
    {
        if (!Directory.Exists(caminho))
        {
            return false;
        }
        try
        {
            return PastaDeNotas.Arquivos(caminho).Count > 0;
        }
        catch (ErroDaNota e)
        {
            // Com arquivos demais, Importar é quem diz o que fazer.
            return e.Message == PastaDeNotas.Demais;
        }
    }

    private static bool PareceSped(string caminho)
    {
        try
        {
            return EhSped(caminho);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool EhSped(string caminho)
    {
        using var leitor = new StreamReader(caminho);
        Span<char> comeco = stackalloc char[6];
        return leitor.ReadBlock(comeco) == comeco.Length && comeco.SequenceEqual("|0000|");
    }

    private void Usar(Caso caso, Documento documento)
    {
        _documento = documento;
        _venda.Carregar(caso);
    }

    private void Restaurar(Estado? estado)
    {
        if (estado is not null)
        {
            Usar(estado.Caso, estado.Documento);
        }
    }

    private void Calculou(string campo)
    {
        Recado = "";
        // Com um campo errado, a venda continua a última que deu certo: nada de novo para guardar.
        _historico.Guardar(new(_venda.Caso, _documento), campo, _relogio());
        AvisarTudo();
    }

    private void Lembrar(string caminho)
    {
        Recentes.Lembrar(caminho);
        Preferencias.UltimaPasta = Path.GetDirectoryName(caminho);
    }

    // O que não dá para ler não vira pergunta.
    private void LerCaida()
    {
        _caida = null;
        while (_caida is null && _recuperacao.TemCaida)
        {
            var dados = Json.Ler<Guardado>(_recuperacao.Caida);
            var caso = dados?.Venda is { } venda ? ArquivoDeCaso.Ler(venda, _tabelas) : null;
            var empresa = dados?.Empresa is { } texto ? ArquivoDaEmpresa.Ler(texto, _tabelas) : null;
            var lista = Json.Ler<ListaGuardada>(_recuperacao.CadastroDaCaida);
            var cadastro = lista?.Lista is { } produtos ? _cadastros.Ler(produtos) : null;
            if (caso is not null || empresa is not null || cadastro is not null)
            {
                _caida = (caso, empresa, dados ?? new(null, default, null), cadastro, lista);
            }
            else
            {
                _recuperacao.EsquecerCaida();
            }
        }
    }

    private void AvisarTudo()
    {
        foreach (var nome in (string[])[nameof(Caminho), nameof(Nome), nameof(TituloDaJanela), nameof(DicaDeSalvar), nameof(TemMudancas), nameof(Situacao), nameof(PodeDesfazer), nameof(PodeRefazer)])
        {
            Avisar(nome);
        }
    }
}
