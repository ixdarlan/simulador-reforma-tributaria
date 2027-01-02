using System.IO;
using System.Windows.Controls;
using Simulador.App.Controles;
using Simulador.App.Paginas;
using Simulador.App.Telas;

namespace Simulador.App.Testes;

/// <summary>A tabela de preços novos na janela de verdade.</summary>
public sealed class TabelaDePrecosNaTelaTestes : IDisposable
{
    private const string Lista = "Produto;NCM;Preço unitário;ICMS\nPanela;7323.93.00;59,90;18\nAbsorvente;9619.00.00;12,00;18\nSacola;;0,50;18";

    private readonly string _pasta = Directory.CreateTempSubdirectory("simulador-").FullName;

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    [Fact]
    public void A_lista_solta_na_pagina_ganha_os_precos_e_o_preco_abre_a_conta()
    {
        // Arrange
        var arquivo = Path.Combine(_pasta, "loja.csv");
        File.WriteAllText(arquivo, Lista);

        Palco.Abrir(1280, (vm, janela) =>
        {
            vm.IrAPagina(Pagina.Precos);
            Palco.Assentar();

            // Act
            vm.Arquivo.Abrir(arquivo);
            Palco.Assentar();

            // Assert
            var pagina = Palco.Dentro<PaginaDaTabelaDePrecos>(janela.Conteudo).Single();
            Assert.Equal("Tabela de preços novos", vm.Titulo);
            Assert.DoesNotContain(vm.Menu, i => i.Pagina == Pagina.Precos);
            Assert.Equal(arquivo, vm.Precos.Origem);
            Assert.Equal("1 produto com preço novo, 2 sem preço novo.", vm.Precos.Resumo);
            Assert.Equal("Panela", Assert.Single(vm.Precos.Quadro!.Linhas).Titulo);
            Assert.True(Palco.Dentro<TabelaNaTela>(pagina).Single().IsVisible);

            vm.Precos.AbrirConta(vm.Precos.Quadro.Conta(0, vm.Precos.Quadro.Colunas.Count - 1)!);
            Palco.Assentar();
            Assert.StartsWith("A conta de Panela, ", vm.Precos.TituloDaConta, StringComparison.Ordinal);
            Assert.NotEmpty(Palco.Dentro<ListBox>(pagina).Single(l => l.Name == "Memoria").Items);

            // A regra escolhida na própria página dá o preço a quem faltava.
            var absorvente = vm.Precos.SemPreco.Single(p => p.TemOpcoes);
            absorvente.Escolhida = absorvente.Opcoes[0].Valor;
            Palco.Assentar();
            Assert.Equal("2 produtos com preço novo, 1 sem preço novo.", vm.Precos.Resumo);

            // Com a cobrança desde janeiro, o período do PDF passa a um que existe.
            vm.Venda.Hipoteses.EmJaneiro = true;
            vm.Ir(Pagina.UmaVenda);
            vm.IrAPagina(Pagina.Precos);
            Palco.Assentar();
            Assert.Equal("2027", vm.Precos.PeriodoDoPdf);

            vm.Precos.TerminarEm90 = true;
            Palco.Assentar();
            Assert.Contains(vm.Precos.Quadro!.Linhas, l => l.Titulo == "sobra muda");
            Assert.Contains("sobra muda em 2033", vm.Precos.Csv(), StringComparison.Ordinal);
        });
    }
}
