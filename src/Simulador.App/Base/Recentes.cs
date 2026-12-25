using System.IO;

namespace Simulador.App.Base;

/// <summary>Os últimos arquivos abertos ou salvos. Só o caminho, nunca o conteúdo. Lê sempre da pasta: outra janela pode ter mudado a lista.</summary>
public sealed class Recentes
{
    private const string Arquivo = "recentes.json";
    private const int Limite = 10;
    private readonly PastaDoPrograma _pasta;
    private readonly Preferencias _preferencias;

    public Recentes(PastaDoPrograma pasta, Preferencias preferencias)
    {
        (_pasta, _preferencias) = (pasta, preferencias);
        preferencias.PropertyChanged += (_, _) =>
        {
            if (!preferencias.GuardarRecentes)
            {
                Apagar();
            }
        };
    }

    public IReadOnlyList<string> Caminhos => _preferencias.GuardarRecentes ? Json.Ler<List<string>>(_pasta.Ler(Arquivo)) ?? [] : [];

    public void Lembrar(string caminho)
    {
        if (_preferencias.GuardarRecentes)
        {
            Gravar([caminho, .. Sem(caminho)]);
        }
    }

    public void Tirar(string caminho) => Gravar(Sem(caminho));

    public void Apagar() => _pasta.Apagar(Arquivo);

    private IEnumerable<string> Sem(string caminho) => Caminhos.Where(c => !string.Equals(c, caminho, StringComparison.OrdinalIgnoreCase));

    private void Gravar(IEnumerable<string> caminhos) => _pasta.Gravar(Arquivo, Json.Escrever(caminhos.Take(Limite).ToList()));
}

/// <summary>Uma linha da lista de recentes.</summary>
public sealed class ArquivoRecente(string caminho) : Observavel
{
    private bool _sumiu;

    public string Caminho => caminho;

    public string Nome => Path.GetFileName(caminho);

    public bool Sumiu => _sumiu;

    /// <summary>A pasta, para separar dois arquivos do mesmo nome.</summary>
    public string Detalhe => Sumiu ? "Não está mais nesta pasta. Tirar da lista" : Path.GetFileName(Path.GetDirectoryName(caminho)) ?? "";

    public async Task Conferir()
    {
        if (!await Task.Run(() => File.Exists(caminho)) && Mudar(ref _sumiu, true, nameof(Sumiu)))
        {
            Avisar(nameof(Detalhe));
        }
    }
}
