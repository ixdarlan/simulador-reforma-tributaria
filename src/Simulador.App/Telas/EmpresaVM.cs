using System.IO;
using System.Runtime.CompilerServices;
using Simulador.App.Base;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>O arquivo da empresa aberta e como ela estava quando foi gravada.</summary>
public sealed class DocumentoDaEmpresa(string? caminho = null)
{
    public string? Caminho { get; set; } = caminho;

    public EmpresaSalva? Salvo { get; set; }

    /// <summary>Quantas linhas da importação ficaram sem resposta. Não vai para o arquivo.</summary>
    public int Faltam { get; init; }
}

/// <summary>O que o Desfazer guarda. Sem empresa aberta, a parte dela é nula.</summary>
public sealed record EstadoDaEmpresa(EmpresaSalva? Empresa, DocumentoDaEmpresa Documento);

/// <summary>A empresa aberta: os dados dela, as hipóteses, o arquivo e o desfazer. As páginas das áreas mostram a mesma.</summary>
public sealed class EmpresaVM : Observavel
{
    private const decimal MaiorValor = 999_999_999_999m;
    private readonly TabelasEmbutidas _tabelas;
    private readonly Func<DateTimeOffset> _relogio;
    private readonly Historico<EstadoDaEmpresa> _historico = new();
    private readonly Dictionary<string, string> _textos = [];
    private Dictionary<string, string> _erros = [];
    private DocumentoDaEmpresa _documento = new();
    private RegimeVendedor _regime;
    private AnexoSimples _anexo;
    private string _uf = "SP", _campo = "";
    private bool _porFora, _mexeu, _certa = true, _usando;

    public EmpresaVM(TabelasEmbutidas tabelas, Func<DateTimeOffset> relogio)
    {
        (_tabelas, _relogio) = (tabelas, relogio);
        Vendas = new(this, tabelas, vendas: true);
        Compras = new(this, tabelas, vendas: false);
        Hipoteses.Mudou += campo =>
        {
            if (!_usando)
            {
                _campo = campo;
                Mudou?.Invoke();
            }
        };
        _historico.Guardar(new(null, _documento), "", relogio());
    }

    /// <summary>Alguma coisa mudou: hora de refazer a conta.</summary>
    public event Action? Mudou;

    /// <summary>A conta foi refeita, ou a empresa é outra.</summary>
    public event Action? Calculou;

    /// <summary>Uma empresa não segue as hipóteses da venda avulsa: cada arquivo guarda as suas.</summary>
    public HipotesesVM Hipoteses { get; } = new();

    public GruposVM Vendas { get; }

    public GruposVM Compras { get; }

    /// <summary>A última que deu certo. Nula quando não há empresa aberta.</summary>
    public DadosDaEmpresa? Dados { get; private set; }

    public ContasDaEmpresa? Contas { get; private set; }

    public bool Aberta => Dados is not null;

    public string? Caminho => _documento.Caminho;

    /// <summary>O que veio de arquivo e ainda espera a pessoa.</summary>
    public string Pendencia => _documento.Faltam switch { 0 => "", 1 => "1 item da importação espera você.", var n => $"{n} itens da importação esperam você." };

    public bool TemPendencia => _documento.Faltam > 0;

    public string NomeDoArquivo => Path.GetFileName(Caminho) ?? "";

    public bool TemMudancas => Dados is not null && ParaGuardar() != _documento.Salvo;

    /// <summary>Com um campo errado, desfazer volta à última conta certa.</summary>
    public bool PodeDesfazer
    {
        get
        {
            EmDia();
            return !_certa || _historico.PodeDesfazer;
        }
    }

    public bool PodeRefazer => _historico.PodeRefazer;

    public IReadOnlyList<string> Estados => _tabelas.Estados;

    public string Nome { get => Texto(); set => Digitar(value); }

    public string Receita12Meses { get => Texto(); set => Digitar(value); }

    public string Repasse { get => Texto(); set => Digitar(value); }

    public string Estoque { get => Texto(); set => Digitar(value); }

    public string DiasParaReceber { get => Texto(); set => Digitar(value); }

    public string OutrasDespesas { get => Texto(); set => Digitar(value); }

    public RegimeVendedor Regime { get => _regime; set => Escolher(ref _regime, value); }

    public AnexoSimples Anexo { get => _anexo; set => Escolher(ref _anexo, value); }

    public string Uf
    {
        get => _uf;
        set
        {
            // A lista de estados, ao sair da tela, devolve nulo.
            if (value is not null)
            {
                Escolher(ref _uf, value);
            }
        }
    }

    public bool PorForaDoDas { get => _porFora; set => Escolher(ref _porFora, value); }

    public bool NoSimples => Regime == RegimeVendedor.SimplesNacional;

    public ErrosDoFormulario Erros => new(_erros);

    /// <summary>Os nomes que estão na tela.</summary>
    internal IReadOnlyList<string> CamposErrados => [.. _erros.Keys.Select(c => NomesDosCampos[c]), .. Vendas.CamposErrados, .. Compras.CamposErrados];

    private static readonly IReadOnlyDictionary<string, string> NomesDosCampos = new Dictionary<string, string>
    {
        [nameof(Nome)] = "Nome",
        [nameof(Receita12Meses)] = "Receita em 12 meses",
        [nameof(Repasse)] = "Fornecedores repassam",
        [nameof(Estoque)] = "Estoque",
        [nameof(DiasParaReceber)] = "Clientes pagam em",
        [nameof(OutrasDespesas)] = "Outras despesas",
    };

    /// <summary>Uma empresa vazia, para preencher.</summary>
    public void Nova()
    {
        EmDia();
        Usar(new(new() { Nome = "Minha empresa", Regime = RegimeVendedor.LucroPresumido, Uf = "SP" }, new()), new());
        _documento.Salvo = ParaGuardar();
        Terminou("");
    }

    public void Abrir(EmpresaSalva empresa, string? caminho)
    {
        EmDia();
        Usar(empresa, new(caminho));
        _documento.Salvo = ParaGuardar();
        Terminou("");
    }

    /// <summary>A que outra janela não chegou a salvar. Continua por salvar.</summary>
    public void Recuperar(EmpresaSalva empresa, string? caminho)
    {
        EmDia();
        Usar(empresa, new(caminho));
        Terminou("");
    }

    /// <summary>Abre a empresa que veio do SPED. Atualizar troca só o que é de arquivo: o que a pessoa digitou fica.</summary>
    internal void Importar(DadosDaEmpresa nova, bool atualizar, int faltam)
    {
        EmDia();
        var salvo = _documento.Salvo;
        if (atualizar && Dados is { } antes)
        {
            var ficam = antes.Grupos.Where(g => g.Origem == OrigemDoDado.Informado).ToList();
            nova = nova with
            {
                Nome = antes.Nome,
                PorForaDoDas = antes.PorForaDoDas,
                RepasseDosFornecedores = antes.RepasseDosFornecedores,
                Grupos = [.. nova.Grupos.Where(g => !ficam.Exists(f => EhOMesmoDado(f, g))), .. ficam],
            };
            Usar(new(nova, Hipoteses.Atual), new(Caminho) { Salvo = salvo, Faltam = faltam });
        }
        else
        {
            Usar(new(nova, new()), new() { Faltam = faltam });
        }
        Terminou("");
    }

    // A importação divide um mesmo dado em partes: "ecd:d:3.3.03" e "ecd:d:3.3.03:pf". Quem mexeu em uma fica com o dado inteiro.
    private static string Familia(string id) => !EhDeArquivo(id) ? id
        : id.StartsWith("ecd:c:", StringComparison.Ordinal) ? "ecd:c"
        : id.EndsWith(":pf", StringComparison.Ordinal) ? id[..^3] : id.EndsWith(":e", StringComparison.Ordinal) || id.EndsWith(":s", StringComparison.Ordinal) ? id[..^2] : id;

    private static bool EhDeArquivo(string id) => id.StartsWith("ecd:", StringComparison.Ordinal) || id.StartsWith("efd:", StringComparison.Ordinal);

    // Na ECD é um total, e na EFD, o mesmo valor por produto. Quem corrigiu um deles não recebe o outro por cima, ou contaria duas vezes.
    private static bool EhOMesmoDado(Grupo dela, Grupo novo)
    {
        if (Familia(dela.Id) == Familia(novo.Id))
        {
            return true;
        }
        if (!EhDeArquivo(dela.Id) || !EhDeArquivo(novo.Id) || dela.Area != novo.Area || dela.Id[..3] == novo.Id[..3])
        {
            return false;
        }
        return dela.Area == Area.Compras || (dela.Operacao.Tipo == novo.Operacao.Tipo && (dela.Area == Area.Vendas || dela.Operacao.Produto == novo.Operacao.Produto));
    }

    public string ParaSalvar()
    {
        EmDia();
        return ArquivoDaEmpresa.Escrever(ParaGuardar()!);
    }

    public void Salvou(string caminho)
    {
        (_documento.Caminho, _documento.Salvo) = (caminho, ParaGuardar());
        Avisar();
    }

    public void Desfazer()
    {
        EmDia();
        Restaurar(_certa ? _historico.Desfazer() : _historico.Atual);
    }

    public void Refazer()
    {
        EmDia();
        Restaurar(_historico.Refazer());
    }

    /// <summary>Refaz a conta se alguma coisa mudou. Falso com campo errado: a anterior continua.</summary>
    public bool EmDia()
    {
        if (Dados is null)
        {
            return true;
        }
        if (_mexeu)
        {
            _mexeu = false;
            var nova = Montar();
            _certa = nova is not null;
            if (nova is not null)
            {
                Dados = nova;
            }
            Avisar(nameof(Erros));
        }
        if (!_certa || Hipoteses.Erro.Length > 0)
        {
            return false;
        }
        if (!ReferenceEquals(Contas?.Empresa, Dados) || Contas.Hipoteses != Hipoteses.Atual)
        {
            Terminou(_campo);
        }
        return true;
    }

    internal void Mexer(string campo)
    {
        if (!_usando)
        {
            (_mexeu, _campo) = (true, campo);
            Mudou?.Invoke();
        }
    }

    internal HashSet<string> TodosOsIds() => [.. (Dados?.Grupos ?? []).Concat(Vendas.Itens.Select(i => i.Grupo)).Concat(Compras.Itens.Select(i => i.Grupo)).Select(g => g.Id)];

    private EmpresaSalva? ParaGuardar() => Dados is null ? null : new(Dados, Hipoteses.Atual);

    private DadosDaEmpresa? Montar()
    {
        _erros = [];
        decimal Ler(string campo, decimal maximo, string passou)
        {
            var texto = _textos[campo].Trim();
            var valor = texto.Length == 0 ? 0 : FormatoBr.Ler(texto);
            if (valor is null)
            {
                _erros[campo] = FormularioVM.NaoEntendi;
            }
            else if (valor is < 0 || valor > maximo)
            {
                _erros[campo] = valor < 0 ? "Use valores positivos." : passou;
            }
            return valor ?? 0;
        }
        const string grande = "Esse valor é grande demais.";
        var nome = Nome.Trim();
        if (nome.Length == 0)
        {
            _erros[nameof(Nome)] = "Dê um nome à empresa.";
        }
        var receita = NoSimples ? Ler(nameof(Receita12Meses), Validador.LimiteDoSimples, "O Simples vai até R$ 4.800.000,00 em 12 meses.") : 0;
        var repasse = Ler(nameof(Repasse), 100, "Vai de 0% a 100%.");
        var estoque = Ler(nameof(Estoque), MaiorValor, grande);
        var dias = Ler(nameof(DiasParaReceber), 3650, "O prazo vai até 3.650 dias.");
        if (dias != decimal.Truncate(dias))
        {
            _erros[nameof(DiasParaReceber)] = "Use dias inteiros.";
        }
        var outras = Ler(nameof(OutrasDespesas), MaiorValor, grande);
        var (vendas, compras) = (Vendas.Guardar(Hipoteses.Atual), Compras.Guardar(Hipoteses.Atual));
        if (_erros.Count > 0 || !vendas || !compras)
        {
            return null;
        }

        var antes = Dados!;
        var nova = (antes with
        {
            Nome = nome,
            Regime = Regime,
            Simples = NoSimples ? new(Anexo, receita, antes.Simples?.ReceitaDoMes ?? 0) : null,
            PorForaDoDas = NoSimples && PorForaDoDas,
            RepasseDosFornecedores = repasse,
            Estoque = estoque,
            DiasParaReceber = (int)dias,
            OutrasDespesas = outras,
            // Os bens não estão nestas páginas, e continuam.
            Grupos = [.. Vendas.Itens.Select(i => i.Grupo), .. Compras.Itens.Select(i => i.Grupo), .. antes.Grupos.Where(g => g.Area == Area.Bens)],
        }).ComEstado(Uf, _tabelas);
        if ((nova.Uf, nova.Regime, nova.Simples, nova.PorForaDoDas) != (antes.Uf, antes.Regime, antes.Simples, antes.PorForaDoDas))
        {
            Dados = nova;
            var daEmpresa = nova.Grupos.ToDictionary(g => g.Id);
            foreach (var item in Vendas.Itens.Concat(Compras.Itens))
            {
                item.Grupo = daEmpresa[item.Grupo.Id];
            }
            Vendas.Recarregar();
            Compras.Recarregar();
        }
        return nova;
    }

    private void Usar(EmpresaSalva? salva, DocumentoDaEmpresa documento)
    {
        _usando = true;
        (_documento, _mexeu, _certa, _erros, Dados, Contas) = (documento, false, true, [], salva?.Empresa, null);
        if (salva is not null)
        {
            var e = salva.Empresa;
            Hipoteses.Atual = salva.Hipoteses;
            (_regime, _uf, _porFora, _anexo) = (e.Regime, e.Uf, e.PorForaDoDas, e.Simples?.Anexo ?? AnexoSimples.I);
            _textos[nameof(Nome)] = e.Nome;
            _textos[nameof(Receita12Meses)] = FormatoBr.Numero(e.Simples?.Receita12Meses ?? 600_000);
            _textos[nameof(Repasse)] = FormatoBr.Aliquota(e.RepasseDosFornecedores);
            _textos[nameof(Estoque)] = e.Estoque == 0 ? "" : FormatoBr.Numero(e.Estoque);
            _textos[nameof(DiasParaReceber)] = e.DiasParaReceber == 0 ? "" : $"{e.DiasParaReceber}";
            _textos[nameof(OutrasDespesas)] = e.OutrasDespesas == 0 ? "" : FormatoBr.Numero(e.OutrasDespesas);
        }
        Vendas.Usar(salva?.Empresa.Grupos.Where(g => g.Area == Area.Vendas) ?? []);
        Compras.Usar(salva?.Empresa.Grupos.Where(g => g.Area is Area.Compras or Area.Despesas) ?? []);
        _usando = false;
    }

    private void Restaurar(EstadoDaEmpresa? estado)
    {
        if (estado is not null)
        {
            Usar(estado.Empresa, estado.Documento);
            Terminou("");
        }
    }

    private void Terminou(string campo)
    {
        Contas = Dados is null ? null : new(Dados, Hipoteses.Atual, _tabelas);
        _historico.Guardar(new(ParaGuardar(), _documento), campo, _relogio());
        Avisar();
        Calculou?.Invoke();
    }

    private string Texto([CallerMemberName] string campo = "") => _textos.GetValueOrDefault(campo, "");

    private void Digitar(string valor, [CallerMemberName] string campo = "")
    {
        if (valor != Texto(campo))
        {
            _textos[campo] = valor;
            Avisar(campo);
            Mexer(campo);
        }
    }

    private void Escolher<T>(ref T campo, T valor)
    {
        if (!EqualityComparer<T>.Default.Equals(campo, valor))
        {
            campo = valor;
            Mexer("");
            Avisar();
        }
    }
}
