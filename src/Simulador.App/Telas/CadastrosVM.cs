using System.Text;
using Simulador.App.Base;
using Simulador.Empresa;
using Simulador.Empresa.Planilha;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>Um produto da lista, com o que ele pode ser. O objeto continua o mesmo depois da escolha: o foco fica onde está.</summary>
public sealed class LinhaDoCadastro(ProdutoClassificado produto, string conformeOUso, Action mudou) : Observavel
{
    public ProdutoClassificado Produto { get; private set; } = produto;

    public string Nome => Produto.Nome;

    public string Codigo => Produto.Codigo;

    public IReadOnlyList<Opcao<string>> Opcoes { get; } = [.. produto.Opcoes.Select(o => new Opcao<string>(Chave(o), o.Nome, $"{o.Classificacao.Codigo}, {ClassificacaoEmLote.Regra(o)}"))];

    public bool TemOpcoes => Opcoes.Count > 1;

    /// <summary>Por que o NCM sozinho não basta, e por onde escolher. Continua depois da escolha, para ela poder ser conferida.</summary>
    public string Criterio => TemOpcoes ? $"Este NCM tem {Opcoes.Count} regras. Escolha pelo que o produto é, comparando com a descrição de cada uma." : "";

    public string? Escolhida
    {
        get => Produto.Escolhido is { } e ? Chave(e) : null;
        set
        {
            // A lista que sai da tela avisa que ficou sem nada: isso não é uma escolha.
            if (value is not null && value != Escolhida)
            {
                Produto = Produto with { Escolhido = Produto.Opcoes.First(o => Chave(o) == value) };
                Avisar();
                mudou();
            }
        }
    }

    public string Classificacao => Produto.Escolhido?.Classificacao.Codigo ?? "";

    /// <summary>O código com o espaço que o separa da regra. Sem código, sem espaço.</summary>
    public string CodigoDaRegra => Classificacao.Length > 0 ? Classificacao + " " : "";

    public string Regra => Produto.Escolhido is { } e ? ClassificacaoEmLote.Regra(e) : ClassificacaoEmLote.NomeDaSituacao(Produto);

    public string Lei => Produto.Escolhido?.Classificacao.Fontes[0].Norma ?? "";

    /// <summary>O nome da regra na tabela oficial, menos o da geral, que não diz nada a mais; e a outra que o uso pode dar.</summary>
    public string Detalhe => string.Join(" ", new[] { Produto.Escolhido?.Classificacao is { Codigo: not ClassificacaoEmLote.RegraGeral, Descricao: { } d } ? d.TrimEnd('.') + "." : "", conformeOUso }.Where(t => t.Length > 0));

    public bool TemDetalhe => Detalhe.Length > 0;

    public string Leitura => string.Join(", ", new[] { Nome, Codigo, Classificacao, Regra, Lei, Criterio }.Where(t => t.Length > 0));

    public override string ToString() => Leitura;

    private static string Chave(ProdutoEncontrado p) => $"{p.Classificacao.Codigo}/{p.Seletivo?.Id}";
}

public enum LinhasDoCadastro { Todos, PedemEscolha, SemNcm }

/// <summary>A lista de produtos da empresa com o cClassTrib de cada um. Fica só enquanto o programa está aberto.</summary>
public sealed class CadastrosVM : Observavel
{
    internal const int Maximo = 5_000;
    private readonly TabelasEmbutidas _tabelas;
    private readonly EmpresaVM _empresa;
    private IReadOnlyList<LinhaDoCadastro> _todas = [];
    private LinhasDoCadastro _mostra;

    internal CadastrosVM(TabelasEmbutidas tabelas, EmpresaVM empresa)
    {
        (_tabelas, _empresa) = (tabelas, empresa);
        empresa.Calculou += () => Avisar(nameof(TemDaEmpresa));
    }

    public IReadOnlyList<LinhaDoCadastro> Linhas { get; private set; } = [];

    public bool TemLista => _todas.Count > 0;

    public bool SemLista => !TemLista;

    /// <summary>A empresa aberta tem produtos à venda.</summary>
    public bool TemDaEmpresa => _empresa.Dados?.Grupos.Any(g => g.Area == Area.Vendas) == true;

    public string Resposta => TemLista ? ClassificacaoEmLote.Resumo([.. _todas.Select(l => l.Produto)]) : "Cole aqui a sua lista de produtos.";

    public string Complemento => TemLista ? ClassificacaoEmLote.Aviso : "Do nome e do NCM sai o cClassTrib, o código que a nota fiscal pede, com o desconto e o artigo da lei.";

    public string Recado { get; private set; } = "";

    public string QuantosPedem => _todas.Count(l => l.Produto.Situacao == SituacaoDoCadastro.PedeEscolha).ToString("0", null);

    public string QuantosSemNcm => _todas.Count(SemNcmCerto).ToString("0", null);

    public bool Todos { get => _mostra == LinhasDoCadastro.Todos; set => Mostrar(value, LinhasDoCadastro.Todos); }

    public bool PedemEscolha { get => _mostra == LinhasDoCadastro.PedemEscolha; set => Mostrar(value, LinhasDoCadastro.PedemEscolha); }

    public bool SemNcm { get => _mostra == LinhasDoCadastro.SemNcm; set => Mostrar(value, LinhasDoCadastro.SemNcm); }

    public bool NadaAqui => TemLista && Linhas.Count == 0;

    public void Colar(string texto)
    {
        var itens = Colagem.LerCadastro(texto);
        if (itens.Count == 0)
        {
            // A lista que já está na tela continua.
            Recado = "Copie as linhas no Excel antes: o nome e o NCM de cada produto.";
            Avisar(nameof(Recado));
            return;
        }
        Usar(itens);
    }

    /// <summary>O que a janela da planilha precisa saber desta lista.</summary>
    public ListaDaPlanilha DaPlanilha() => new(OndeColar.Cadastros, "Produtos da planilha", "produto", "produtos", _todas.Count, (linhas, trocar) =>
    {
        Usar([.. linhas.Select(l => new ItemDoCadastro(l.Nome, l.Codigo))], trocar ? [] : _todas);
        return Recado;
    })
    {
        Colar = texto =>
        {
            Colar(texto);
            // O problema aparece na própria página, embaixo dos botões.
            return "";
        },
    };

    public void UsarDaEmpresa()
    {
        _empresa.EmDia();
        Usar([.. (_empresa.Dados?.Grupos ?? []).Where(g => g.Area == Area.Vendas).Select(g => new ItemDoCadastro(g.Nome, g.Operacao.Produto))]);
    }

    public string Csv() => ClassificacaoEmLote.Csv([.. _todas.Select(l => l.Produto)], DataDasTabelas);

    public string TabelaParaColar()
    {
        var texto = new StringBuilder("Produto\tNCM ou NBS\tcClassTrib\tRegra\tBase legal\r\n");
        foreach (var l in _todas)
        {
            texto.AppendJoin('\t', FerramentaVM.ParaCelula(l.Nome), FerramentaVM.ParaCelula(l.Codigo), l.Classificacao, l.Regra, l.Lei).Append("\r\n");
        }
        return texto.ToString();
    }

    private string DataDasTabelas => FormatoBr.Data(DateOnly.ParseExact(_tabelas.Versao, "yyyy-MM-dd"));

    private static bool SemNcmCerto(LinhaDoCadastro l) => l.Produto.Situacao is SituacaoDoCadastro.SemCodigo or SituacaoDoCadastro.CodigoNaoExiste;

    // As que ficam guardam o que a pessoa já escolheu.
    private void Usar(IReadOnlyList<ItemDoCadastro> itens, IReadOnlyList<LinhaDoCadastro>? ficam = null)
    {
        ficam ??= [];
        var cabem = Maximo - ficam.Count;
        _todas = [.. ficam, .. ClassificacaoEmLote.Classificar(itens.Take(cabem), _tabelas.Busca).Select(p => new LinhaDoCadastro(p, Uso(p), Escolheu))];
        Recado = itens.Count > cabem ? $"Os outros {itens.Count - cabem} não couberam: são {Maximo} por vez." : "";
        _mostra = LinhasDoCadastro.Todos;
        Filtrar();
        Avisar();
    }

    private string Uso(ProdutoClassificado p) => ClassificacaoEmLote.ConformeOUso(p, _tabelas.Busca) is { Count: > 0 } outras
        ? $"Conforme o uso ou quem compra, pode ser {string.Join(", ", outras)}." : "";

    // A linha escolhida continua na tela, mesmo na lista das que pedem escolha: ela sumir debaixo do foco confunde.
    private void Escolheu()
    {
        Avisar(nameof(Resposta));
        Avisar(nameof(QuantosPedem));
    }

    private void Mostrar(bool acendeu, LinhasDoCadastro quais)
    {
        if (acendeu)
        {
            _mostra = quais;
            Filtrar();
            Avisar();
        }
    }

    private void Filtrar() => Linhas = [.. _todas.Where(l => _mostra switch
    {
        LinhasDoCadastro.PedemEscolha => l.Produto.Situacao == SituacaoDoCadastro.PedeEscolha,
        LinhasDoCadastro.SemNcm => SemNcmCerto(l),
        _ => true,
    })];
}
