using Simulador.Parametros;

namespace Simulador.Sped;

/// <summary>O que o programa faz com uma conta. Balanço é o que não entra em página nenhuma, como caixa e capital.</summary>
public enum Papel
{
    VendaDeProduto, VendaDeMercadoria, VendaDeServico, VendaDeAluguel, Devolucao, IcmsDaVenda, PisCofinsDaVenda, IssDaVenda,
    CustoDeMercadoria, CustoDeProducao, Despesa, ServicosDeTerceiros, Pessoal, Fora, Lucro, Pergunta,
    Clientes, Fornecedores, IcmsARecuperar, PisCofinsARecuperar, Estoque, Bem, Depreciacao, Balanco,
}

public enum ComoSoube { Codigo, Nome, Ninguem }

public enum TipoDeCompra { Servico, Energia, Agua, Telefone, Aluguel, Material, Frete }

public sealed record PapelDaConta(Papel Papel, TipoDeCompra? Compra, string? Motivo, ComoSoube Como);

/// <summary>De qual conta para qual área: primeiro pelo código oficial, depois pelo nome. Nome vago vira pergunta, e não chute.</summary>
public sealed class ClassificadorDeContas
{
    private const string Resultado = "04", Credito = "credito";
    private const string Acentos = "áàâãäéèêëíìîïóòôõöúùûüçñ", Letras = "aaaaaeeeeiiiiooooouuuucn";

    private readonly Dictionary<string, ContaReferencial> _contas;
    private readonly IReadOnlyList<NomeDeConta> _nomes;

    public ClassificadorDeContas(PlanoReferencial plano)
    {
        _contas = plano.Contas.ToDictionary(c => SoNumeros(c.Codigo));
        _nomes = plano.Nomes;
    }

    public PapelDaConta Classificar(ContaDaEcd conta)
    {
        var deResultado = conta.Natureza == Resultado || conta.Resultado != 0;
        if (conta.Referencial is { } codigo)
        {
            // O código existe, mas não é de nenhuma área: no balanço, não interessa. No resultado, alguém precisa dizer.
            return _contas.TryGetValue(SoNumeros(codigo), out var oficial) ? De(oficial, oficial.Compra, ComoSoube.Codigo)
                : new(deResultado ? Papel.Pergunta : Papel.Balanco, null, null, ComoSoube.Codigo);
        }
        if (!deResultado)
        {
            return new(Papel.Balanco, null, null, ComoSoube.Ninguem);
        }
        var nome = " " + SemAcento(conta.Nome);
        var credora = conta.Resultado < 0;
        return _nomes.FirstOrDefault(n => n.Lado == Credito == credora && n.Palavras.Any(p => nome.Contains(" " + p, StringComparison.Ordinal))) is { } achado
            ? De(_contas[SoNumeros(achado.Codigo)], achado.Compra ?? _contas[SoNumeros(achado.Codigo)].Compra, ComoSoube.Nome)
            : new(Papel.Pergunta, null, null, ComoSoube.Ninguem);
    }

    private static PapelDaConta De(ContaReferencial c, string? compra, ComoSoube como) =>
        new(Enum.Parse<Papel>(c.Papel, ignoreCase: true), compra is null ? null : Enum.Parse<TipoDeCompra>(compra, ignoreCase: true), c.Motivo, como);

    private static string SoNumeros(string codigo) => new([.. codigo.Where(char.IsAsciiDigit)]);

    /// <summary>Minúsculas, sem acento, e com um espaço no lugar de cada sinal.</summary>
    private static string SemAcento(string texto) =>
        string.Join(' ', string.Concat(texto.ToLowerInvariant().Select(c => Acentos.IndexOf(c) is >= 0 and var i ? Letras[i] : char.IsAsciiLetterOrDigit(c) ? c : ' '))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
