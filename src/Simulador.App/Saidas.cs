using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Simulador.App.Controles;
using Simulador.App.Telas;
using Simulador.Empresa;
using Simulador.Relatorio;

namespace Simulador.App;

/// <summary>O que entra e sai do programa: arquivos e área de transferência.</summary>
internal static class Saidas
{
    private const string FiltroDeCaso = "Simulação (*.json)|*.json";

    public static void Abrir(Window dona, ArquivoVM arquivo)
    {
        var caixa = new OpenFileDialog { Filter = FiltroDeCaso, Title = "Abrir simulação", InitialDirectory = PastaInicial(arquivo) };
        if (caixa.ShowDialog(dona) == true)
        {
            _ = arquivo.AbrirSemTravar(caixa.FileName);
        }
    }

    public static void SalvarModelo(Window dona, string nome, byte[] conteudo)
    {
        var caixa = new SaveFileDialog { FileName = nome, Filter = "Planilha CSV (*.csv)|*.csv", Title = "Salvar o modelo" };
        if (caixa.ShowDialog(dona) != true)
        {
            return;
        }
        try
        {
            File.WriteAllBytes(caixa.FileName, conteudo);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(dona, ArquivoVM.NaoGravou, "Salvar o modelo", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public static void AbrirNota(Window dona, ArquivoVM arquivo, NotaVM nota)
    {
        var caixa = new OpenFileDialog { Filter = "Nota fiscal (*.xml)|*.xml|Todos os arquivos|*.*", Title = "Abrir nota fiscal", InitialDirectory = PastaInicial(arquivo) };
        // A pasta da nota pode ter nome de cliente: não fica guardada (decisão 14).
        if (caixa.ShowDialog(dona) == true)
        {
            _ = nota.Abrir(caixa.FileName);
        }
    }

    /// <summary>Qual planilha abrir. Nulo quando a pessoa desiste.</summary>
    public static string? EscolherPlanilha(Window dona, ArquivoVM arquivo)
    {
        var caixa = new OpenFileDialog { Filter = "Planilha (*.xlsx;*.xlsm;*.csv;*.txt)|*.xlsx;*.xlsm;*.csv;*.txt|Todos os arquivos|*.*", Title = "Abrir planilha", InitialDirectory = PastaInicial(arquivo) };
        if (caixa.ShowDialog(dona) != true)
        {
            return null;
        }
        arquivo.Preferencias.UltimaPasta = Path.GetDirectoryName(caixa.FileName);
        return caixa.FileName;
    }

    /// <summary>O que a pessoa copiou. Nulo, com o recado, quando outro programa não deixa ler.</summary>
    public static string? Copiado(ArquivoVM arquivo)
    {
        try
        {
            return Clipboard.GetText();
        }
        catch (COMException)
        {
            arquivo.Recado = "Outro programa está usando a área de transferência. Tente de novo.";
            return null;
        }
    }

    public static void Importar(Window dona, ImportarVM importar)
    {
        var caixa = new OpenFileDialog
        {
            Filter = "SPED e notas (*.txt, *.xml)|*.txt;*.xml|Todos os arquivos|*.*",
            Title = "Importar a ECD, as EFD ou as notas",
            Multiselect = true,
        };
        if (caixa.ShowDialog(dona) == true)
        {
            _ = importar.Ler(caixa.FileNames);
        }
    }

    public static void ImportarPastaDeNotas(Window dona, ImportarVM importar)
    {
        // A pasta não fica guardada: o nome dela pode ser o de um cliente (decisão 14).
        var caixa = new OpenFolderDialog { Title = "A pasta com os XML das notas do mês" };
        if (caixa.ShowDialog(dona) == true)
        {
            _ = importar.Ler([caixa.FolderName]);
        }
    }

    public static void ImportarPlanilhaDeNotas(Window dona, ImportarVM importar)
    {
        // Como na pasta das notas, o caminho não fica guardado (decisão 14).
        var caixa = new OpenFileDialog { Filter = "Planilha (*.xlsx;*.xlsm;*.csv;*.txt)|*.xlsx;*.xlsm;*.csv;*.txt|Todos os arquivos|*.*", Title = "O relatório de notas do mês" };
        if (caixa.ShowDialog(dona) == true)
        {
            var caminho = caixa.FileName;
            _ = importar.LerPlanilhaDeNotas(() => File.OpenRead(caminho));
        }
    }

    /// <summary>O que está na tela: em Comparar, as duas vendas. Falso quando não salvou.</summary>
    public static bool Salvar(Window dona, JanelaVM vm) => vm.Salva switch
    {
        Trabalho.Empresa => SalvarEmpresa(dona, vm),
        Trabalho.Comparacao => SalvarComparacao(dona, vm),
        Trabalho.Cadastros => SalvarCadastros(dona, vm),
        _ => SalvarVenda(dona, vm.Arquivo),
    };

    public static bool SalvarComo(Window dona, JanelaVM vm) => vm.Salva switch
    {
        Trabalho.Empresa => EmpresaComo(dona, vm),
        Trabalho.Comparacao => ComparacaoComo(dona, vm),
        Trabalho.Cadastros => CadastrosComo(dona, vm),
        _ => VendaComo(dona, vm.Arquivo),
    };

    /// <summary>Grava no arquivo aberto. Se ainda não houver um, pergunta onde.</summary>
    public static bool SalvarVenda(Window dona, ArquivoVM arquivo) => arquivo.Caminho is null ? VendaComo(dona, arquivo) : arquivo.Salvar();

    public static bool SalvarComparacao(Window dona, JanelaVM vm) => vm.Comparar.Caminho is null ? ComparacaoComo(dona, vm) : vm.Arquivo.Salvar(vm.Comparar);

    public static bool SalvarEmpresa(Window dona, JanelaVM vm) => vm.Empresa.Caminho is null ? EmpresaComo(dona, vm) : vm.Arquivo.Salvar(vm.Empresa);

    public static bool SalvarCadastros(Window dona, JanelaVM vm) => vm.Cadastros.Caminho is null ? CadastrosComo(dona, vm) : vm.Arquivo.Salvar(vm.Cadastros);

    private static bool CadastrosComo(Window dona, JanelaVM vm) =>
        Onde(dona, vm.Arquivo, vm.Cadastros.NomeDoArquivo.Length > 0 ? vm.Cadastros.NomeDoArquivo : "cadastro.json") is { } caminho && vm.Arquivo.Salvar(vm.Cadastros, caminho);

    private static bool EmpresaComo(Window dona, JanelaVM vm) =>
        Onde(dona, vm.Arquivo, vm.Empresa.NomeDoArquivo.Length > 0 ? vm.Empresa.NomeDoArquivo : "empresa.json") is { } caminho && vm.Arquivo.Salvar(vm.Empresa, caminho);

    /// <summary>Os vencimentos de 2027. O programa grava o arquivo, e quem o abre é a agenda da pessoa.</summary>
    public static void Agenda(Window dona, JanelaVM vm) =>
        Exportar(dona, vm, "vencimentos-2027.ics", "Agenda (*.ics)|*.ics", () => Encoding.UTF8.GetBytes(Calendario.ParaAgenda(vm.Empresa.Contas!.Tabelas, DateTimeOffset.Now)));

    private static bool VendaComo(Window dona, ArquivoVM arquivo) =>
        Onde(dona, arquivo, arquivo.Nome.Length > 0 ? arquivo.Nome : "simulacao.json") is { } caminho && arquivo.Salvar(caminho);

    private static bool ComparacaoComo(Window dona, JanelaVM vm) =>
        Onde(dona, vm.Arquivo, Path.GetFileName(vm.Comparar.Caminho) ?? "comparacao.json") is { } caminho && vm.Arquivo.Salvar(vm.Comparar, caminho);

    private static string? Onde(Window dona, ArquivoVM arquivo, string nome)
    {
        var caixa = new SaveFileDialog { FileName = nome, Filter = FiltroDeCaso, InitialDirectory = PastaInicial(arquivo) };
        return caixa.ShowDialog(dona) == true ? caixa.FileName : null;
    }

    public static void Pdf(Window dona, JanelaVM vm) => Exportar(dona, vm, vm.Ferramenta is ContratosVM ? "contrato.pdf" : "simulacao.pdf", "PDF (*.pdf)|*.pdf", () =>
    {
        var fontes = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var (normal, forte) = (File.ReadAllBytes(Path.Combine(fontes, "segoeui.ttf")), File.ReadAllBytes(Path.Combine(fontes, "seguisb.ttf")));
        return vm.Ferramenta is ContratosVM contratos ? contratos.Pdf(DateTime.Now, normal, forte) : vm.Venda.Pdf(DateTime.Now, normal, forte);
    });

    // O CSV leva a marca de UTF-8: sem ela o Excel erra os acentos.
    public static void Csv(Window dona, JanelaVM vm) =>
        Exportar(dona, vm, vm.Pagina switch
        {
            Pagina.Comparar => "comparacao.csv",
            Pagina.Preco => "preco-para-sobrar.csv",
            Pagina.Fornecedores => "fornecedores.csv",
            Pagina.Simples => "simples.csv",
            Pagina.VisaoGeral => "visao-geral.csv",
            Pagina.Vendas => "vendas.csv",
            Pagina.Compras => "compras-e-despesas.csv",
            Pagina.Fiscal => "fiscal.csv",
            Pagina.Caixa => "caixa.csv",
            Pagina.Resultado => "resultado.csv",
            Pagina.Estoque => "estoque-e-maquinas.csv",
            Pagina.Contratos => "contrato.csv",
            Pagina.Cadastros => "classificacao.csv",
            _ => "simulacao.csv",
        }, "Planilha (*.csv)|*.csv", () => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes((vm.Ferramenta?.Csv() ?? DoCadastro(vm)?.Csv() ?? Exportacao.Csv(vm.Venda.Resultado!)).TrimStart('\uFEFF'))]);

    public static void CsvDosPrecos(Window dona, ArquivoVM arquivo, TabelaDePrecosVM tabela) => GravarPrecos(dona, arquivo, tabela,
        "precos-novos.csv", "Planilha (*.csv)|*.csv", () => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(tabela.Csv())]);

    public static void PdfDosPrecos(Window dona, ArquivoVM arquivo, TabelaDePrecosVM tabela) => GravarPrecos(dona, arquivo, tabela, "precos-novos.pdf", "PDF (*.pdf)|*.pdf", () =>
    {
        var fontes = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        return tabela.Pdf(DateTime.Now, File.ReadAllBytes(Path.Combine(fontes, "segoeui.ttf")), File.ReadAllBytes(Path.Combine(fontes, "seguisb.ttf")));
    });

    // A lista que veio de um arquivo não é trocada pelo resultado: o que sai é sempre um arquivo novo.
    private static void GravarPrecos(Window dona, ArquivoVM arquivo, TabelaDePrecosVM tabela, string nome, string filtro, Func<byte[]> conteudo)
    {
        var caixa = new SaveFileDialog { FileName = nome, Filter = filtro, InitialDirectory = PastaInicial(arquivo) };
        if (caixa.ShowDialog(dona) != true)
        {
            return;
        }
        if (string.Equals(caixa.FileName, tabela.Origem, StringComparison.OrdinalIgnoreCase))
        {
            arquivo.Recado = "Esse é o arquivo da sua lista. Salve com outro nome.";
            return;
        }
        try
        {
            File.WriteAllBytes(caixa.FileName, conteudo());
            arquivo.Recado = $"Salvo em {Path.GetFileName(caixa.FileName)}.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            arquivo.Recado = ArquivoVM.NaoGravou;
        }
    }

    public static void TodosOsPeriodos(Window dona, JanelaVM vm)
    {
        if (vm.Ferramenta is AreaVM area)
        {
            Exportar(dona, vm, "todos-os-periodos.csv", "Planilha (*.csv)|*.csv",
                () => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(area.CsvDeTodos())]);
        }
    }

    public static void Imagem(Window dona, JanelaVM vm) => Exportar(dona, vm, "grafico.png", "Imagem (*.png)|*.png", () => Grafico(vm, 2));

    internal static void CopiarTabela(JanelaVM vm) => Copiar(vm, vm.Ferramenta is { } f ? f.TabelaParaColar : DoCadastro(vm) is { } c ? c.TabelaParaColar : vm.Venda.TabelaParaColar, "Tabela copiada.");

    private static CadastrosVM? DoCadastro(JanelaVM vm) => vm.Pagina == Pagina.Cadastros ? vm.Cadastros : null;

    public static void CopiarConta(JanelaVM vm) => Copiar(vm, vm.Ferramenta is { } f ? f.ContaParaColar : vm.Venda.ContaParaColar, "Conta copiada.");

    /// <summary>A resposta e a régua em uma imagem do mesmo tamanho para todo mundo, qualquer que seja a janela.</summary>
    internal static byte[] Grafico(JanelaVM vm, double escala)
    {
        var (venda, ferramenta) = (vm.Venda, vm.Ferramenta);
        static TextBlock Escrever(string texto, string estilo)
        {
            var bloco = new TextBlock { Text = texto, Margin = new(0, 0, 0, 4) };
            bloco.SetResourceReference(FrameworkElement.StyleProperty, estilo);
            return bloco;
        }
        var regua = ferramenta is null
            ? new Regua { Indicador = venda.Indicador, Mensagem = venda.MensagemDoGrafico, Periodo = venda.Periodo, Height = 320 }
            : new Regua { Indicador = ferramenta.Indicador, Mensagem = ferramenta.MensagemDoGrafico, Periodo = ferramenta.Periodo, Height = 320 };
        var folha = new Border
        {
            Width = 960,
            Padding = new(24),
            Child = new StackPanel { Children = { Escrever(vm.Resposta, "Frase"), Escrever(ferramenta?.Complemento ?? venda.ComplementoDaConta, "Suave"), regua } },
        };
        folha.SetResourceReference(Border.BackgroundProperty, "Painel");
        folha.SetResourceReference(TextElement.FontFamilyProperty, "Letra");
        folha.SetResourceReference(TextElement.FontSizeProperty, "LetraCorpo");
        folha.Measure(new(folha.Width, double.PositiveInfinity));
        folha.Arrange(new(folha.DesiredSize));
        folha.UpdateLayout();
        folha.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
        folha.UpdateLayout();
        return Png(folha, folha.ActualWidth, folha.ActualHeight, escala);
    }

    internal static byte[] Png(Visual visual, double largura, double altura, double escala)
    {
        var imagem = new RenderTargetBitmap((int)Math.Round(largura * escala), (int)Math.Round(altura * escala), 96 * escala, 96 * escala, PixelFormats.Pbgra32);
        imagem.Render(visual);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(imagem));
        using var memoria = new MemoryStream();
        png.Save(memoria);
        return memoria.ToArray();
    }

    private static void Copiar(JanelaVM vm, Func<string> texto, string recado)
    {
        if (!TemOQueExportar(vm))
        {
            return;
        }
        try
        {
            Clipboard.SetText(texto());
            vm.Arquivo.Recado = recado;
        }
        catch (COMException)
        {
            vm.Arquivo.Recado = "Outro programa está usando a área de transferência. Tente de novo.";
        }
    }

    private static void Exportar(Window dona, JanelaVM vm, string nome, string filtro, Func<byte[]> conteudo)
    {
        if (TemOQueExportar(vm))
        {
            Gravar(dona, vm, nome, filtro, conteudo);
        }
    }

    private static void Gravar(Window dona, JanelaVM vm, string nome, string filtro, Func<byte[]> conteudo)
    {
        var caixa = new SaveFileDialog { FileName = nome, Filter = filtro, InitialDirectory = PastaInicial(vm.Arquivo) };
        if (caixa.ShowDialog(dona) != true)
        {
            return;
        }
        try
        {
            File.WriteAllBytes(caixa.FileName, conteudo());
            vm.Arquivo.Recado = $"Salvo em {Path.GetFileName(caixa.FileName)}.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            vm.Arquivo.Recado = ArquivoVM.NaoGravou;
        }
    }

    // Pasta que não existe mais, a caixa ignora.
    private static string PastaInicial(ArquivoVM arquivo) => arquivo.Preferencias.UltimaPasta ?? "";

    internal static bool TemOQueExportar(JanelaVM vm)
    {
        vm.Venda.EmDia();
        vm.Ferramenta?.EmDia();
        var tem = vm.TemOQueSair;
        if (!tem)
        {
            vm.Arquivo.Recado = vm.Pagina == Pagina.Cadastros ? "Cole antes a lista de produtos." : vm.NaFerramenta ? "Não há conta para exportar." : "Esta venda não tem conta para exportar.";
        }
        return tem;
    }
}
