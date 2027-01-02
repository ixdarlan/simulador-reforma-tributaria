using System.Text;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>Uma área da empresa. Todas mostram a mesma, cada uma com a pergunta dela. Não parte da venda avulsa.</summary>
public abstract class AreaVM : FerramentaVM
{
    private readonly Func<ContasDaEmpresa, string, int, PaginaDaEmpresa> _pagina;
    private string _grupo = "", _limite = "";
    private bool _calculando;

    protected AreaVM(SimuladorVM venda, TabelasEmbutidas tabelas, EmpresaVM empresa, Func<ContasDaEmpresa, string, int, PaginaDaEmpresa> pagina)
        : base(venda, tabelas, empresa.Hipoteses)
    {
        (Empresa, _pagina) = (empresa, pagina);
        empresa.Mudou += Esperar;
    }

    public EmpresaVM Empresa { get; }

    /// <summary>Os produtos ou as compras que esta página edita. Nulo nas que mostram os dados da empresa.</summary>
    public virtual GruposVM? Grupos => null;

    public override FormularioVM? Formulario => Grupos?.Formulario;

    public override bool SemEmpresa => !Empresa.Aberta;

    public override string NomeDaTabela => "Tabela";

    public override string Limite => _limite;

    /// <summary>O que falta para esta página ter conta.</summary>
    public override string Convite => SemEmpresa || TemOQueCalcular ? "" : Grupos is { SaoCompras: true } ? "Adicionar uma compra" : "Adicionar uma venda";

    protected override IReadOnlyList<string> CamposErrados => Empresa.CamposErrados;

    protected override IReadOnlyList<string> PeriodosDaConta => Empresa.Contas is { } c && TemOQueCalcular ? [.. c.Resultado.Periodos.Select(p => p.Periodo)] : [];

    protected override IReadOnlyList<(string Id, string Nome)> DonasDaConta =>
        _grupo.Length > 0 && Empresa.Dados?.Grupos.FirstOrDefault(g => g.Id == _grupo) is { } grupo ? [("", "O mês"), (grupo.Id, grupo.Nome.Length > 0 ? grupo.Nome : "Sem nome")] : [];

    protected virtual bool TemOQueCalcular => Empresa.Contas is { } c && c.Resultado.Grupos.Count > 0 && (Grupos is null || !Grupos.Vazia);

    /// <summary>O que dizer a quem ainda não tem o que calcular aqui.</summary>
    protected virtual Mostrado Falta => Grupos is not { Vazia: true } && Empresa.Contas is { } contas && PaginasDaEmpresa.FaltaResponder(contas) is { } resposta
        ? new("Falta responder sobre os monofásicos.", resposta)
        : Grupos is { SaoCompras: true }
        ? new("Falta dizer o que a empresa compra.", "Mercadorias, energia, serviços e aluguel: é daí que sai o crédito.")
        : new("Falta dizer o que a empresa vende.", "Um produto por linha, ou um grupo de produtos com o mesmo imposto, com a venda de um mês.");

    /// <summary>A empresa é outra, ou a mesma desfeita. Quando a conta partiu daqui, já está feita.</summary>
    internal void Atualizar()
    {
        if (!_calculando)
        {
            Calcular();
        }
    }

    public override void AbrirConta(ContaPedida conta)
    {
        if (conta.Dona.Length > 0 && conta.Dona != _grupo)
        {
            _grupo = conta.Dona;
            AcertarAsDonas();
        }
        base.AbrirConta(conta);
    }

    /// <summary>A tabela como está na tela, com todas as linhas.</summary>
    public override string Csv()
    {
        var pagina = _pagina(Empresa.Contas!, Periodo, int.MaxValue);
        var t = pagina.DoArquivo ?? pagina.Tabela;
        var comTexto = t.TituloDoTexto.Length > 0;
        static string Numero(string texto) => texto is "—" ? "" : texto.Replace(".", "", StringComparison.Ordinal).Replace("+", "", StringComparison.Ordinal).Replace('−', '-');
        var texto = new StringBuilder(ParaCelula(t.Titulo));
        foreach (var coluna in t.Colunas)
        {
            texto.Append(';').Append(coluna);
        }
        texto.Append(comTexto ? ";" + t.TituloDoTexto : "").Append("\r\n");
        foreach (var l in t.Linhas)
        {
            texto.Append(ParaCelula(l.Titulo));
            foreach (var celula in l.Celulas)
            {
                texto.Append(';').Append(Numero(celula.Texto));
            }
            texto.Append(comTexto ? ";" + ParaCelula(l.Texto) : "").Append("\r\n");
        }
        texto.Append("\r\n").Append(PaginasDaEmpresa.Estimativa).Append("\r\n");
        foreach (var aviso in pagina.Avisos)
        {
            texto.Append(ParaCelula(aviso)).Append("\r\n");
        }
        return texto.ToString();
    }

    /// <summary>O que a tela mostra. A planilha da página continua sendo a do período.</summary>
    protected virtual PaginaDaEmpresa NaTela(ContasDaEmpresa c) => _pagina(c, Periodo, PaginasDaEmpresa.LinhasNaTela);

    /// <summary>O arquivo com todos os períodos, o mesmo de qualquer página da empresa.</summary>
    public string CsvDeTodos() => PaginasDaEmpresa.TransicaoEmCsv(Empresa.Contas!, SimuladorVM.VersaoDoPrograma,
        FormatoBr.Data(DateOnly.ParseExact(Tabelas.Versao, "yyyy-MM-dd")));

    protected override void Partir(Caso venda, Caso? antes)
    {
    }

    protected override bool Refazer(Caso venda)
    {
        _calculando = true;
        var certa = Empresa.EmDia();
        _calculando = false;
        return certa;
    }

    protected override IReadOnlyList<LinhaDeMemoria> MemoriaDe(string periodo, string dona) => Empresa.Contas!.Memoria(periodo, dona);

    protected override Mostrado Mostrar()
    {
        _limite = "";
        if (SemEmpresa)
        {
            return new("Nenhuma empresa aberta.", "Some o que ela vende e compra em um mês e veja o que muda em cada área.");
        }
        if (!TemOQueCalcular)
        {
            return Falta;
        }
        var p = NaTela(Empresa.Contas!);
        _limite = p.Limite;
        return new(p.Resposta, p.Complemento, p.Tabela.Linhas.Count == 0 ? null : ParaQuadro(p.Tabela), Numeros: p.Numeros);
    }

    private static Quadro ParaQuadro(TabelaDaPagina t) => new(
        t.Colunas,
        [.. t.Linhas.Select(l => new LinhaDoQuadro(l.Titulo, [.. l.Celulas.Select(c => c.Texto)], Forte: l.Forte, Apoio: l.Apoio)
        {
            Texto = l.Texto,
            Contas = [.. l.Celulas.Select(c => c.Linha.Length == 0 ? null : new ContaPedida(c.Periodo, [c.Linha]) { Dona = c.Grupo })],
        })],
        t.Titulo)
    {
        TituloDoTexto = t.TituloDoTexto,
    };
}

public sealed class VisaoGeralVM(SimuladorVM venda, TabelasEmbutidas tabelas, EmpresaVM empresa)
    : AreaVM(venda, tabelas, empresa, (c, p, _) => PaginasDaEmpresa.VisaoGeral(c, p))
{
    private bool _todos;

    public override string Acao => !TemConta ? "" : _todos ? "Ver só o período escolhido" : "Ver todos os períodos";

    public override string DicaDaAcao => "De hoje a 2033, lado a lado";

    public override void Agir()
    {
        _todos = !_todos;
        Calcular();
    }

    protected override PaginaDaEmpresa NaTela(ContasDaEmpresa c) => _todos ? PaginasDaEmpresa.Transicao(c, Periodo) : base.NaTela(c);
}

public sealed class VendasVM(SimuladorVM venda, TabelasEmbutidas tabelas, EmpresaVM empresa)
    : AreaVM(venda, tabelas, empresa, PaginasDaEmpresa.Vendas)
{
    public override GruposVM Grupos => Empresa.Vendas;
}

public sealed class ComprasVM(SimuladorVM venda, TabelasEmbutidas tabelas, EmpresaVM empresa)
    : AreaVM(venda, tabelas, empresa, PaginasDaEmpresa.Compras)
{
    public override GruposVM Grupos => Empresa.Compras;
}

public sealed class FiscalVM(SimuladorVM venda, TabelasEmbutidas tabelas, EmpresaVM empresa)
    : AreaVM(venda, tabelas, empresa, (c, p, _) => PaginasDaEmpresa.Fiscal(c, p))
{
    public override string Acao => TemConta ? "Levar para a agenda" : "";

    public override string DicaDaAcao => "Um arquivo .ics com os vencimentos de CBS e IBS de 2027, para abrir no Outlook, no Google ou no celular";
}

public sealed class CaixaVM(SimuladorVM venda, TabelasEmbutidas tabelas, EmpresaVM empresa)
    : AreaVM(venda, tabelas, empresa, (c, p, _) => PaginasDaEmpresa.Caixa(c, p));

public sealed class ResultadoVM(SimuladorVM venda, TabelasEmbutidas tabelas, EmpresaVM empresa)
    : AreaVM(venda, tabelas, empresa, (c, p, _) => PaginasDaEmpresa.Resultado(c, p));

/// <summary>O crédito do estoque de 31/12/2026 e as máquinas novas.</summary>
public sealed class EstoqueVM : AreaVM
{
    private bool _nasMaquinas;

    public EstoqueVM(SimuladorVM venda, TabelasEmbutidas tabelas, EmpresaVM empresa)
        : base(venda, tabelas, empresa, PaginasDaEmpresa.Estoque)
    {
    }

    public override GruposVM Grupos => Empresa.Bens;

    public override string Convite => SemEmpresa || TemOQueCalcular ? "" : "Adicionar uma máquina";

    /// <summary>Máquina se compra repassando: segurar o preço é das vendas.</summary>
    public override bool EscolhePreco => false;

    public bool NasMaquinas { get => _nasMaquinas; set => Escolher(value); }

    public bool NoEstoque { get => !_nasMaquinas; set => Escolher(!value); }

    // Só com máquina também tem conta, e só com estoque também.
    protected override bool TemOQueCalcular => Empresa.Contas is { } c && (c.Empresa.EstoqueComCredito > 0 || c.Empresa.Inventario.Count > 0 || c.Bens.Any());

    protected override Mostrado Falta => new("Falta o estoque ou uma máquina.", "Quem está no Lucro Presumido recebe de volta parte do PIS e da Cofins do estoque de " + EstoqueDeAbertura.DataDoEstoque(Empresa.Hipoteses.Atual) + ". Máquina nova passa a dar crédito de uma vez.");

    protected override IReadOnlyList<(string Id, string Nome)> DonasDaConta =>
        base.DonasDaConta is { Count: > 0 } donas && Empresa.Contas?.Bem(donas[^1].Id) is not null ? donas : [];

    private void Escolher(bool nasMaquinas)
    {
        if (nasMaquinas != _nasMaquinas)
        {
            _nasMaquinas = nasMaquinas;
            Avisar(nameof(NasMaquinas));
            Avisar(nameof(NoEstoque));
        }
    }
}

/// <summary>O preço combinado, até o fim do contrato escolhido na lista.</summary>
public sealed class ContratosVM : AreaVM
{
    public ContratosVM(SimuladorVM venda, TabelasEmbutidas tabelas, EmpresaVM empresa)
        : base(venda, tabelas, empresa, (c, p, _) => PaginasDaEmpresa.Contrato(c, Id(empresa), p))
    {
        empresa.Contratos.Escolheu += Atualizar;
    }

    public override GruposVM Grupos => Empresa.Contratos;

    public override string Convite => SemEmpresa || TemOQueCalcular ? "" : "Adicionar um contrato";

    /// <summary>A página já mostra as duas coisas lado a lado.</summary>
    public override bool EscolhePreco => false;

    public override bool TemPdf => TemConta;

    public override string Aviso => TemPdf && Empresa.Contas!.Contrato(Id(Empresa)) is { } k ? PaginasDaEmpresa.AvisoAntesDoPdf(Empresa.Contas.Empresa, k.Contrato) : "";

    // O contrato acabado de adicionar ainda não está na conta.
    protected override bool TemOQueCalcular => Empresa.Contas is { } c && Empresa.Contratos.Escolhido is { } k && c.Empresa.Grupos.Any(g => g.Id == k.Grupo.Id);

    protected override Mostrado Falta => new("Falta um contrato.", "Um aluguel, uma manutenção, um fornecimento: o valor de um mês e até quando vai.");

    protected override IReadOnlyList<(string Id, string Nome)> DonasDaConta => TemOQueCalcular && Empresa.Contas!.Contrato(Id(Empresa)) is not null
        ? [(Id(Empresa), "O contrato"), (PaginasDaEmpresa.Repassando(Id(Empresa)), "Para sobrar o mesmo"), (PaginasDaEmpresa.Travado(Id(Empresa)), "Preço travado")]
        : [];

    public byte[] Pdf(DateTime agora, byte[] normal, byte[] forte) =>
        RelatorioPdf.Gerar(Folha(), new(SimuladorVM.VersaoDoPrograma, Tabelas.Versao, agora) { Responsavel = Venda.Relatorio.Responsavel }, normal, forte);

    /// <summary>O PDF pode ir ao cliente ou ao fornecedor: os avisos vão sem os dados da empresa.</summary>
    internal FolhaDeTabela Folha()
    {
        var c = Empresa.Contas!;
        var id = Id(Empresa);
        var k = c.Contrato(id)!;
        var op = k.Contrato.Operacao;
        var produto = op.Produto is { } codigo ? Tabelas.Busca.PorCodigo(codigo, op.CategoriaDoSeletivo, op.Classificacao) : null;
        return RelatorioDoContrato.Folha(k, PaginasDaEmpresa.Contrato(c, id, Periodo), Periodo, c.Hipoteses, PaginasDaEmpresa.AvisosDoContrato(c, k.Contrato),
            h => new ContasDaEmpresa(c.Empresa, h, Tabelas).Contrato(id), produto);
    }

    protected override IReadOnlyList<LinhaDeMemoria> MemoriaDe(string periodo, string dona) =>
        dona.Length == 0 ? [] : Empresa.Contas!.MemoriaDoContrato(periodo, dona);

    private static string Id(EmpresaVM empresa) => empresa.Contratos.Escolhido!.Grupo.Id;
}
