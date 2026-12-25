using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Controls;
using System.Windows.Input;
using Simulador.App.Base;
using Simulador.App.Telas;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Testes;

public sealed class HistoricoTestes
{
    private static readonly DateTimeOffset Inicio = new(2026, 12, 25, 14, 0, 0, TimeSpan.FromHours(-3));

    private DateTimeOffset _agora = Inicio;

    private JanelaVM Nova() => new(TabelasEmbutidas.Carregar(), relogio: () => _agora);

    private static string Exemplos([CallerFilePath] string aqui = "") => Path.Combine(Path.GetDirectoryName(aqui)!, "..", "..", "exemplos");

    private static string Ler(string exemplo) => File.ReadAllText(Path.Combine(Exemplos(), exemplo + ".json"));

    private static void Digitar(JanelaVM vm, string valor)
    {
        vm.Venda.Formulario.Valor = valor;
        vm.Venda.EmDia();
    }

    [Fact]
    public void Teclas_seguidas_no_mesmo_campo_contam_uma_vez()
    {
        var h = new Historico<string>();
        h.Guardar("a", "", Inicio);
        h.Guardar("b", "Valor", Inicio.AddSeconds(10));
        h.Guardar("c", "Valor", Inicio.AddSeconds(10.4));
        h.Guardar("d", "Valor", Inicio.AddSeconds(11.6));
        Assert.Equal("c", h.Desfazer());
        Assert.Equal("a", h.Desfazer());
        Assert.Null(h.Desfazer());
        Assert.Equal("c", h.Refazer());
        Assert.Equal("d", h.Refazer());
        Assert.Null(h.Refazer());
    }

    [Fact]
    public void Campos_diferentes_nao_se_juntam()
    {
        var h = new Historico<string>();
        h.Guardar("a", "", Inicio);
        h.Guardar("b", "Valor", Inicio.AddSeconds(10));
        h.Guardar("c", "Frete", Inicio.AddSeconds(10.1));
        h.Guardar("d", "", Inicio.AddSeconds(10.2));
        h.Guardar("e", "", Inicio.AddSeconds(10.3));
        Assert.Equal("d c b a", string.Join(' ', h.Desfazer(), h.Desfazer(), h.Desfazer(), h.Desfazer()));
    }

    [Fact]
    public void Cento_e_uma_mudancas_guardam_cem()
    {
        var h = new Historico<string>();
        for (var i = 0; i <= 101; i++)
        {
            h.Guardar($"{i}", "", Inicio.AddSeconds(i));
        }
        var voltas = 0;
        string? ultimo = null;
        while (h.Desfazer() is { } estado)
        {
            (ultimo, voltas) = (estado, voltas + 1);
        }
        Assert.Equal((100, "1"), (voltas, ultimo));
    }

    [Fact]
    public void Mudanca_nova_apaga_o_refazer()
    {
        var h = new Historico<string>();
        h.Guardar("a", "", Inicio);
        h.Guardar("b", "Valor", Inicio.AddSeconds(10));
        h.Guardar("c", "Valor", Inicio.AddSeconds(20));
        Assert.Equal("b", h.Desfazer());
        Assert.True(h.PodeRefazer);
        h.Guardar("d", "Valor", Inicio.AddSeconds(20.2));
        Assert.False(h.PodeRefazer);
        // Desfazer fecha a mudança: digitar de novo no campo é outra, mesmo que logo em seguida.
        Assert.Equal("b", h.Desfazer());
    }

    [Fact]
    public void O_mesmo_estado_nao_conta()
    {
        var h = new Historico<string>();
        h.Guardar("a", "", Inicio);
        h.Guardar("a", "", Inicio.AddSeconds(5));
        Assert.False(h.PodeDesfazer);
    }

    /// <summary>O Ctrl+Z de dentro do campo devolve o texto antigo. Para a simulação, isso também é desfazer.</summary>
    [Fact]
    public void Voltar_o_texto_do_campo_desfaz_a_mudanca()
    {
        var h = new Historico<string>();
        h.Guardar("a", "", Inicio);
        h.Guardar("b", "Valor", Inicio.AddSeconds(10));
        h.Guardar("a", "Valor", Inicio.AddSeconds(20));
        Assert.False(h.PodeDesfazer);
        Assert.Equal("b", h.Refazer());
    }

    /// <summary>A conta é refeita a cada tecla que faz sentido, mas digitar um valor é uma mudança só.</summary>
    [Fact]
    public void Digitar_um_valor_e_uma_mudanca_so()
    {
        var vm = Nova();
        foreach (var texto in new[] { "2", "25", "250", "2500" })
        {
            _agora = _agora.AddSeconds(0.3);
            Digitar(vm, texto);
        }
        vm.Arquivo.Desfazer();
        Assert.Equal("1.000,00", vm.Venda.Formulario.Valor);
        Assert.False(vm.Arquivo.PodeDesfazer);
        vm.Arquivo.Refazer();
        Assert.Equal("2.500,00", vm.Venda.Formulario.Valor);
    }

    /// <summary>Voltar a uma venda não pode criar outra mudança: apagaria o refazer.</summary>
    [Fact]
    public void Todo_exemplo_se_desfaz_e_se_refaz()
    {
        var vm = Nova();
        var salvos = new List<string> { vm.Venda.ParaSalvar() };
        foreach (var arquivo in Directory.GetFiles(Exemplos(), "*.json").Order())
        {
            Assert.True(vm.Arquivo.Carregar(File.ReadAllText(arquivo), arquivo));
            salvos.Add(vm.Venda.ParaSalvar());
        }
        for (var i = salvos.Count - 2; i >= 0; i--)
        {
            vm.Arquivo.Desfazer();
            Assert.Equal(salvos[i], vm.Venda.ParaSalvar());
        }
        for (var i = 1; i < salvos.Count; i++)
        {
            vm.Arquivo.Refazer();
            Assert.Equal(salvos[i], vm.Venda.ParaSalvar());
        }
        Assert.False(vm.Arquivo.PodeRefazer);
    }

    [Fact]
    public void Desfazer_volta_a_venda_e_refazer_traz_de_novo()
    {
        var vm = Nova();
        Assert.False(vm.Arquivo.PodeDesfazer);
        Digitar(vm, "2.000,00");
        _agora = _agora.AddSeconds(5);
        vm.Venda.Hipoteses.SegurarPreco = true;
        vm.Venda.EmDia();
        vm.Arquivo.Desfazer();
        Assert.True(vm.Venda.Hipoteses.RepassarTudo);
        Assert.Equal("2.000,00", vm.Venda.Formulario.Valor);
        vm.Arquivo.Desfazer();
        Assert.Equal("1.000,00", vm.Venda.Formulario.Valor);
        Assert.Contains("1.002,78", vm.Venda.Resposta);
        Assert.False(vm.Arquivo.PodeDesfazer);
        vm.Arquivo.Refazer();
        Assert.Equal("2.000,00", vm.Venda.Formulario.Valor);
        Assert.True(vm.Arquivo.PodeRefazer);
    }

    /// <summary>Quem aperta Ctrl+Z logo depois de digitar desfaz o que digitou, e não a mudança de antes.</summary>
    [Fact]
    public void Desfazer_alcanca_o_que_ainda_nao_foi_calculado()
    {
        var vm = Nova();
        vm.Venda.Formulario.Valor = "2.000,00";
        Assert.True(vm.Arquivo.PodeDesfazer);
        vm.Arquivo.Desfazer();
        Assert.Equal("1.000,00", vm.Venda.Formulario.Valor);
    }

    [Fact]
    public void Valor_com_erro_nao_entra()
    {
        var vm = Nova();
        Digitar(vm, "2.000,00");
        _agora = _agora.AddSeconds(5);
        Digitar(vm, "mil");
        Assert.True(vm.Venda.Desatualizado);
        vm.Arquivo.Desfazer();
        Assert.False(vm.Venda.Desatualizado);
        Assert.Equal("2.000,00", vm.Venda.Formulario.Valor);
        vm.Arquivo.Desfazer();
        Assert.Equal("1.000,00", vm.Venda.Formulario.Valor);
    }

    /// <summary>O erro no meio não emenda uma mudança na outra.</summary>
    [Fact]
    public void Corrigir_um_erro_e_outra_mudanca()
    {
        var vm = Nova();
        Digitar(vm, "2.000,00");
        _agora = _agora.AddSeconds(5);
        Digitar(vm, "3.000,00x");
        _agora = _agora.AddSeconds(0.4);
        Digitar(vm, "3.000,00");
        vm.Arquivo.Desfazer();
        Assert.Equal("2.000,00", vm.Venda.Formulario.Valor);
    }

    [Fact]
    public void Periodo_pagina_e_aba_nao_entram()
    {
        var vm = Nova();
        vm.Venda.Periodo = "2033";
        vm.Ir(Pagina.Tabelas);
        vm.Venda.Aba = Aba.Conta;
        Assert.False(vm.Arquivo.PodeDesfazer);
    }

    [Fact]
    public void Abrir_arquivo_tambem_se_desfaz()
    {
        var vm = Nova();
        Assert.True(vm.Arquivo.Carregar(Ler("servico"), @"C:\vendas\Serviço.json"));
        Assert.Equal((@"C:\vendas\Serviço.json", false), (vm.Arquivo.Caminho, vm.Arquivo.TemMudancas));
        _agora = _agora.AddSeconds(5);
        Digitar(vm, "3.000,00");
        Assert.True(vm.Arquivo.TemMudancas);
        _agora = _agora.AddSeconds(5);
        Assert.True(vm.Arquivo.Carregar(Ler("arroz"), @"C:\vendas\Arroz.json"));
        Assert.False(vm.Arquivo.TemMudancas);
        vm.Arquivo.Desfazer();
        Assert.Equal((@"C:\vendas\Serviço.json", true), (vm.Arquivo.Caminho, vm.Arquivo.TemMudancas));
        Assert.Equal("3.000,00", vm.Venda.Formulario.Valor);
        vm.Arquivo.Desfazer();
        Assert.Equal((@"C:\vendas\Serviço.json", false), (vm.Arquivo.Caminho, vm.Arquivo.TemMudancas));
        vm.Arquivo.Desfazer();
        Assert.Equal((null, false), (vm.Arquivo.Caminho, vm.Arquivo.TemMudancas));
    }

    [Fact]
    public void Arquivo_estragado_mantem_a_venda_e_diz()
    {
        var vm = Nova();
        Digitar(vm, "2.000,00");
        Assert.False(vm.Arquivo.Carregar("{ isto não é uma simulação", "x.json"));
        Assert.Equal(ArquivoDeCaso.NaoAbriu, vm.Arquivo.Recado);
        Assert.Null(vm.Arquivo.Caminho);
        Assert.Equal("2.000,00", vm.Venda.Formulario.Valor);
        Digitar(vm, "2.000,01");
        Assert.Equal("", vm.Arquivo.Recado);
    }

    [Fact]
    public void Teclas_e_botoes_desfazem_na_janela() => Palco.Abrir(1280, (vm, janela) =>
    {
        var (desfazer, refazer) = (janela.BotaoDesfazer, janela.BotaoRefazer);
        Assert.Equal((false, false), (desfazer.IsEnabled, refazer.IsEnabled));
        vm.Venda.Hipoteses.SegurarPreco = true;
        vm.Venda.EmDia();
        Palco.Assentar();
        Assert.Equal((true, false), (desfazer.IsEnabled, refazer.IsEnabled));
        Assert.Equal("Alterações não salvas", vm.Arquivo.Situacao);
        ApplicationCommands.Undo.Execute(null, janela);
        Palco.Assentar();
        Assert.True(vm.Venda.Hipoteses.RepassarTudo);
        Assert.Equal((false, true), (desfazer.IsEnabled, refazer.IsEnabled));
        Assert.Equal("", vm.Arquivo.Situacao);
        refazer.RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert.True(vm.Venda.Hipoteses.SegurarPreco);
    });

    /// <summary>Dentro de um campo que a pessoa está digitando, Ctrl+Z desfaz o texto do campo.</summary>
    [Fact]
    public void Dentro_do_campo_o_texto_vem_primeiro() => Palco.Abrir(1280, (vm, janela) =>
    {
        vm.Venda.Hipoteses.SegurarPreco = true;
        vm.Venda.EmDia();
        var campo = Palco.Dentro<TextBox>(janela.Conteudo).First(t => t.Text == "1.000,00");
        campo.Focus();
        campo.SelectAll();
        campo.SelectedText = "2.000,00";
        Palco.Assentar();
        Assert.Equal("2.000,00", vm.Venda.Formulario.Valor);
        ApplicationCommands.Undo.Execute(null, campo);
        Assert.Equal("1.000,00", vm.Venda.Formulario.Valor);
        Assert.True(vm.Venda.Hipoteses.SegurarPreco);
        vm.Venda.EmDia();
        ApplicationCommands.Undo.Execute(null, campo);
        Assert.True(vm.Venda.Hipoteses.RepassarTudo);
    });
}
