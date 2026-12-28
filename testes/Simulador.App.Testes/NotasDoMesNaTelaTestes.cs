using System.Diagnostics;
using System.IO;
using System.Windows.Controls;
using Simulador.App.Telas;
using Simulador.Empresa;
using Simulador.Testes.Notas;

namespace Simulador.App.Testes;

/// <summary>A pasta de notas somada no mês, pela página Importar.</summary>
public sealed class NotasDoMesNaTelaTestes : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("simulador-").FullName;

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private static void Esperar(Func<bool> pronto)
    {
        var relogio = Stopwatch.StartNew();
        while (!pronto())
        {
            Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(30), "A leitura não terminou.");
            Palco.Assentar();
        }
        Palco.Assentar();
    }

    private void Gravar(string nome, int numero, string cfop = "5102") =>
        File.WriteAllText(Path.Combine(_pasta, nome), XmlDeTeste.Nota(XmlDeTeste.Item(cfop: cfop), chave: XmlDeTeste.Chave[..^4] + numero.ToString("0000", System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void A_planilha_de_notas_entra_pelo_Importar_com_a_empresa_aberta()
    {
        // Arrange
        var planilha = Path.Combine(_pasta, "notas.csv");
        File.WriteAllText(planilha, "Número;CFOP;Produto;NCM;Valor\n1;5102;Panela;73239300;600,00\n2;1202;Panela;73239300;100,00\n");

        Palco.Abrir(1280, (vm, janela) =>
        {
            vm.Empresa.Importar(new DadosDaEmpresa { Nome = "Loja", Uf = "SP", Regime = Simulador.Motor.RegimeVendedor.LucroPresumido, Grupos = [] }, atualizar: false, faltam: 0);
            vm.IrAPagina(Pagina.Importar);

            // Act
            _ = vm.Importar.LerPlanilhaDeNotas(() => File.OpenRead(planilha));
            Esperar(() => vm.Importar.Conferindo);

            // Assert
            Assert.Equal(("Planilha de notas", "2 notas"), (vm.Importar.Cartoes[0].Titulo, vm.Importar.Cartoes[0].Arquivo));
            vm.Importar.Usar();
            Assert.Equal(500m, vm.Empresa.Contas!.Hoje.Vendas);
        });
    }

    [Fact]
    public void Sem_empresa_aberta_a_planilha_de_notas_pede_a_empresa() => Palco.Abrir(1280, (vm, janela) =>
    {
        // Arrange
        vm.IrAPagina(Pagina.Importar);

        // Act
        _ = vm.Importar.LerPlanilhaDeNotas(() => new MemoryStream());
        Esperar(() => vm.Importar.TemErro);

        // Assert
        Assert.Equal("Crie ou abra a empresa antes: a planilha não diz o estado nem o regime dela.", vm.Importar.Erro);
    });

    [Fact]
    public void Soltar_a_pasta_soma_as_notas_e_usar_monta_a_empresa()
    {
        // Arrange
        Gravar("a.xml", 1);
        Gravar("b.xml", 2);
        Gravar("copia-de-b.xml", 2);

        Palco.Abrir(1280, (vm, janela) =>
        {
            // Act
            vm.Arquivo.Soltar([_pasta]);
            Esperar(() => vm.Importar.Conferindo);

            // Assert
            Assert.Equal((Pagina.Importar, "3 notas"), (vm.Pagina, vm.Importar.Cartoes[0].Arquivo));
            Assert.Contains(vm.Importar.Linhas, l => l.Nome == "Panela" && l.Valor == "1.200,00");

            vm.Importar.Usar();
            Assert.Equal((Pagina.VisaoGeral, 1200m), (vm.Pagina, vm.Empresa.Contas!.Hoje.Vendas));
            Assert.All(vm.Empresa.Dados!.Grupos, g => Assert.StartsWith("nfe:", g.Id));
            Assert.Null(vm.Empresa.Dados.Cnpj);
            Assert.Empty(vm.Arquivo.Recentes.Caminhos);
        });
    }

    [Fact]
    public void A_tela_da_empresa_lembra_o_que_foi_suposto_nas_notas()
    {
        // Arrange: a venda é de quem é do Simples, e a compra não diz o regime de quem vendeu.
        const string csosn = "<ICMSSN102><orig>0</orig><CSOSN>102</CSOSN></ICMSSN102>";
        File.WriteAllText(Path.Combine(_pasta, "venda.xml"), XmlDeTeste.Nota(XmlDeTeste.Item(icms: csosn), crt: 1));
        File.WriteAllText(Path.Combine(_pasta, "compra.xml"), XmlDeTeste.Nota(XmlDeTeste.Item(valor: 100, pis: "<PISOutr><CST>99</CST></PISOutr>", cofins: "<COFINSOutr><CST>99</CST></COFINSOutr>"),
            total: 100, chave: XmlDeTeste.Chave[..^4] + "0009", emitente: XmlDeTeste.Fornecedor, destinatario: XmlDeTeste.Matriz, consumidorFinal: 0, indicadorDoDestinatario: 1));

        Palco.Abrir(1280, (vm, janela) =>
        {
            vm.Arquivo.Soltar([_pasta]);
            Esperar(() => vm.Importar.Conferindo);

            // Act
            vm.Importar.Usar();
            bool Visivel(string nome, Pagina pagina)
            {
                vm.IrAPagina(pagina);
                Palco.Assentar();
                return Palco.Dentro<TextBlock>(janela.Conteudo).Any(t => t.Name == nome && t.IsVisible);
            }

            // Assert: a empresa fica na Visão geral, e cada compra, em Compras.
            Assert.True(Visivel("ReceitaSuposta", Pagina.VisaoGeral));
            Assert.True(Visivel("Suposto", Pagina.Compras));
            Assert.Equal("Suposto nas notas, sem você dizer: o regime do fornecedor. Confira.", vm.Empresa.Compras.Escolhido!.Suposto);

            vm.Empresa.Receita12Meses = "900.000,00";
            vm.Empresa.EmDia();
            Assert.False(Visivel("ReceitaSuposta", Pagina.VisaoGeral));
        });
    }

    [Fact]
    public void Juntar_uma_compra_depois_nao_descarta_as_vendas()
    {
        // Arrange
        Gravar("a.xml", 1);
        Gravar("b.xml", 2);
        var compra = Path.Combine(Directory.CreateDirectory(Path.Combine(_pasta, "..", Path.GetFileName(_pasta) + "-c")).FullName, "compra.xml");
        File.WriteAllText(compra, XmlDeTeste.Nota(XmlDeTeste.Item(), chave: XmlDeTeste.Chave[..^4] + "0009", emitente: XmlDeTeste.Fornecedor,
            destinatario: XmlDeTeste.Matriz, consumidorFinal: 0, indicadorDoDestinatario: 1));
        try
        {
            Palco.Abrir(1280, (vm, janela) =>
            {
                vm.Arquivo.Soltar([_pasta]);
                Esperar(() => vm.Importar.Conferindo);

                // Act
                _ = vm.Importar.Ler([compra]);
                Esperar(() => vm.Importar.Cartoes[0].Arquivo == "3 notas");

                // Assert
                Assert.Contains("2 de venda", vm.Importar.Cartoes[0].Resumo);
                Assert.Contains("1 de compra", vm.Importar.Cartoes[0].Resumo);
            });
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(compra)!, recursive: true);
        }
    }

    [Fact]
    public void Varios_XML_soltos_vao_para_Importar_e_atualizar_nao_apaga_o_que_foi_digitado()
    {
        // Arrange
        Gravar("a.xml", 1);
        Gravar("b.xml", 2);

        Palco.Abrir(1280, (vm, janela) =>
        {
            vm.Arquivo.Soltar([Path.Combine(_pasta, "a.xml"), Path.Combine(_pasta, "b.xml")]);
            Esperar(() => vm.Importar.Conferindo);
            vm.Importar.Usar();
            var notas = vm.Empresa.Dados!.Grupos[0];
            var digitado = new Grupo("digitado", "Aluguel da loja", Area.Despesas, notas.Operacao with { Valor = 100 });
            vm.Empresa.Importar(vm.Empresa.Dados with { Grupos = [notas, digitado] }, atualizar: false, faltam: 0);

            // Act
            vm.IrAPagina(Pagina.Importar);
            _ = vm.Importar.Ler([_pasta]);
            Esperar(() => vm.Importar.Conferindo && vm.Importar.PodeAtualizar);
            vm.Importar.Atualizar = true;
            vm.Importar.Usar();

            // Assert
            Assert.Single(vm.Empresa.Dados!.Grupos, g => g.Id == "digitado");
            Assert.Single(vm.Empresa.Dados.Grupos, g => g.Id == notas.Id);
        });
    }
}
