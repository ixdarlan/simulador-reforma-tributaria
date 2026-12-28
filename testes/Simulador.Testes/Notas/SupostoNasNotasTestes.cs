using Simulador.Empresa;
using Simulador.Empresa.Notas;
using Simulador.Motor;
using static Simulador.Testes.Notas.XmlDeTeste;

namespace Simulador.Testes.Notas;

public class SupostoNasNotasTestes
{
    private const string Pis = "<PISOutr><CST>99</CST></PISOutr>", Cofins = "<COFINSOutr><CST>99</CST></COFINSOutr>";
    private const string Csosn = "<ICMSSN102><orig>0</orig><CSOSN>102</CSOSN></ICMSSN102>";
    private const string Outro = "11222333000144";

    private static string Numerada(int n) => Chave[..^4] + n.ToString("0000", System.Globalization.CultureInfo.InvariantCulture);

    private static NotaFiscal Venda(int crt = 3) => LeitorDaNfe.Ler(Arquivo(Nota(Item(icms: crt == 1 ? Csosn : "<ICMS00><orig>0</orig><CST>00</CST><pICMS>18.00</pICMS></ICMS00>"), crt: crt, chave: Numerada(1))));

    private static NotaFiscal Compra(int n, string emitente, int crt) => LeitorDaNfe.Ler(Arquivo(Nota(
        Item(ncm: crt == 1 ? "73239400" : "73239300", valor: 100, pis: Pis, cofins: Cofins, icms: crt == 1 ? Csosn : "<ICMS00><orig>0</orig><CST>00</CST><pICMS>18.00</pICMS></ICMS00>"),
        total: 100, crt: crt, chave: Numerada(n), emitente: emitente, destinatario: Matriz, consumidorFinal: 0, indicadorDoDestinatario: 1)));

    private static DadosDaEmpresa Somar(SemNasNotas? sem, DadosDaEmpresa? aberta, params NotaFiscal[] notas) =>
        SomaDasNotas.Montar(NotasDoMes.Separar(notas, new HashSet<string>()), aberta, null, new Hipoteses(), Casos.Tabelas, sem).Empresa;

    private static Grupo DoRegime(DadosDaEmpresa e, RegimeVendedor regime) => Assert.Single(e.Grupos, g => g.Area == Area.Compras && g.Operacao.Vendedor == regime);

    private static DadosDaEmpresa NoSimples(SemNasNotas? sem = null, DadosDaEmpresa? aberta = null) =>
        Somar(sem, aberta, Venda(crt: 1), Compra(2, Fornecedor, crt: 3), Compra(3, Outro, crt: 1));

    [Fact]
    public void Sem_resposta_o_que_foi_suposto_fica_marcado()
    {
        // Act
        var e = NoSimples();

        // Assert
        Assert.Equal(e.Simples!.Receita12Meses, e.ReceitaSupostaNasNotas);
        Assert.True(e.ReceitaAindaSuposta);
        Assert.Equal(new SupostoNasNotas(Regime: RegimeVendedor.LucroReal), DoRegime(e, RegimeVendedor.LucroReal).SupostoEmUso);
        Assert.Equal(new SupostoNasNotas(Anexo: AnexoSimples.I, Receita: 600_000), DoRegime(e, RegimeVendedor.SimplesNacional).SupostoEmUso);
        Assert.All(e.Grupos.Where(g => g.Area == Area.Vendas), g => Assert.Null(g.SupostoNasNotas));
    }

    [Fact]
    public void Quem_foi_respondido_nas_perguntas_nao_fica_marcado()
    {
        // Arrange: as chaves são as que as perguntas usam.
        var perguntas = SomaDasNotas.Montar(NotasDoMes.Separar([Venda(crt: 1), Compra(2, Fornecedor, crt: 3), Compra(3, Outro, crt: 1)], new HashSet<string>()), null, null, new Hipoteses(), Casos.Tabelas);
        var sem = new SemNasNotas(
            900_000,
            perguntas.SemRegime.ToDictionary(f => f.Chave, _ => RegimeVendedor.LucroReal),
            perguntas.DoSimples.ToDictionary(f => f.Chave, _ => AnexoSimples.I));

        // Act
        var e = NoSimples(sem);

        // Assert
        Assert.Null(e.ReceitaSupostaNasNotas);
        Assert.All(e.Grupos, g => Assert.Null(g.SupostoNasNotas));
    }

    [Fact]
    public void A_marca_de_um_valor_some_quando_ele_muda()
    {
        // Arrange
        var e = NoSimples();
        var (normal, doSimples) = (DoRegime(e, RegimeVendedor.LucroReal), DoRegime(e, RegimeVendedor.SimplesNacional));

        // Act
        var outroRegime = normal with { Operacao = normal.Operacao with { Vendedor = RegimeVendedor.LucroPresumido } };
        var outroAnexo = doSimples with { Operacao = doSimples.Operacao with { Simples = doSimples.Operacao.Simples! with { Anexo = AnexoSimples.II } } };
        var outraReceita = doSimples with { Operacao = doSimples.Operacao with { Simples = doSimples.Operacao.Simples! with { Receita12Meses = 700_000 } } };
        var daEmpresa = e with { Simples = e.Simples! with { Receita12Meses = 999_000 } };

        // Assert
        Assert.Null(outroRegime.SupostoEmUso);
        Assert.Equal(new SupostoNasNotas(Receita: 600_000), outroAnexo.SupostoEmUso);
        Assert.Equal(new SupostoNasNotas(Anexo: AnexoSimples.I), outraReceita.SupostoEmUso);
        Assert.False(daEmpresa.ReceitaAindaSuposta);
    }

    [Fact]
    public void A_empresa_aberta_empresta_a_receita_e_a_marca()
    {
        // Arrange
        var aberta = NoSimples() with { Nome = "Loja" };

        // Act
        var daMarcada = NoSimples(aberta: aberta);
        var daInformada = NoSimples(aberta: aberta with { ReceitaSupostaNasNotas = null });

        // Assert
        Assert.True(daMarcada.ReceitaAindaSuposta);
        Assert.Null(daInformada.ReceitaSupostaNasNotas);
    }

    [Fact]
    public void O_arquivo_guarda_as_marcas_e_elas_contam_na_igualdade()
    {
        // Arrange
        var e = NoSimples();

        // Act
        var lida = ArquivoDaEmpresa.Ler(ArquivoDaEmpresa.Escrever(new(e, new())), Casos.Tabelas);
        var semNomes = ArquivoDaEmpresa.Ler(ArquivoDaEmpresa.Escrever(new(e, new()), semNomes: true), Casos.Tabelas);

        // Assert
        Assert.Equal(e, lida!.Empresa);
        Assert.Equal(e.ReceitaSupostaNasNotas, semNomes!.Empresa.ReceitaSupostaNasNotas);
        Assert.Equal(e.Grupos.Select(g => g.SupostoNasNotas), semNomes.Empresa.Grupos.Select(g => g.SupostoNasNotas));
        Assert.NotEqual(e, e with { ReceitaSupostaNasNotas = null });
    }

    [Fact]
    public void Sem_nada_suposto_o_arquivo_nao_muda()
    {
        var texto = ArquivoDaEmpresa.Escrever(new(Loja.Presumido, new()));

        Assert.DoesNotContain("supost", texto, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(texto, ArquivoDaEmpresa.Escrever(ArquivoDaEmpresa.Ler(texto, Casos.Tabelas)!));
    }

    [Fact]
    public void Receita_suposta_que_nao_e_receita_e_recusada()
    {
        var texto = ArquivoDaEmpresa.Escrever(new(Loja.Presumido with { ReceitaSupostaNasNotas = -1 }, new()));

        Assert.Null(ArquivoDaEmpresa.Ler(texto, Casos.Tabelas));
    }
}
