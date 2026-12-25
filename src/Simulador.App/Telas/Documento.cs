using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>O arquivo da simulação aberta e como ela estava quando foi gravada. Sem caminho, ainda não virou arquivo.</summary>
public sealed class Documento(string? caminho = null)
{
    public string? Caminho { get; set; } = caminho;

    public Caso? Salvo { get; set; }
}

/// <summary>O que o Desfazer guarda: a simulação e o arquivo dela. Assim, abrir outro arquivo também se desfaz.</summary>
public sealed record Estado(Caso Caso, Documento Documento);
