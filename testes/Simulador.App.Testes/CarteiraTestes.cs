using System.Diagnostics;
using System.IO;
using System.Windows.Controls;
using Simulador.App.Paginas;
using Simulador.App.Telas;
using Simulador.Testes.Notas;

namespace Simulador.App.Testes;

/// <summary>O mapa de clientes e fornecedores na janela de verdade.</summary>
public sealed class CarteiraTestes : IDisposable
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

    [Fact]
    public void O_Importar_leva_ao_mapa_com_os_nomes_e_a_resposta_muda_a_lista()
    {
        // Arrange
        File.WriteAllText(Path.Combine(_pasta, "venda.xml"),
            XmlDeTeste.Nota(XmlDeTeste.Item(), chave: Chave(1), destinatario: XmlDeTeste.Cliente, consumidorFinal: 0, indicadorDoDestinatario: 1));
        File.WriteAllText(Path.Combine(_pasta, "compra.xml"), XmlDeTeste.Nota(XmlDeTeste.Item(), chave: Chave(2), emitente: XmlDeTeste.Fornecedor,
            destinatario: XmlDeTeste.Matriz, consumidorFinal: 0, indicadorDoDestinatario: 1));
        File.WriteAllText(Path.Combine(_pasta, "outra.xml"), XmlDeTeste.Nota(XmlDeTeste.Item(), chave: Chave(3)));

        Palco.Abrir(1280, (vm, janela) =>
        {
            vm.IrAPagina(Pagina.Importar);
            _ = vm.Importar.Ler([_pasta]);
            Esperar(() => vm.Importar.Conferindo);

            // Act
            vm.IrAPagina(Pagina.Carteira);
            Esperar(() => vm.Carteira.Conta.IsCompleted);

            // Assert
            var pagina = Palco.Dentro<PaginaDaCarteira>(janela.Conteudo).Single();
            Assert.Equal("Clientes e fornecedores", vm.Titulo);
            Assert.DoesNotContain(vm.Menu, i => i.Pagina == Pagina.Carteira);
            Assert.Equal(["Clientes que pagam a conta inteira", "Falta responder", "Fornecedores"], vm.Carteira.Partes.Select(p => p.Titulo));
            var falta = vm.Carteira.Partes[1].Linhas.Single();
            Assert.Equal("Fulana de Tal", falta.Nome);
            Assert.Contains(Palco.Dentro<TextBlock>(pagina), t => t.Text == "Fulana de Tal" && t.IsVisible);
            Assert.False(vm.TemOQueExportar);
            // O período é dito como nas outras páginas, e não pelo nome de dentro.
            var periodo = Palco.Dentro<ComboBox>(pagina).Single(c => c.Name == "Periodos");
            Assert.Equal("mar–dez/2027", periodo.SelectedItem.ToString());
            Assert.Contains("jan–fev/2027", periodo.Items.Cast<object>().Select(i => i.ToString()));

            // A resposta leva o cliente para a lista de quem toma crédito.
            var caixa = Palco.Dentro<ComboBox>(pagina).Single(c => c.IsVisible && c.DataContext is LinhaDaCarteira l && l.Chave == falta.Chave);
            caixa.SelectedIndex = 2;
            Esperar(() => vm.Carteira.Conta.IsCompleted);
            Assert.Equal("Clientes que tomam crédito", vm.Carteira.Partes[0].Titulo);
            Assert.Equal("Fulana de Tal", vm.Carteira.Partes[0].Linhas.Single().Nome);
        });
    }

    [Fact]
    public void Sem_notas_o_mapa_manda_somar_antes() => Palco.Abrir(1280, (vm, janela) =>
    {
        // Act
        vm.IrAPagina(Pagina.Carteira);
        Palco.Assentar();

        // Assert
        Assert.True(vm.Carteira.SemNotas);
        Assert.Empty(vm.Carteira.Partes);
    });
}
