using System.Globalization;
using Simulador.Motor;

namespace Simulador.Sped;

/// <summary>Lê a ECD: quem é a empresa, o plano de contas e os saldos. Os lançamentos, com os históricos, nem são abertos.</summary>
public static class LeitorDaEcd
{
    /// <summary>Acima disto não é plano de contas de empresa nenhuma, e encheria a memória.</summary>
    private const int MaximoDeContas = 200_000;

    private const decimal LeiauteConhecido = 9;
    private const string Resultado = "04", Sim = "S";
    private const int ScpDaEmpresa = 2;

    private static readonly HashSet<string> Registros = ["0000", "I010", "I050", "I051", "I150", "I155", "I350", "I355"];

    private sealed class Conta(string codigo)
    {
        public string Nome { get; set; } = codigo;
        public string Natureza { get; set; } = "";
        public string? Referencial { get; set; }
        public decimal SaldoInicial { get; set; }
        public decimal Debitos { get; set; }
        public decimal Creditos { get; set; }
        public decimal SaldoFinal { get; set; }
        public decimal Resultado { get; set; }

        /// <summary>O mês do saldo final guardado. A mesma conta aparece uma vez para cada centro de custo.</summary>
        public DateOnly? Mes { get; set; }
        public DateOnly? PrimeiroMes { get; set; }
    }

    public static Ecd Ler(Stream arquivo, IProgress<decimal>? progresso = null, CancellationToken cancelar = default)
    {
        var linhas = new LeitorDeLinhas(arquivo, Registros, progresso, cancelar);
        var contas = new Dictionary<string, Conta>(StringComparer.Ordinal);
        List<Aviso> avisos = [];
        Ecd? ecd = null;
        Conta? doPlano = null;
        var mes = DateOnly.MinValue;
        var temResultado = false;

        Conta De(string codigo)
        {
            if (!contas.TryGetValue(codigo, out var conta))
            {
                if (contas.Count == MaximoDeContas)
                {
                    throw new ErroDoSped("O arquivo tem contas demais para uma empresa só. Ele pode ter sido editado.");
                }
                contas.Add(codigo, conta = new(codigo));
            }
            return conta;
        }

        while (linhas.Proxima())
        {
            if (ecd is null && linhas.Registro != "0000")
            {
                throw new ErroDoSped(ErroDoSped.NaoEhSped);
            }
            switch (linhas.Registro)
            {
                case "0000":
                    ecd = Abertura(linhas, avisos);
                    break;
                case "I010":
                    Livro(linhas, avisos);
                    break;
                case "I050":
                    doPlano = linhas.Campo(4) == "A" ? De(linhas.Campo(6)) : null;
                    if (doPlano is not null)
                    {
                        (doPlano.Natureza, doPlano.Nome) = (linhas.Campo(3).PadLeft(2, '0'), linhas.Campo(8));
                    }
                    break;
                case "I051":
                    // Com centro de custo, a conta tem mais de um código. O primeiro serve para saber a área.
                    if (doPlano is not null && new string([.. linhas.Campo(3).Where(char.IsAsciiDigit)]) is { Length: > 0 } codigo)
                    {
                        doPlano.Referencial ??= codigo;
                    }
                    break;
                case "I150":
                    mes = linhas.Data(2);
                    break;
                case "I155":
                    Saldo(De(linhas.Campo(2)), mes, linhas);
                    break;
                case "I355":
                    temResultado = true;
                    De(linhas.Campo(2)).Resultado += ComSinal(linhas.Valor(4), linhas.Campo(5));
                    break;
            }
        }
        if (ecd is null)
        {
            throw new ErroDoSped(ErroDoSped.NaoEhSped);
        }
        if (ecd.Meses < 12)
        {
            avisos.Add(new("ano-incompleto", $"Este arquivo vai de {Dia(ecd.Inicio)} a {Dia(ecd.Fim)}/{ecd.Fim.Year}. Usei a média de {(ecd.Meses == 1 ? "1 mês" : $"{ecd.Meses} meses")}."));
        }
        if (!temResultado)
        {
            avisos.Add(new("sem-resultado", "Esta ECD não tem o resultado do ano. Preenchi o estoque e os prazos. Vendas e despesas ficam com você."));
        }
        return ecd with
        {
            TemResultado = temResultado,
            Avisos = avisos,
            Contas = [.. contas.Select(c => new ContaDaEcd(c.Key, c.Value.Nome, c.Value.Natureza.Length > 0 ? c.Value.Natureza : c.Value.Resultado != 0 ? Resultado : "",
                c.Value.Referencial, c.Value.SaldoInicial, c.Value.Debitos, c.Value.Creditos, c.Value.SaldoFinal, c.Value.Resultado))],
        };
    }

    private static Ecd Abertura(LeitorDeLinhas l, List<Aviso> avisos)
    {
        if (l.Campo(2) != "LECD")
        {
            throw new ErroDoSped("Este arquivo não é uma ECD.");
        }
        if (l.Campo(17) == $"{ScpDaEmpresa}")
        {
            throw new ErroDoSped("Esta ECD é de uma sociedade em conta de participação. O programa lê só a da empresa.");
        }
        if (l.Campo(19) == Sim || l.Campo(20) == Sim)
        {
            throw new ErroDoSped(l.Campo(19) == Sim
                ? "Esta ECD tem valores em outra moeda. O programa não lê esse caso."
                : "Esta ECD é de um grupo de empresas, e não de uma só. O programa não lê esse caso.");
        }
        var plano = int.TryParse(l.Campo(23), NumberStyles.None, CultureInfo.InvariantCulture, out var codigo) ? codigo : (int?)null;
        if (plano is not (null or 1 or 2))
        {
            throw new ErroDoSped("O programa ainda não conhece o plano de contas de bancos, seguradoras e entidades sem fins lucrativos. Dá para preencher à mão.");
        }
        if (l.Campo(14) == "1")
        {
            avisos.Add(new("substituta", "Esta ECD substitui outra. Tudo certo, é a mais nova que vale."));
        }
        if (l.Campo(22) == "1")
        {
            avisos.Add(new("mudou-o-plano", "A empresa trocou de plano de contas no ano. Confira os valores."));
        }
        var (inicio, fim) = (l.Data(3), l.Data(4));
        return inicio > fim ? throw new ErroDoSped("O período do arquivo termina antes de começar. Ele pode ter sido editado.") : new()
        {
            Nome = l.Campo(5),
            Cnpj = l.Campo(6),
            Uf = l.Campo(7),
            Inicio = inicio,
            Fim = fim,
            PlanoReferencial = plano,
            Contas = [],
            Avisos = avisos,
        };
    }

    private static void Livro(LeitorDeLinhas l, List<Aviso> avisos)
    {
        if (l.Campo(2) is "A" or "Z")
        {
            throw new ErroDoSped("Esta ECD é um livro auxiliar e não tem os saldos. Escolha o livro principal (G, R ou B).");
        }
        if (decimal.TryParse(l.Campo(3), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var versao) && versao > LeiauteConhecido)
        {
            avisos.Add(new("leiaute-novo", $"Versão {l.Campo(3)} do leiaute. Conheço até a 9.00. Li o que reconheci: confira tudo."));
        }
    }

    private static void Saldo(Conta conta, DateOnly mes, LeitorDeLinhas l)
    {
        var (inicial, final) = (ComSinal(l.Valor(4), l.Campo(5)), ComSinal(l.Valor(8), l.Campo(9)));
        conta.Debitos += l.Valor(6);
        conta.Creditos += l.Valor(7);
        conta.SaldoInicial = conta.PrimeiroMes is null || mes < conta.PrimeiroMes ? inicial : mes == conta.PrimeiroMes ? conta.SaldoInicial + inicial : conta.SaldoInicial;
        conta.PrimeiroMes = conta.PrimeiroMes is { } p && p < mes ? p : mes;
        conta.SaldoFinal = conta.Mes is null || mes > conta.Mes ? final : mes == conta.Mes ? conta.SaldoFinal + final : conta.SaldoFinal;
        conta.Mes = conta.Mes is { } u && u > mes ? u : mes;
    }

    private static decimal ComSinal(decimal valor, string sinal) => sinal == "C" ? -valor : valor;

    private static string Dia(DateOnly dia) => dia.ToString("dd'/'MM", CultureInfo.InvariantCulture);
}
