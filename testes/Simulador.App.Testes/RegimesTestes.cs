using System.Windows.Threading;
using Simulador.App.Telas;
using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.App.Testes;

/// <summary>A página "Regimes ano a ano" na janela de verdade.</summary>
public sealed class RegimesTestes
{
    private static void Calculada(JanelaVM vm)
    {
        // A conta volta para a linha da janela: a fila precisa andar até ela terminar.
        while (!vm.Regimes.Conta.IsCompleted)
        {
            var quadro = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () => quadro.Continue = false);
            Dispatcher.PushFrame(quadro);
        }
        vm.Regimes.Conta.GetAwaiter().GetResult();
        Palco.Assentar();
    }

    private static void NaLoja(JanelaVM vm)
    {
        vm.Arquivo.Abrir(Exemplo.Loja);
        vm.IrAPagina(Pagina.Regimes);
        Calculada(vm);
    }

    private static void Responder(JanelaVM vm)
    {
        (vm.Empresa.AnexoParaComparar, vm.Empresa.ReceitaParaComparar) = (1, "1.200.000,00");
        Calculada(vm);
    }

    private static IReadOnlyList<string> Principal(JanelaVM vm, string regime) =>
        vm.Regimes.Quadros[0].Linhas.Single(l => l.Titulo.StartsWith(regime, StringComparison.Ordinal)).Celulas;

    [Fact]
    public void Sem_Anexo_e_receita_o_Simples_fica_por_responder() => Palco.Abrir(1280, (vm, _) =>
    {
        NaLoja(vm);

        Assert.All(Principal(vm, "Simples dentro"), c => Assert.Equal("falta responder", c));
        Assert.True(vm.Regimes.PedeSimples);
        Assert.True(vm.Regimes.TemSugestao);
        Assert.Null(vm.Empresa.Dados!.SimplesParaComparar);
    });

    [Fact]
    public void Respondidos_o_Anexo_e_a_receita_o_Simples_aparece_e_vai_para_a_empresa() => Palco.Abrir(1280, (vm, _) =>
    {
        NaLoja(vm);

        Responder(vm);

        Assert.Equal("4.324,25", Principal(vm, "Simples dentro")[0]);
        Assert.Equal("não se aplica", Principal(vm, "Simples por fora")[0]);
        Assert.Equal(1_200_000m, vm.Empresa.Dados!.SimplesParaComparar!.Receita12Meses);
        Assert.True(vm.Empresa.TemMudancas);
        Assert.Contains(vm.Regimes.Quadros[0].Linhas, l => l.Titulo == "Lucro Presumido (o de hoje)");
    });

    private static IReadOnlyList<string> Linha(JanelaVM vm, string quadro, string regime) =>
        vm.Regimes.Quadros.Single(q => q.Titulo.StartsWith(quadro, StringComparison.Ordinal)).Linhas
            .Single(l => l.Titulo.StartsWith(regime, StringComparison.Ordinal)).Celulas;

    [Fact]
    public void Lucro_e_folha_respondidos_completam_as_contas_e_vao_para_a_empresa() => Palco.Abrir(1280, (vm, _) =>
    {
        NaLoja(vm);
        Assert.All(Linha(vm, "IRPJ e CSLL", "Lucro Real"), c => Assert.Equal("falta responder", c));

        (vm.Empresa.LucroAnual, vm.Empresa.FolhaAnual, vm.Empresa.ProLaboreAnual) = ("600.000,00", "130.000,00", "24.000,00");
        (vm.Empresa.RatFap, vm.Empresa.Terceiros) = ("2", "5,8");
        Calculada(vm);

        Assert.Equal("2.280,00", Linha(vm, "IRPJ e CSLL", "Lucro Presumido")[0]);
        Assert.All(Linha(vm, "Total destas contas", "Lucro Real"), c => Assert.NotEqual("falta responder", c));
        Assert.Equal((600_000m, RegimeVendedor.LucroPresumido), (vm.Empresa.Dados!.Encargos!.LucroAnual!.Value, vm.Empresa.Dados.Encargos.RegimeDoLucro!.Value));
    });

    [Fact]
    public void Em_outro_regime_o_lucro_e_pedido_de_novo() => Palco.Abrir(1280, (vm, _) =>
    {
        NaLoja(vm);
        vm.Empresa.LucroAnual = "600.000,00";
        Calculada(vm);

        vm.Empresa.Regime = RegimeVendedor.LucroReal;
        Calculada(vm);

        Assert.Equal("", vm.Empresa.LucroAnual);
        Assert.Equal(RegimeVendedor.LucroPresumido, vm.Empresa.Dados!.Encargos!.RegimeDoLucro);
    });

    [Fact]
    public void A_venda_de_servico_pede_a_atividade_e_a_resposta_vai_para_o_grupo() => Palco.Abrir(1280, (vm, _) =>
    {
        NaLoja(vm);
        var venda = vm.Empresa.Dados!.Grupos.First(g => g.Area == Area.Vendas);
        Assert.False(vm.Regimes.PedePresuncoes);

        vm.Empresa.Vendas.Escolhido = vm.Empresa.Vendas.Itens.First(i => i.Grupo.Id == venda.Id);
        vm.Empresa.Vendas.Formulario!.Servico = true;
        Calculada(vm);
        var caixa = Assert.Single(vm.Empresa.Presuncoes);
        caixa.Resposta = (int)Presuncao.Carga + 1;
        Calculada(vm);

        Assert.Equal(Presuncao.Carga, vm.Empresa.Dados!.Grupos.Single(g => g.Id == venda.Id).Presuncao);
    });

    [Theory]
    [InlineData(null, "Sem resposta")]
    [InlineData(AtividadeDoServico.Carga, "Como antes: transporte de carga")]
    [InlineData(AtividadeDoServico.Hospitalar, "Como antes: hospitalar")]
    public void A_caixa_da_venda_diz_a_resposta_antiga_que_a_conta_usa(AtividadeDoServico? antiga, string opcao)
    {
        var venda = new Grupo("s", "Frete", Area.Vendas, new Operacao { Tipo = TipoOperacao.Servico, Valor = 1000, Vendedor = RegimeVendedor.LucroPresumido, Comprador = TipoComprador.LucroReal, Origem = "SP", Destino = "SP", Hoje = new() });

        var caixa = new PresuncaoDaVendaVM(venda, antiga, (_, _) => { });

        Assert.Equal((0, opcao), (caixa.Resposta, caixa.Opcoes[0].Nome));
    }

    [Fact]
    public void Desfazer_na_pagina_tira_a_resposta() => Palco.Abrir(1280, (vm, _) =>
    {
        NaLoja(vm);
        Responder(vm);

        // Só o que foi respondido: desfazer mais fecharia a empresa.
        while (vm.PodeDesfazer && vm.Empresa.Dados!.SimplesParaComparar is not null)
        {
            vm.Desfazer();
        }
        Calculada(vm);

        Assert.Null(vm.Empresa.Dados!.SimplesParaComparar);
        Assert.All(Principal(vm, "Simples dentro"), c => Assert.Equal("falta responder", c));
    });

    [Fact]
    public void Abrir_a_pagina_nao_muda_os_numeros_da_tela_normal() => Palco.Abrir(1280, (vm, _) =>
    {
        vm.Arquivo.Abrir(Exemplo.Loja);
        vm.IrAPagina(Pagina.VisaoGeral);
        Palco.Assentar();
        var antes = (vm.Resposta, vm.Empresa.Contas);

        vm.IrAPagina(Pagina.Regimes);
        Calculada(vm);
        vm.IrAPagina(Pagina.VisaoGeral);
        Palco.Assentar();

        Assert.Equal(antes, (vm.Resposta, vm.Empresa.Contas));
    });

    [Fact]
    public void Sem_empresa_a_pagina_diz_o_que_fazer() => Palco.Abrir(1280, (vm, _) =>
    {
        vm.IrAPagina(Pagina.Regimes);
        Calculada(vm);

        Assert.StartsWith("Nenhuma empresa aberta.", vm.Regimes.Mensagem, StringComparison.Ordinal);
        Assert.Empty(vm.Regimes.Quadros);
    });

    private static DadosDaEmpresa Oficina() => new()
    {
        Nome = "Oficina",
        Regime = RegimeVendedor.LucroPresumido,
        Uf = "SP",
        Grupos =
        [
            new Grupo("efd:v:servicos", "Serviços prestados", Area.Vendas, new Operacao
            {
                Tipo = TipoOperacao.Servico,
                Valor = 10_000,
                Vendedor = RegimeVendedor.LucroPresumido,
                Comprador = TipoComprador.ConsumidorFinal,
                Origem = "SP",
                Destino = "SP",
                Hoje = new() { Iss = 5 },
            }) { Origem = OrigemDoDado.Lido },
        ],
    };

    [Fact]
    public void Servico_pequeno_pergunta_a_profissao_e_sem_ela_regulamentada_usa_16() => Palco.Abrir(1280, (vm, _) =>
    {
        // Arrange
        vm.Empresa.Importar(Oficina(), atualizar: false, faltam: 0);
        vm.IrAPagina(Pagina.Regimes);
        Calculada(vm);
        Assert.True(vm.Regimes.PedeProfissao);

        // Act
        vm.Empresa.Profissao = 2;
        Calculada(vm);

        // Assert
        Assert.Equal("528,00", Linha(vm, "IRPJ e CSLL", "Lucro Presumido")[0]);
        Assert.False(vm.Empresa.Dados!.Encargos!.ProfissaoRegulamentada);
    });

    [Fact]
    public void Reimportar_o_SPED_mantem_a_atividade_respondida() => Palco.Abrir(1280, (vm, _) =>
    {
        // Arrange
        vm.Empresa.Importar(Oficina(), atualizar: false, faltam: 0);
        vm.IrAPagina(Pagina.Regimes);
        Calculada(vm);
        vm.Empresa.Presuncoes[0].Resposta = (int)Presuncao.Carga + 1;
        Calculada(vm);

        // Act
        vm.Empresa.Importar(Oficina(), atualizar: true, faltam: 0);

        // Assert
        Assert.Equal(Presuncao.Carga, Assert.Single(vm.Empresa.Dados!.Grupos).Presuncao);
    });
}
