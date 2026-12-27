using Simulador.Empresa.Notas;
using static Simulador.Testes.Notas.XmlDeTeste;

namespace Simulador.Testes.Notas;

public class PastaDeNotasTestes
{
    private static ArquivoPorLer Um(string nome, string xml) => new(nome, () => Arquivo(xml));

    [Fact]
    public void Arquivo_ruim_e_dito_e_nao_impede_os_outros()
    {
        // Arrange
        ArquivoPorLer[] arquivos =
        [
            Um("boa.xml", Nota(Item())), Um("cancelada.xml", Cancelamento()), Um("outra.xml", "<a/>"), Um("mais.xml", "<a/>"),
            new("presa.xml", () => throw new IOException("em uso")),
        ];

        // Act
        var lidas = PastaDeNotas.Ler(arquivos);

        // Assert
        Assert.Equal((1, 1, 2), (lidas.Notas.Count, lidas.Canceladas.Count, lidas.Problemas.Count));
        Assert.StartsWith("outra.xml, mais.xml: ", lidas.Problemas[0]);
        Assert.Equal($"presa.xml: {PastaDeNotas.NaoAbriu}", lidas.Problemas[1]);
    }

    [Fact]
    public void Acima_do_maximo_nada_e_lido()
    {
        var muitos = Enumerable.Range(0, PastaDeNotas.Maximo + 1).Select(i => new ArquivoPorLer($"{i}.xml", () => throw new InvalidOperationException())).ToList();

        var lidas = PastaDeNotas.Ler(muitos);

        Assert.Equal((0, PastaDeNotas.Demais), (lidas.Notas.Count, Assert.Single(lidas.Problemas)));
    }

    [Fact]
    public void A_pasta_da_so_os_XML_tambem_os_das_pastas_de_dentro()
    {
        // Arrange
        var pasta = Directory.CreateTempSubdirectory("notas");
        try
        {
            var dentro = pasta.CreateSubdirectory("12");
            File.WriteAllText(Path.Combine(pasta.FullName, "a.XML"), "");
            File.WriteAllText(Path.Combine(dentro.FullName, "b.xml"), "");
            File.WriteAllText(Path.Combine(dentro.FullName, "leia.txt"), "");

            // Act
            var achados = PastaDeNotas.Arquivos(pasta.FullName);

            // Assert
            Assert.Equal(["b.xml", "a.XML"], achados.Select(Path.GetFileName));
        }
        finally
        {
            pasta.Delete(recursive: true);
        }
    }

    [Fact]
    public void Atalho_para_outra_pasta_nao_e_seguido()
    {
        // Arrange
        var pasta = Directory.CreateTempSubdirectory("notas");
        var outra = Directory.CreateTempSubdirectory("outra");
        try
        {
            File.WriteAllText(Path.Combine(pasta.FullName, "a.xml"), "");
            File.WriteAllText(Path.Combine(outra.FullName, "de-fora.xml"), "");
            Directory.CreateSymbolicLink(Path.Combine(pasta.FullName, "atalho"), outra.FullName);

            // Act
            var achados = PastaDeNotas.Arquivos(pasta.FullName);

            // Assert
            Assert.Equal(["a.xml"], achados.Select(Path.GetFileName));
        }
        finally
        {
            pasta.Delete(recursive: true);
            outra.Delete(recursive: true);
        }
    }

    [Fact]
    public void Pasta_sem_XML_ou_que_nao_existe_diz_o_porque()
    {
        var vazia = Directory.CreateTempSubdirectory("vazia");
        try
        {
            Assert.Contains("nenhum", Assert.Throws<ErroDaNota>(() => PastaDeNotas.Arquivos(vazia.FullName)).Message);
            Assert.Contains("abrir", Assert.Throws<ErroDaNota>(() => PastaDeNotas.Arquivos(Path.Combine(vazia.FullName, "nao"))).Message);
        }
        finally
        {
            vazia.Delete();
        }
    }
}
