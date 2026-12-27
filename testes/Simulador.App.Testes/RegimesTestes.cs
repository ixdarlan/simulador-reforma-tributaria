using System.Windows.Threading;
using Simulador.App.Telas;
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
}
