using Simulador.App.Base;
using Simulador.Empresa;
using Simulador.Empresa.Notas;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <param name="Resposta">Em <see cref="CarteiraVM.Respostas"/>. Zero: falta responder.</param>
/// <param name="Notas">As notas que formam o valor.</param>
public sealed record LinhaDaCarteira(string Chave, string Nome, string Valor, IReadOnlyList<string> Frases, bool Pergunta, int Resposta, IReadOnlyList<string> Notas)
{
    public string Leitura => $"{Nome}, {Valor}";
}

/// <param name="Sobra">Os nomes que não couberam na tela. Vazio quando couberam todos.</param>
public sealed record ParteDaCarteira(string Titulo, IReadOnlyList<LinhaDaCarteira> Linhas, string Sobra)
{
    public bool TemSobra => Sobra.Length > 0;
}

/// <summary>
/// O mapa de clientes e fornecedores das notas somadas na página Importar (decisão 16). Os nomes e as respostas ficam só
/// na memória: nada daqui é salvo nem exportado.
/// </summary>
public sealed class CarteiraVM : Observavel
{
    private const int MaximoDeNomes = 200, MaximoDeNotas = 100;

    private static readonly TipoComprador[] Tipos =
        [TipoComprador.ConsumidorFinal, TipoComprador.LucroReal, TipoComprador.LucroPresumido, TipoComprador.SimplesNacional, TipoComprador.Governo];

    private readonly TabelasEmbutidas _tabelas;
    private readonly ImportarVM _importar;
    private readonly EmpresaVM _empresa;
    private readonly Dictionary<string, TipoComprador> _respostas = [];
    private CancellationTokenSource _cancelar = new();
    private string? _dequem;
    private string _periodo = "";
    private bool _naTela;

    public CarteiraVM(TabelasEmbutidas tabelas, ImportarVM importar, EmpresaVM empresa)
    {
        (_tabelas, _importar, _empresa) = (tabelas, importar, empresa);
        empresa.Hipoteses.Mudou += _ => Calcular();
    }

    public static IReadOnlyList<string> Respostas { get; } = ["Falta responder", .. Tipos.Select(t => t.Nome())];

    public static string Ressalva => PaginasDaEmpresa.Estimativa;

    /// <summary>A conta em andamento, ou a última.</summary>
    public Task Conta { get; private set; } = Task.CompletedTask;

    public bool TemNotas => _importar.DasNotas is not null;

    public bool SemNotas => !TemNotas;

    public bool Ocupada { get; private set; }

    public IReadOnlyList<Opcao<string>> Periodos { get; private set; } = [];

    public string Periodo
    {
        get => _periodo;
        set
        {
            if (value is not null && value != _periodo && Periodos.Any(p => p.Valor == value))
            {
                _periodo = value;
                Avisar();
                Calcular();
            }
        }
    }

    /// <summary>A empresa para a qual o mapa vale, e a suposição sobre o preço.</summary>
    public string Cabecalho { get; private set; } = "";

    public string Fechamento { get; private set; } = "";

    public IReadOnlyList<ParteDaCarteira> Partes { get; private set; } = [];

    /// <summary>A conta só é feita com a página na tela.</summary>
    public void Mostrar(bool naTela)
    {
        if (_naTela = naTela)
        {
            Calcular();
        }
    }

    public void Responder(string chave, int resposta)
    {
        if (resposta < 0 || resposta >= Respostas.Count)
        {
            return;
        }
        if (resposta == 0)
        {
            _respostas.Remove(chave);
        }
        else
        {
            _respostas[chave] = Tipos[resposta - 1];
        }
        Calcular();
    }

    private void Calcular()
    {
        if (!_naTela)
        {
            return;
        }
        _cancelar.Cancel();
        var cancelar = (_cancelar = new()).Token;
        if (_importar.DasNotas is not var (separadas, empresa))
        {
            (Partes, Cabecalho, Fechamento, Ocupada) = ([], "", "", false);
            Avisar();
            return;
        }
        // As respostas valem para as notas da mesma empresa.
        if (_dequem != separadas.Empresa)
        {
            _respostas.Clear();
            _dequem = separadas.Empresa;
        }
        var h = _empresa.Hipoteses.Atual;
        var ids = _tabelas.Periodos(h.InicioDaCobranca).Select(p => p.Id).ToList();
        // A lista só é refeita quando muda: a caixa continua com o que está escolhido.
        if (!Periodos.Select(p => p.Valor).SequenceEqual(ids))
        {
            Periodos = [.. ids.Select(id => new Opcao<string>(id, Textos.Curto(id)))];
        }
        if (!ids.Contains(_periodo))
        {
            _periodo = ids.First(p => p is not ("2026" or "2027-01"));
        }
        var (periodo, respostas) = (_periodo, new Dictionary<string, TipoComprador>(_respostas));
        Ocupada = true;
        Avisar();
        Conta = Montar();

        async Task Montar()
        {
            Carteira carteira;
            try
            {
                carteira = await Task.Run(() => CarteiraDasNotas.Montar(separadas, empresa, respostas, periodo, h, _tabelas, cancelar), CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            if (cancelar.IsCancellationRequested)
            {
                return;
            }
            Cabecalho = $"{empresa.Regime.Nome()}, {empresa.Uf}. Supondo que o imposto novo seja todo repassado ao preço, em {Textos.Curto(periodo)}."
                + (carteira.Meses > 1 ? $" As notas são de {carteira.Meses} meses: os valores são a média de um mês." : "");
            Fechamento = $"Vendas menos devoluções: {FormatoBr.Reais(carteira.Vendas)}, a soma dos clientes. Compras menos devoluções: {FormatoBr.Reais(carteira.Compras)}, a soma dos fornecedores.";
            Partes =
            [
                .. new[]
                {
                    Parte("Clientes que tomam crédito", carteira.Clientes.Where(p => p.Lista == ListaDoCliente.TomaCredito), cliente: true),
                    Parte("Clientes que pagam a conta inteira", carteira.Clientes.Where(p => p.Lista == ListaDoCliente.PagaTudo), cliente: true),
                    Parte("Falta responder", carteira.Clientes.Where(p => p.Lista == ListaDoCliente.FaltaResponder), cliente: true),
                    Parte("Fornecedores", carteira.Fornecedores, cliente: false),
                }.Where(p => p.Linhas.Count > 0),
            ];
            Ocupada = false;
            Avisar();
        }
    }

    private static ParteDaCarteira Parte(string titulo, IEnumerable<Parceiro> quem, bool cliente)
    {
        var todos = quem.ToList();
        var resto = todos.Skip(MaximoDeNomes).ToList();
        return new(titulo, [.. todos.Take(MaximoDeNomes).Select(p => Linha(p, cliente))],
            resto.Count == 0 ? "" : $"E mais {resto.Count} nomes, que somam {FormatoBr.Reais(resto.Sum(p => p.Valor))}.");
    }

    private static LinhaDaCarteira Linha(Parceiro p, bool cliente)
    {
        List<string> frases = [.. cliente ? DoCliente(p) : DoFornecedor(p)];
        if (p.ForaDaConta > 0)
        {
            frases.Add($"Fora da conta: {FormatoBr.Reais(p.ForaDaConta)}, de item que o programa não calcula.");
        }
        List<string> notas = [.. p.Notas.Take(MaximoDeNotas).Select(n =>
            $"Nota {n.Numero}{(n.Serie.Length > 0 ? $", série {n.Serie}" : "")}{(n.Emissao is { } d ? $", de {FormatoBr.Data(d)}" : "")}: {FormatoBr.Reais(n.Valor)}{(n.Devolucao ? ", devolução" : "")}")];
        if (p.Notas.Count > MaximoDeNotas)
        {
            notas.Add($"E mais {p.Notas.Count - MaximoDeNotas} notas, que somam {FormatoBr.Reais(p.Notas.Skip(MaximoDeNotas).Sum(n => n.Valor))}.");
        }
        // Quem não tem CNPJ e é consumidor não tem o que responder.
        var pergunta = cliente && p.Chave != CarteiraDasNotas.Pessoas;
        return new(p.Chave, p.Nome, FormatoBr.Reais(p.Valor), frases, pergunta, p.Tipo is { } t ? Array.IndexOf(Tipos, t) + 1 : 0, notas);
    }

    private static IEnumerable<string> DoCliente(Parceiro p)
    {
        if (p is not { Hoje: { } hoje, Depois: { } depois })
        {
            yield break;
        }
        var preco = $"O preço vai de {FormatoBr.Reais(hoje.Preco)} para {FormatoBr.Reais(depois.Preco)}.";
        switch (p.Lista)
        {
            case ListaDoCliente.FaltaResponder:
                yield return $"{preco} Diga como este cliente compra para saber o custo dele.";
                break;
            case ListaDoCliente.PagaTudo:
                yield return $"{preco} Não toma crédito: paga a diferença inteira.";
                break;
            default:
                yield return preco;
                yield return $"Depois do crédito, o custo dele vai de {FormatoBr.Reais(hoje.Custo!.Value)} para {FormatoBr.Reais(depois.Custo!.Value)}.";
                if (p.ReajusteAceito is { } aceito)
                {
                    yield return depois.Custo <= hoje.Custo
                        ? $"Aceita o reajuste: o preço pode subir até {FormatoBr.Reais(aceito)} sem o custo dele subir."
                        : aceito > 0
                            ? $"O custo dele sobe. Sem subir o custo, o preço só pode subir {FormatoBr.Reais(aceito)}."
                            : $"O custo dele sobe. Para não subir, o preço teria de baixar {FormatoBr.Reais(-aceito)}.";
                }
                break;
        }
    }

    private static IEnumerable<string> DoFornecedor(Parceiro p)
    {
        if (p.Chave == CarteiraDasNotas.Pessoas)
        {
            yield return "Supusemos que quem vende sem CNPJ não é contribuinte de CBS e IBS: não há crédito deles, e o preço fica o de hoje. Pode haver crédito presumido, que o programa não calcula.";
        }
        if (p is not { Hoje.Custo: { } antes, Depois: { Custo: { } depois } novo, Desconto: { } desconto })
        {
            yield break;
        }
        yield return $"Seu custo depois do crédito vai de {FormatoBr.Reais(antes)} para {FormatoBr.Reais(depois)}.";
        yield return desconto > 0
            ? $"Peça {FormatoBr.Reais(desconto)} de desconto sobre o preço novo, de {FormatoBr.Reais(novo.Preco)}."
            : "Não há desconto a pedir.";
    }
}
