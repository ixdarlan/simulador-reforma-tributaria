using System.IO;
using Simulador.App.Base;
using Simulador.Empresa;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>As páginas do programa. Cada uma entra aqui junto com a tela dela.</summary>
public enum Pagina { UmaVenda, Comparar, Preco, Fornecedores, Simples, EmAberto, Hipoteses, Tabelas, VisaoGeral, Vendas, Compras, Fiscal, Caixa, Resultado, Importar, Estoque, Contratos, Cadastros, Regimes, Nota, Carteira, RaioX, Precos }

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
    private readonly IReadOnlyDictionary<Pagina, FerramentaVM> _ferramentas;
    private double _largura = 1280, _altura = 760;
    private bool _entrando;
    private readonly TabelasEmbutidas _tabelas;

    /// <param name="pasta">Onde lembrar as preferências, os recentes e o que não foi salvo. Sem ela, só enquanto a janela está aberta.</param>
    public JanelaVM(TabelasEmbutidas tabelas, PastaDoPrograma? pasta = null, Func<DateTimeOffset>? relogio = null)
    {
        pasta ??= new();
        Preferencias = new(pasta);
        _tabelas = tabelas;
        Venda = new(tabelas);
        relogio ??= () => DateTimeOffset.Now;
        Empresa = new(tabelas, relogio);
        Cadastros = new(tabelas, Empresa);
        Arquivo = new(Venda, Empresa, Cadastros, tabelas, pasta, Preferencias, relogio);
        Cadastros.PodeTrocar = () => Arquivo.PodeTrocar(Trabalho.Cadastros);
        Pontos = new(Venda);
        Tabelas = new(tabelas);
        Menu =
        [
            new(Pagina.UmaVenda, "Uma venda", "IconeEtiqueta"),
            new(Pagina.Comparar, "Comparar", "IconeComparar"),
            new(Pagina.VisaoGeral, "Visão geral", "IconePainel", "Empresa"),
            new(Pagina.Vendas, "Vendas", "IconeSacola"),
            new(Pagina.Compras, "Compras e despesas", "IconeCaixa"),
            new(Pagina.Fiscal, "Fiscal", "IconeBanco"),
            new(Pagina.Caixa, "Caixa", "IconeCarteira"),
            new(Pagina.Resultado, "Resultado", "IconeBarras"),
            new(Pagina.Regimes, "Regimes ano a ano", "IconeRegimes"),
            new(Pagina.Estoque, "Estoque e máquinas", "IconeCamadas"),
            new(Pagina.Contratos, "Contratos", "IconePapel"),
            new(Pagina.Cadastros, "Cadastros", "IconeCodigo"),
            new(Pagina.Preco, "Preço para sobrar", "IconeAlvo", "Ferramentas"),
            new(Pagina.Fornecedores, "Fornecedores", "IconeLista"),
            new(Pagina.Simples, "Simples", "IconeBifurca"),
            new(Pagina.EmAberto, "Em aberto", "IconeLosango", "Regras"),
            new(Pagina.Hipoteses, "Hipóteses", "IconeAjustes"),
            new(Pagina.Tabelas, "Tabelas", "IconeTabela"),
        ];
        Regimes = new(Empresa, tabelas);
        Nota = new(tabelas, Venda.Hipoteses);
        Importar = new(tabelas, Empresa);
        Importar.PodeTrocar = () => Arquivo.PodeTrocar(Trabalho.Empresa);
        Carteira = new(tabelas, Importar, Empresa);
        RaioX = new(tabelas, Importar);
        Precos = new(tabelas, Venda);
        Comparar = new(Venda, tabelas);
        _ferramentas = new Dictionary<Pagina, FerramentaVM>
        {
            [Pagina.Comparar] = Comparar,
            [Pagina.Preco] = new PrecoParaSobrarVM(Venda, tabelas),
            [Pagina.Fornecedores] = new FornecedoresVM(Venda, tabelas),
            [Pagina.Simples] = new SimplesVM(Venda, tabelas),
            [Pagina.VisaoGeral] = new VisaoGeralVM(Venda, tabelas, Empresa),
            [Pagina.Vendas] = new VendasVM(Venda, tabelas, Empresa),
            [Pagina.Compras] = new ComprasVM(Venda, tabelas, Empresa),
            [Pagina.Fiscal] = new FiscalVM(Venda, tabelas, Empresa),
            [Pagina.Caixa] = new CaixaVM(Venda, tabelas, Empresa),
            [Pagina.Resultado] = new ResultadoVM(Venda, tabelas, Empresa),
            [Pagina.Estoque] = new EstoqueVM(Venda, tabelas, Empresa),
            [Pagina.Contratos] = new ContratosVM(Venda, tabelas, Empresa),
        };
        IrPara = new(this, tabelas);
        Empresa.Contratos.Relatorio = Venda.Relatorio;
        // Quem abre um arquivo quer ver a venda dele.
        Arquivo.Trocou += () =>
        {
            if (!NaVenda)
            {
                IrAPagina(Pagina.UmaVenda);
            }
        };
        Arquivo.AbriuComparacao += (b, caminho) =>
        {
            Comparar.Abrir(b, caminho);
            IrAPagina(Pagina.Comparar);
        };
        Arquivo.AbriuEmpresa += () =>
        {
            // Quem está em uma área continua nela.
            if (Ferramenta is not AreaVM)
            {
                IrAPagina(Pagina.VisaoGeral);
            }
        };
        Arquivo.AchouSped += caminhos =>
        {
            IrAPagina(Pagina.Importar);
            _ = Importar.Ler(caminhos);
        };
        Arquivo.AchouNota += caminho =>
        {
            IrAPagina(Pagina.Nota);
            _ = Nota.Abrir(caminho);
        };
        Importar.Usou += () => IrAPagina(Pagina.VisaoGeral);
        Importar.Contou += recado => Arquivo.Recado = recado;
        Cadastros.PropertyChanged += (_, _) =>
        {
            Avisar(nameof(TemOQueExportar));
            AcompanharOArquivo();
        };
        Arquivo.AbriuCadastro += () => IrAPagina(Pagina.Cadastros);
        Arquivo.PropertyChanged += (_, _) => AcompanharOArquivo();
        Empresa.PropertyChanged += (_, _) => AcompanharOArquivo();
        Empresa.Calculou += () => (Ferramenta as AreaVM)?.Atualizar();
        Venda.PropertyChanged += (_, _) => Acompanhar();
        // A ferramenta parte da venda e usa as hipóteses dela.
        Venda.Calculou += _ => EntrarNaFerramenta();
        foreach (var ferramenta in _ferramentas.Values)
        {
            ferramenta.PropertyChanged += (_, _) =>
            {
                if (ferramenta == Ferramenta)
                {
                    Acompanhar();
                    // A empresa tem as hipóteses dela: com outro início da cobrança, o período pode não existir na venda.
                    if (!_entrando && ferramenta.Periodos.Count > 0 && tabelas.Periodos(Venda.Hipoteses.Atual.InicioDaCobranca).Any(p => p.Id == ferramenta.Periodo))
                    {
                        // Quem escolheu 2033 aqui continua em 2033 na venda.
                        Venda.Periodo = ferramenta.Periodo;
                    }
                }
            };
            ferramenta.Calculou += () => Arquivo.Recado = "";
        }
        foreach (var hipoteses in new[] { Venda.Hipoteses, Comparar.Hipoteses, Empresa.Hipoteses })
        {
            hipoteses.PropertyChanged += (_, _) => Acompanhar();
        }
        Acompanhar();
    }

    /// <summary>A pessoa foi direto a algum lugar. O texto diz qual, quando há mais de um.</summary>
    public event Action<Lugar, string>? Chegou;

    public Preferencias Preferencias { get; }

    public IrParaVM IrPara { get; }

    public ArquivoVM Arquivo { get; }

    public SimuladorVM Venda { get; }

    public CompararVM Comparar { get; }

    public EmpresaVM Empresa { get; }

    /// <summary>Uma área, com empresa aberta: Desfazer e o título da página são os dela.</summary>
    public bool NaEmpresa => EditaAEmpresa && Empresa.Aberta;

    /// <summary>As áreas e os regimes: Desfazer e Refazer são os da empresa.</summary>
    private bool EditaAEmpresa => Ferramenta is AreaVM || Pagina == Pagina.Regimes;

    /// <summary>O que Salvar grava. Com uma empresa no alto do menu, é ela, menos nas páginas que têm arquivo próprio.</summary>
    public Trabalho Salva => Pagina == Pagina.Comparar ? Trabalho.Comparacao
        : Pagina == Pagina.Cadastros && Cadastros.TemLista ? Trabalho.Cadastros
        : Empresa.Aberta && Pagina != Pagina.UmaVenda ? Trabalho.Empresa : Trabalho.Venda;

    /// <summary>O que está escrito no alto do menu.</summary>
    public string Aberto => Empresa.Dados?.Nome ?? "Venda avulsa";

    public string TituloDaJanela => (NomeDoArquivo.Length > 0 ? $"{NomeDoArquivo} - " : "") + "Simulador da Reforma Tributária";

    private string NomeDoArquivo => Salva switch
    {
        Trabalho.Empresa => Empresa.NomeDoArquivo,
        Trabalho.Comparacao => Path.GetFileName(Comparar.Caminho) ?? "",
        Trabalho.Cadastros => Cadastros.NomeDoArquivo,
        _ => Arquivo.Nome,
    };

    public IEnumerable<FerramentaVM> Ferramentas => _ferramentas.Values;

    /// <summary>A da página aberta. Nula nas outras páginas.</summary>
    public FerramentaVM? Ferramenta => _ferramentas.GetValueOrDefault(Pagina);

    public bool NaFerramenta => Ferramenta is not null;

    /// <summary>As que a página aberta usa: em Comparar, as de B.</summary>
    public HipotesesVM Hipoteses => Ferramenta?.Hipoteses ?? Venda.Hipoteses;

    /// <summary>A frase da conta que está na tela.</summary>
    public string Resposta => Ferramenta?.Resposta ?? Venda.Resposta;

    public string Complemento => Ferramenta?.Complemento ?? Venda.Complemento;

    public bool Desatualizado => Ferramenta?.Desatualizado ?? Venda.Desatualizado;

    /// <summary>O Desfazer é da venda: em uma ferramenta, ele mexeria no que não está na tela.</summary>
    public bool PodeDesfazer => EditaAEmpresa ? Empresa.PodeDesfazer : !NaFerramenta && Pagina is not (Pagina.Importar or Pagina.Cadastros or Pagina.Nota or Pagina.Carteira or Pagina.RaioX or Pagina.Precos) && Arquivo.PodeDesfazer;

    public bool PodeRefazer => EditaAEmpresa ? Empresa.PodeRefazer : !NaFerramenta && Pagina is not (Pagina.Importar or Pagina.Cadastros or Pagina.Nota or Pagina.Carteira or Pagina.RaioX or Pagina.Precos) && Arquivo.PodeRefazer;

    /// <summary>Com uma empresa aberta há mais de uma coisa para salvar: a frase diz qual falta.</summary>
    public string Situacao => Salva switch
    {
        Trabalho.Empresa => Empresa.TemMudancas ? "Alterações não salvas na empresa" : "",
        Trabalho.Comparacao => Comparar.FaltaSalvar ? "Alterações não salvas" : "",
        Trabalho.Cadastros => Cadastros.TemMudancas ? "Alterações não salvas na lista" : "",
        _ => !Arquivo.TemMudancas ? "" : Empresa.Aberta ? "Alterações não salvas na venda" : "Alterações não salvas",
    };

    public string DicaDeSalvar => (Salva, NomeDoArquivo) switch
    {
        (Trabalho.Empresa, { Length: > 0 } nome) => $"Salvar a empresa em {nome} (Ctrl+S)",
        (Trabalho.Empresa, _) => "Salvar esta empresa (Ctrl+S)",
        (Trabalho.Comparacao, { Length: 0 }) => "Salvar as duas vendas (Ctrl+S)",
        (Trabalho.Venda, { Length: 0 }) => "Salvar esta venda (Ctrl+S)",
        (Trabalho.Cadastros, { Length: 0 }) => "Salvar esta lista (Ctrl+S)",
        (_, var nome) => $"Salvar em {nome} (Ctrl+S)",
    };

    public NotaVM Nota { get; }

    public ImportarVM Importar { get; }

    public CarteiraVM Carteira { get; }

    public RaioXDasNotasVM RaioX { get; }

    public TabelaDePrecosVM Precos { get; }

    public RegimesVM Regimes { get; }

    public CadastrosVM Cadastros { get; }

    public PontosVM Pontos { get; }

    public TabelasVM Tabelas { get; }

    public IReadOnlyList<ItemDoMenu> Menu { get; }

    public Pagina Pagina { get; private set; }

    /// <summary>O que a página mostra. O desenho de cada uma está nos recursos da janela.</summary>
    public object Conteudo => Pagina switch
    {
        Pagina.EmAberto => Pontos,
        Pagina.Tabelas => Tabelas,
        Pagina.Importar => Importar,
        Pagina.Cadastros => Cadastros,
        Pagina.Regimes => Regimes,
        Pagina.Nota => Nota,
        Pagina.Carteira => Carteira,
        Pagina.RaioX => RaioX,
        Pagina.Precos => Precos,
        _ => (object?)Ferramenta ?? Venda,
    };

    /// <summary>"Uma venda / ", apagado, antes do título.</summary>
    public string Caminho => Empilhada ? "" : NaVenda ? "Uma venda / " : NaEmpresa ? $"{Empresa.Dados!.Nome} / " : "";

    public string Titulo => NaVenda ? Textos.NomeDaVenda(Venda.Operacao!) : Pagina == Pagina.Importar ? "Importar SPED" : Pagina == Pagina.Nota ? "Nota fiscal" : Pagina == Pagina.Carteira ? "Clientes e fornecedores" : Pagina == Pagina.RaioX ? "Raio X das notas" : Pagina == Pagina.Precos ? "Tabela de preços novos" : Menu.First(i => i.Pagina == Pagina).Nome;

    public bool NaVenda => Pagina == Pagina.UmaVenda;

    /// <summary>Vale para o botão. Pelo Ir para, as páginas sem conta exportam a venda aberta.</summary>
    public bool TemOQueExportar => TemOQueSair && (NaFerramenta || NaVenda || Pagina == Pagina.Cadastros);

    public bool TemOQueSair => Ferramenta?.TemConta ?? (Pagina == Pagina.Cadastros ? Cadastros.TemLista : Venda.TemConta);

    public bool TemPdf => Ferramenta?.TemPdf ?? NaVenda;

    /// <summary>Nas páginas da empresa, a exportação da transição inteira.</summary>
    public bool TemTodosOsPeriodos => Ferramenta is AreaVM { TemConta: true };

    public bool TemGrafico => Ferramenta?.TemGrafico ?? Pagina is not (Pagina.Cadastros or Pagina.Nota or Pagina.Carteira or Pagina.RaioX or Pagina.Precos);

    /// <summary>A da janela, dividida pelo zoom.</summary>
    public double Largura { get => _largura; set => Medir(value, Altura); }

    /// <summary>Também dividida pelo zoom.</summary>
    public double Altura => _altura;

    public void Medir(double largura, double altura)
    {
        if (Mudar(ref _largura, largura, nameof(Largura)) | Mudar(ref _altura, altura, nameof(Altura)))
        {
            Avisar(nameof(Estreita));
            MenuAberto = MenuAberto && Estreita;
            Avisar(nameof(MenuSoDeIcones));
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

    /// <summary>Na janela estreita o menu é só de ícones, até a pessoa pedir os nomes.</summary>
    public bool MenuAberto
    {
        get => _menuAberto;
        set
        {
            if (Mudar(ref _menuAberto, value && Estreita))
            {
                Avisar(nameof(MenuSoDeIcones));
            }
        }
    }

    public bool MenuSoDeIcones => Estreita && !MenuAberto;

    private bool _menuAberto;

    /// <summary>Só com zoom: a menor janela tem 1024 × 640. Com menos que isto, os números, as abas ou a tabela não cabem ao lado da entrada.</summary>
    public bool Empilhada => Largura < 800 || Altura < 560;

    /// <summary>Empilhada, a página rola, e a resposta fica fora da rolagem: quem mexe em um campo vê o que mudou.</summary>
    public bool RespostaNoAlto => Empilhada && (NaVenda || NaFerramenta || Hipoteses.Aberta);

    /// <summary>A conta fica sempre à vista, à direita.</summary>
    public bool Larga => Largura >= 1600;

    /// <summary>
    /// Abre uma página. As hipóteses não são página: abrem no lugar do formulário, para a conta continuar à vista.
    /// Escolher de novo, ou ir a qualquer página, fecha.
    /// </summary>
    public void Ir(Pagina pagina)
    {
        MenuAberto = false;
        var hipoteses = pagina == Pagina.Hipoteses;
        Hipoteses.Aberta = hipoteses && !Hipoteses.Aberta;
        if (hipoteses)
        {
            // Nas tabelas, em Importar e em Cadastros, nenhuma hipótese muda nada: a conta volta junto.
            pagina = Hipoteses.Aberta && Pagina is Pagina.Tabelas or Pagina.Importar or Pagina.Cadastros or Pagina.Regimes or Pagina.Carteira or Pagina.RaioX or Pagina.Precos ? Pagina.UmaVenda : Pagina;
        }
        if (pagina != Pagina)
        {
            Pagina = pagina;
            EntrarNaFerramenta();
            Regimes.Mostrar(pagina == Pagina.Regimes);
            Carteira.Mostrar(pagina == Pagina.Carteira);
            RaioX.Mostrar(pagina == Pagina.RaioX);
            Precos.Mostrar(pagina == Pagina.Precos);
            Avisar(nameof(Pagina));
            Avisar(nameof(Conteudo));
            Avisar(nameof(NaVenda));
            Avisar(nameof(NaFerramenta));
            Avisar(nameof(Hipoteses));
            AcompanharOArquivo();
            Acompanhar();
        }
    }

    /// <summary>Como <see cref="Ir"/>, sem fechar as hipóteses que já estão abertas.</summary>
    public void IrAPagina(Pagina pagina)
    {
        MenuAberto = false;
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
        if (!Hipoteses.Aberta)
        {
            Ir(Pagina.Hipoteses);
        }
        Chegou?.Invoke(Lugar.Hipotese, nome);
    }

    public void IrAoPeriodo(string periodo)
    {
        if (Ferramenta is { } ferramenta && ferramenta.Periodos.Contains(periodo))
        {
            ferramenta.Periodo = periodo;
        }
        else
        {
            if (!NaVenda)
            {
                Ir(Pagina.UmaVenda);
            }
            Venda.Periodo = periodo;
        }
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

    /// <summary>O botão ao lado da resposta de uma ferramenta.</summary>
    public void Agir()
    {
        var ferramenta = Ferramenta!;
        ferramenta.EmDia();
        if (!ferramenta.TemAcao)
        {
            return;
        }
        if (Pagina == Pagina.Preco)
        {
            // Primeiro a página: a venda nova não pode voltar para dentro da ferramenta que a criou.
            IrAPagina(Pagina.UmaVenda);
        }
        ferramenta.Agir();
    }

    public void Desfazer()
    {
        if (EditaAEmpresa)
        {
            Empresa.Desfazer();
        }
        else
        {
            Arquivo.Desfazer();
        }
    }

    public void Refazer()
    {
        if (EditaAEmpresa)
        {
            Empresa.Refazer();
        }
        else
        {
            Arquivo.Refazer();
        }
    }

    /// <summary>Uma empresa em branco, na página em que se dá o nome dela.</summary>
    public void NovaEmpresa()
    {
        Empresa.EmDia();
        if (!Arquivo.PodeTrocar(Trabalho.Empresa))
        {
            return;
        }
        Empresa.Nova();
        IrAPagina(Pagina.VisaoGeral);
    }

    /// <summary>O produto ou a compra escolhida vira a venda avulsa, com as hipóteses da empresa. Dá para desfazer.</summary>
    public void AbrirComoVenda(GrupoVM grupo)
    {
        Empresa.EmDia();
        // A venda avulsa não tem a empresa: leva junto o que ela respondeu nos monofásicos.
        var op = CalculoDaEmpresa.ParaAConta(grupo.Grupo, Empresa.Dados!, _tabelas).Operacao with { Creditos = null };
        if (Arquivo.Carregar(ArquivoDeCaso.Escrever(new(op, Empresa.Hipoteses.Atual))))
        {
            Arquivo.Recado = $"Aberto como venda: {grupo.Nome}.";
        }
    }

    /// <summary>A lista da página aberta que recebe planilha. Nula nas outras páginas e sem empresa aberta.</summary>
    public ListaDaPlanilha? ListaDaPlanilha() => Pagina == Pagina.Cadastros ? Cadastros.DaPlanilha()
        : !Empresa.Aberta ? null
        : Pagina switch
        {
            Pagina.Vendas => Empresa.Vendas.DaPlanilha(),
            Pagina.Compras => Empresa.Compras.DaPlanilha(),
            Pagina.Estoque => ((EstoqueVM)Ferramenta!).NasMaquinas ? Empresa.Bens.DaPlanilha() : Empresa.EstoqueDaPlanilha(),
            Pagina.Contratos => Empresa.Contratos.DaPlanilha(),
            _ => null,
        };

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

    private void EntrarNaFerramenta()
    {
        if (Ferramenta is not { } ferramenta || _entrando)
        {
            return;
        }
        _entrando = true;
        ferramenta.Entrar();
        ferramenta.Periodo = Venda.Periodo;
        _entrando = false;
    }

    private void AcompanharOArquivo()
    {
        Avisar(nameof(Aberto));
        Avisar(nameof(TituloDaJanela));
        Avisar(nameof(Caminho));
        Avisar(nameof(Situacao));
        Avisar(nameof(DicaDeSalvar));
        Avisar(nameof(PodeDesfazer));
        Avisar(nameof(PodeRefazer));
    }

    private void Acompanhar()
    {
        foreach (var item in Menu)
        {
            item.Aberta = item.Pagina == (Hipoteses.Aberta ? Pagina.Hipoteses : Pagina);
        }
        void Contar(Pagina pagina, int quantos, string oQue) => Menu.First(i => i.Pagina == pagina).Contar(quantos, oQue);
        Contar(Pagina.EmAberto, Venda.Abertos.Count, Venda.Abertos.Count == 1 ? "mexe nesta venda" : "mexem nesta venda");
        Contar(Pagina.Hipoteses, Hipoteses.Trocadas, "fora do padrão");
        Avisar(nameof(Caminho));
        Avisar(nameof(Titulo));
        Avisar(nameof(TemOQueExportar));
        Avisar(nameof(TemPdf));
        Avisar(nameof(TemTodosOsPeriodos));
        Avisar(nameof(TemGrafico));
        Avisar(nameof(Resposta));
        Avisar(nameof(Complemento));
        Avisar(nameof(Desatualizado));
        Avisar(nameof(Situacao));
        Avisar(nameof(RespostaNoAlto));
    }
}
