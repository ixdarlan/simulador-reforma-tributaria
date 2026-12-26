using Simulador.Empresa.Planilha;

namespace Simulador.App.Base;

/// <summary>Que coluna é o quê, na última planilha de cada lista. Só os títulos: nem o nome do arquivo, nem o que há nele.</summary>
public sealed class ColunasLembradas
{
    private const string Arquivo = "colunas.json";
    private readonly PastaDoPrograma _pasta;
    private readonly Preferencias _preferencias;

    public ColunasLembradas(PastaDoPrograma pasta, Preferencias preferencias)
    {
        (_pasta, _preferencias) = (pasta, preferencias);
        preferencias.PropertyChanged += (_, _) =>
        {
            if (!preferencias.GuardarColunas)
            {
                Apagar();
            }
        };
    }

    private sealed record Escolha(IReadOnlyList<string> Titulos, Dictionary<Campo, int> Colunas);

    private sealed record Conteudo(Dictionary<OndeColar, Escolha> Listas);

    /// <summary>Nulo quando os títulos não são exatamente os mesmos.</summary>
    public IReadOnlyDictionary<Campo, int>? Achar(OndeColar onde, IReadOnlyList<string> titulos) =>
        titulos.Count > 0 && Json.Ler<Conteudo>(_pasta.Ler(Arquivo))?.Listas?.GetValueOrDefault(onde) is { Titulos: { } antes, Colunas: { } colunas }
        && antes.SequenceEqual(titulos) && colunas.Values.All(c => c >= 0 && c < titulos.Count) ? colunas : null;

    public void Lembrar(OndeColar onde, IReadOnlyList<string> titulos, Dictionary<Campo, int> colunas)
    {
        if (_preferencias.GuardarColunas)
        {
            var listas = Json.Ler<Conteudo>(_pasta.Ler(Arquivo))?.Listas ?? [];
            listas[onde] = new(titulos, colunas);
            _pasta.Gravar(Arquivo, Json.Escrever(new Conteudo(listas)));
        }
    }

    public void Apagar() => _pasta.Apagar(Arquivo);
}
