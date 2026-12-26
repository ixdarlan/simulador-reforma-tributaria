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
    public override string Convite => SemEmpresa || TemGrupos ? "" : Grupos is { SaoCompras: true } ? "Adicionar uma compra" : "Adicionar uma venda";

    protected override IReadOnlyList<string> CamposErrados => Empresa.CamposErrados;

    protected override IReadOnlyList<string> PeriodosDaConta => Empresa.Contas is { } c && TemGrupos ? [.. c.Resultado.Periodos.Select(p => p.Periodo)] : [];

    protected override IReadOnlyList<(string Id, string Nome)> DonasDaConta =>
        _grupo.Length > 0 && Empresa.Dados?.Grupos.FirstOrDefault(g => g.Id == _grupo) is { } grupo ? [("", "O mês"), (grupo.Id, grupo.Nome.Length > 0 ? grupo.Nome : "Sem nome")] : [];

    private bool TemGrupos => Empresa.Contas is { } c && c.Resultado.Grupos.Count > 0 && (Grupos is null || !Grupos.Vazia);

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
        var t = _pagina(Empresa.Contas!, Periodo, int.MaxValue).Tabela;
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
        return texto.Append("\r\n").Append(PaginasDaEmpresa.Estimativa).Append("\r\n").ToString();
    }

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
        if (!TemGrupos)
        {
            return Grupos is { SaoCompras: true }
                ? new("Falta dizer o que a empresa compra.", "Mercadorias, energia, serviços e aluguel: é daí que sai o crédito.")
                : new("Falta dizer o que a empresa vende.", "Um produto por linha, ou um grupo de produtos com o mesmo imposto, com a venda de um mês.");
        }
        var p = _pagina(Empresa.Contas!, Periodo, PaginasDaEmpresa.LinhasNaTela);
        _limite = p.Limite;
        return new(p.Resposta, p.Complemento, ParaQuadro(p.Tabela), Numeros: p.Numeros);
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
    : AreaVM(venda, tabelas, empresa, (c, p, _) => PaginasDaEmpresa.VisaoGeral(c, p));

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
