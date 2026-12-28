using System.Diagnostics;
using System.IO;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Simulador.App.Paginas;
using Simulador.App.Telas;
using Simulador.Testes.Notas;

namespace Simulador.App.Testes;

/// <summary>O Raio X das notas da pasta na janela de verdade.</summary>
public sealed class RaioXDasNotasTestes : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("simulador-").FullName;

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private static void Esperar(Func<bool> pronto)
    {
        var relogio = Stopwatch.StartNew();
        while (!pronto())
        {
            Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(30), "A conta não terminou.");
            Palco.Assentar();
        }
        Palco.Assentar();
    }

    private static string Chave(int n) => XmlDeTeste.Chave[..^4] + n.ToString("0000", System.Globalization.CultureInfo.InvariantCulture);

    private void Gravar(string nome, int n, decimal? cbs = null) => File.WriteAllText(Path.Combine(_pasta, nome),
        XmlDeTeste.Nota(XmlDeTeste.Item(outros: XmlDeTeste.IbsCbs(valorCbs: cbs)), chave: Chave(n)));

    private static void Clicar(Button botao) => botao.RaiseEvent(new(ButtonBase.ClickEvent));

    [Fact]
    public void A_divergencia_abre_a_nota_e_da_para_voltar_a_lista()
    {
        // Arrange
        Gravar("certa.xml", 1);
        Gravar("errada.xml", 2, cbs: 9);

        Palco.Abrir(1280, (vm, janela) =>
        {
            vm.IrAPagina(Pagina.Importar);
            _ = vm.Importar.Ler([_pasta]);
            Esperar(() => vm.Importar.Conferindo);
            var importar = Palco.Dentro<PaginaImportar>(janela.Conteudo).Single();

            // Act
            Clicar(Palco.Dentro<Button>(importar).Single(b => b.Name == "BotaoRaioX"));
            Esperar(() => vm.RaioX.Conta.IsCompleted);

            // Assert
            var pagina = Palco.Dentro<PaginaDoRaioX>(janela.Conteudo).Single();
            Assert.Equal("Raio X das notas", vm.Titulo);
            Assert.DoesNotContain(vm.Menu, i => i.Pagina == Pagina.RaioX);
            Assert.Equal("2 notas conferidas. 1 com pontos para olhar.", vm.RaioX.Resumo);
            var nota = Assert.Single(vm.RaioX.Notas);
            Assert.Contains(Palco.Dentro<TextBlock>(pagina), t => t.Text == nota.Titulo && t.IsVisible);
            Assert.Contains(Palco.Dentro<TextBlock>(pagina), t => t.Text == nota.Frases[0] && t.IsVisible);
            Assert.False(vm.TemOQueExportar);

            // A nota abre na página Nota fiscal, com o mesmo Raio X, sem ler o arquivo de novo.
            File.Delete(Path.Combine(_pasta, "errada.xml"));
            Clicar(Palco.Dentro<Button>(pagina).Single(b => b.IsVisible && Equals(b.Content, "Abrir a nota")));
            Esperar(() => vm.Nota.Conta.IsCompleted);
            Assert.Equal(Pagina.Nota, vm.Pagina);
            Assert.Equal("", vm.Nota.Erro);
            Assert.Contains(vm.Nota.RaioX, a => nota.Frases[0] == a.Frase);

            var aberta = Palco.Dentro<PaginaNota>(janela.Conteudo).Single();
            var voltar = Palco.Dentro<Button>(aberta).Single(b => b.Name == "BotaoVoltar");
            Assert.True(voltar.IsVisible);
            Clicar(voltar);
            Palco.Assentar();
            Assert.Equal(Pagina.RaioX, vm.Pagina);
            Assert.Single(vm.RaioX.Notas);
        });
    }

    [Fact]
    public void Sem_notas_o_raio_x_manda_somar_antes() => Palco.Abrir(1280, (vm, janela) =>
    {
        // Act
        vm.IrAPagina(Pagina.RaioX);
        Palco.Assentar();

        // Assert
        Assert.True(vm.RaioX.SemNotas);
        Assert.Empty(vm.RaioX.Notas);
    });
}
