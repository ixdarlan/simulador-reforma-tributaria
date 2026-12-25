using Simulador.App.Base;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>As páginas do programa. Cada uma entra aqui junto com a tela dela.</summary>
public enum Pagina { UmaVenda, EmAberto, Hipoteses, Tabelas }

/// <summary>A parte da página que recebe o foco do teclado quando a pessoa vai direto a alguma coisa.</summary>
public enum Lugar { Titulo, Produto, Regua, Conta, Hipotese, Ponto }

/// <summary>
/// Uma linha do menu. A lista não é refeita quando a conta muda: quem está com o foco no menu continua nele.
/// O grupo vem só na primeira linha dele.
/// </summary>
public sealed class ItemDoMenu(Pagina pagina, string nome, string icone, string grupo = "") : Observavel
{
    private int _contagem;
    private string _detalhe = "";
    private bool _aberta;

    public Pagina Pagina => pagina;

    public string Nome => nome;

    /// <summary>A chave do desenho em Icones.xaml.</summary>
    public string Icone => icone;

    public string Grupo => grupo;

    public bool Aberta { get => _aberta; set => Mudar(ref _aberta, value); }

    /// <summary>O número à direita do nome. Zero não aparece.</summary>
    public int Contagem => _contagem;

    /// <summary>O que o número quer dizer: "1 fora do padrão".</summary>
    public string Detalhe => _detalhe;

    /// <summary>Na janela estreita, é o que sobra do nome.</summary>
    public string Dica => Detalhe.Length > 0 ? $"{Nome}: {Detalhe}" : Nome;

    public override string ToString() => Dica;

    public void Contar(int quantos, string oQue)
    {
        if (Mudar(ref _contagem, quantos, nameof(Contagem)) | Mudar(ref _detalhe, quantos > 0 ? $"{quantos} {oQue}" : "", nameof(Detalhe)))
        {
            Avisar(nameof(Dica));
        }
    }
}

/// <summary>Quanto do IBS já é cobrado no período, e aonde ele chega. No último ano não há aonde chegar: a segunda linha fica sem número.</summary>
public sealed record Transicao(string Titulo, string Valor, string Destino, string Fim, double Parte)
{
    public static Transicao Em(string periodo, Hipoteses h, ITabelas t)
    {
        var periodos = t.Periodos(h.InicioDaCobranca);
        (decimal Valor, bool Projecao) Do(Periodo p)
        {
            var a = t.Aliquotas(p, h);
            return (a.IbsEstado.Valor + a.IbsMunicipio.Valor, a.IbsEstado.Situacao == Situacao.Projecao);
        }
        var (agora, projecao) = Do(periodos.First(p => p.Id == periodo));
        var (fim, _) = Do(periodos[^1]);
        var ultimo = periodo == periodos[^1].Id;
        return new(
            $"IBS em {periodo[..4]}{(projecao ? " (projeção)" : "")}",
            FormatoBr.Porcento(agora),
            ultimo ? "cobrado por inteiro" : $"projeção para {periodos[^1].Id}",
            ultimo ? "" : FormatoBr.Porcento(fim),
            fim == 0 ? 0 : (double)(agora / fim));
    }
}

/// <summary>A janela inteira, sem saber desenhar: o menu, a página aberta e a largura.</summary>
public sealed class JanelaVM : Observavel
{
    private double _largura = 1280, _altura = 760;

    /// <param name="pasta">Onde lembrar as preferências, os recentes e o que não foi salvo. Sem ela, só enquanto a janela está aberta.</param>
    public JanelaVM(TabelasEmbutidas tabelas, PastaDoPrograma? pasta = null, Func<DateTimeOffset>? relogio = null)
    {
        pasta ??= new();
        Preferencias = new(pasta);
        Venda = new(tabelas);
        Arquivo = new(Venda, tabelas, pasta, Preferencias, relogio ?? (() => DateTimeOffset.Now));
        Pontos = new(Venda);
        Tabelas = new(tabelas);
        Menu =
        [
            new(Pagina.UmaVenda, "Uma venda", "IconeEtiqueta"),
            new(Pagina.EmAberto, "Em aberto", "IconeLosango", "Regras"),
            new(Pagina.Hipoteses, "Hipóteses", "IconeAjustes"),
            new(Pagina.Tabelas, "Tabelas", "IconeTabela"),
        ];
        IrPara = new(this, tabelas);
        // Quem abre um arquivo quer ver a venda dele.
        Arquivo.Trocou += () =>
        {
            if (!NaVenda)
            {
                IrAPagina(Pagina.UmaVenda);
            }
        };
        Venda.PropertyChanged += (_, _) => Acompanhar();
        Venda.Hipoteses.PropertyChanged += (_, _) => Acompanhar();
        Acompanhar();
    }

    /// <summary>A pessoa foi direto a algum lugar. O texto diz qual, quando há mais de um.</summary>
    public event Action<Lugar, string>? Chegou;

    public Preferencias Preferencias { get; }

    public IrParaVM IrPara { get; }

    public ArquivoVM Arquivo { get; }

    public SimuladorVM Venda { get; }

    public PontosVM Pontos { get; }

    public TabelasVM Tabelas { get; }

    public IReadOnlyList<ItemDoMenu> Menu { get; }

    public Pagina Pagina { get; private set; }

    /// <summary>O que a página mostra. O desenho de cada uma está nos recursos da janela.</summary>
    public object Conteudo => Pagina switch
    {
        Pagina.EmAberto => Pontos,
        Pagina.Tabelas => Tabelas,
        _ => Venda,
    };

    /// <summary>"Uma venda / ", apagado, antes do título.</summary>
    public string Caminho => NaVenda && !Empilhada ? "Uma venda / " : "";

    public string Titulo => NaVenda ? Textos.NomeDaVenda(Venda.Operacao!) : Menu.First(i => i.Pagina == Pagina).Nome;

    public bool NaVenda => Pagina == Pagina.UmaVenda;

    public bool TemOQueExportar => NaVenda && Venda.TemConta;

    /// <summary>A da janela, dividida pelo zoom.</summary>
    public double Largura { get => _largura; set => Medir(value, Altura); }

    /// <summary>Também dividida pelo zoom.</summary>
    public double Altura => _altura;

    public void Medir(double largura, double altura)
    {
        if (Mudar(ref _largura, largura, nameof(Largura)) | Mudar(ref _altura, altura, nameof(Altura)))
        {
            Avisar(nameof(Estreita));
            Avisar(nameof(Larga));
            Avisar(nameof(Empilhada));
            Avisar(nameof(RespostaNoAlto));
            Avisar(nameof(Caminho));
            if (Larga && Venda.Aba == Aba.Conta)
            {
                // A conta saiu da aba e foi para a coluna ao lado.
                Venda.Aba = Aba.Impostos;
            }
        }
    }

    public bool Estreita => Largura < 1100;

    /// <summary>Só com zoom: a menor janela tem 1024 × 640. Com menos que isto, os números, as abas ou a tabela não cabem ao lado da entrada.</summary>
    public bool Empilhada => Largura < 800 || Altura < 560;

    /// <summary>Empilhada, a página rola, e a resposta fica fora da rolagem: quem mexe em um campo vê o que mudou.</summary>
    public bool RespostaNoAlto => Empilhada && (NaVenda || Venda.Hipoteses.Aberta);

    /// <summary>A conta fica sempre à vista, à direita.</summary>
    public bool Larga => Largura >= 1600;

    /// <summary>
    /// Abre uma página. As hipóteses não são página: abrem no lugar do formulário, para a conta continuar à vista.
    /// Escolher de novo, ou ir a qualquer página, fecha.
    /// </summary>
    public void Ir(Pagina pagina)
    {
        var hipoteses = pagina == Pagina.Hipoteses;
        Venda.Hipoteses.Aberta = hipoteses && !Venda.Hipoteses.Aberta;
        if (hipoteses)
        {
            // Nas tabelas, nenhuma hipótese muda nada: a conta volta junto.
            pagina = Venda.Hipoteses.Aberta && Pagina == Pagina.Tabelas ? Pagina.UmaVenda : Pagina;
        }
        if (pagina != Pagina)
        {
            Pagina = pagina;
            Avisar(nameof(Pagina));
            Avisar(nameof(Conteudo));
            Avisar(nameof(NaVenda));
            Acompanhar();
        }
    }

    /// <summary>Como <see cref="Ir"/>, sem fechar as hipóteses que já estão abertas.</summary>
    public void IrAPagina(Pagina pagina)
    {
        if (pagina == Pagina.Hipoteses)
        {
            IrAHipotese("");
            return;
        }
        Ir(pagina);
        Chegou?.Invoke(Lugar.Titulo, "");
    }

    /// <summary>Abre a coluna na pergunta com esse nome.</summary>
    public void IrAHipotese(string nome)
    {
        if (!Venda.Hipoteses.Aberta)
        {
            Ir(Pagina.Hipoteses);
        }
        Chegou?.Invoke(Lugar.Hipotese, nome);
    }

    public void IrAoPeriodo(string periodo)
    {
        if (!NaVenda)
        {
            Ir(Pagina.UmaVenda);
        }
        Venda.Periodo = periodo;
        Chegou?.Invoke(Lugar.Regua, periodo);
    }

    /// <summary>Abre a conta de um número. Na janela larga ela já está à vista, e o foco continua no número.</summary>
    public void IrAConta(ContaPedida conta)
    {
        Venda.AbrirConta(conta);
        if (!Larga)
        {
            Venda.Aba = Aba.Conta;
            Chegou?.Invoke(Lugar.Conta, "");
        }
    }

    /// <summary>Leva ao campo do produto, para a pessoa escolher outro.</summary>
    public void IrAoCampoDoProduto()
    {
        Ir(Pagina.UmaVenda);
        Chegou?.Invoke(Lugar.Produto, "");
    }

    /// <summary>Põe o produto na venda aberta.</summary>
    public void IrAoProduto(ProdutoEncontrado produto)
    {
        Venda.Formulario.Produto = produto;
        IrAoCampoDoProduto();
    }

    public void IrAoPonto(string codigo)
    {
        if (Pagina != Pagina.EmAberto)
        {
            Ir(Pagina.EmAberto);
        }
        Chegou?.Invoke(Lugar.Ponto, codigo);
    }

    private void Acompanhar()
    {
        foreach (var item in Menu)
        {
            item.Aberta = item.Pagina == (Venda.Hipoteses.Aberta ? Pagina.Hipoteses : Pagina);
        }
        void Contar(Pagina pagina, int quantos, string oQue) => Menu.First(i => i.Pagina == pagina).Contar(quantos, oQue);
        Contar(Pagina.EmAberto, Venda.Abertos.Count, Venda.Abertos.Count == 1 ? "mexe nesta venda" : "mexem nesta venda");
        Contar(Pagina.Hipoteses, Venda.Hipoteses.Trocadas, "fora do padrão");
        Avisar(nameof(Caminho));
        Avisar(nameof(Titulo));
        Avisar(nameof(TemOQueExportar));
        Avisar(nameof(RespostaNoAlto));
    }
}
