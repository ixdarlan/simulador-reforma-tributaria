using System.IO;

namespace Simulador.App.Testes;

/// <summary>
/// As 81 buscas do QA da 2.5.0, cada uma com o primeiro resultado que tem de vir. Linha em buscas.txt: onde;o que a pessoa escreve;o que vem.
/// Vazio é não achar nada: a marca e o nome que as tabelas não têm ("coca cola", "uber").
/// </summary>
public sealed class BuscasTestes
{
    [Fact]
    public void Cada_busca_traz_o_esperado() => Palco.Abrir(1280, (vm, _) =>
    {
        var linhas = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "buscas.txt")).Select(l => l.Split(';')).ToList();
        Assert.Equal(81, linhas.Count);
        var erradas = linhas
            .Select(l => (Onde: l[0], Texto: l[1], Esperado: l[2], Veio: l[0] == "irpara"
                ? vm.IrPara.Buscar(l[1]).Select(d => $"{d.Grupo}: {d.Titulo}").FirstOrDefault() ?? ""
                : TelasTestes.Tabelas.Busca.Buscar(l[1]).Select(p => p.Codigo).FirstOrDefault() ?? ""))
            .Where(x => x.Esperado != x.Veio)
            .Select(x => $"{x.Onde} \"{x.Texto}\": esperava \"{x.Esperado}\", veio \"{x.Veio}\"");
        Assert.Empty(erradas);
    });

    /// <summary>Com uma letra errada, ainda acha. Palavra curta que as tabelas não têm não vira outra.</summary>
    [Theory]
    [InlineData("aroz", "100630")]
    [InlineData("arrozz", "100630")]
    [InlineData("ceveja", "22030000")]
    [InlineData("uber", null)]
    [InlineData("xyz", null)]
    public void Uma_letra_errada(string texto, string? codigo) => Assert.Equal(codigo, TelasTestes.Tabelas.Busca.Buscar(texto).FirstOrDefault()?.Codigo);

    /// <summary>Quem escreve o princípio ativo quer o remédio (3004), antes do produto químico (capítulo 29).</summary>
    [Theory]
    [InlineData("dipirona")]
    [InlineData("paracetamol")]
    [InlineData("amoxicilina")]
    public void Remedio_vem_antes_da_substancia(string texto) => Assert.StartsWith("3004", TelasTestes.Tabelas.Busca.Buscar(texto)[0].Codigo);
}
