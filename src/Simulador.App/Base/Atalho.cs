namespace Simulador.App.Base;

/// <summary>Uma linha da lista de teclas, em Sobre.</summary>
public sealed record Atalho(string Teclas, string Faz)
{
    public static IReadOnlyList<Atalho> Todos { get; } =
    [
        new("Ctrl+K", "Ir para"),
        new("Ctrl+N", "Nova venda"),
        new("Ctrl+O", "Abrir"),
        new("Ctrl+S", "Salvar"),
        new("Ctrl+Shift+S", "Salvar como"),
        new("Ctrl+E", "Exportar"),
        new("Ctrl+I", "Importar SPED"),
        new("Ctrl+Z, Ctrl+Y", "Desfazer, refazer"),
        new("Ctrl+H", "Hipóteses"),
        new("Ctrl +, Ctrl −, Ctrl 0", "Aumentar, diminuir, voltar a 100%"),
        new("F6, Shift+F6", "Próxima parte da janela, anterior"),
        new("Setas, Home, End", "Trocar o período no gráfico"),
        new("Esc", "Fechar o que abriu por cima"),
        new("F1", "Esta janela"),
    ];
}
