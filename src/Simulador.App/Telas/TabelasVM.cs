using System.Globalization;
using Simulador.App.Base;
using Simulador.Motor;
using Simulador.Parametros;
using Simulador.Relatorio;

namespace Simulador.App.Telas;

/// <summary>A página Tabelas: todo número da lei que o programa usa.</summary>
public sealed class TabelasVM(TabelasEmbutidas tabelas) : Observavel
{
    public const string Versoes = "https://github.com/ixdarlan/simulador-reforma-tributaria/releases";

    private string _busca = "";

    public string Busca
    {
        get => _busca;
        set
        {
            if (Mudar(ref _busca, value))
            {
                Avisar(nameof(Parametros));
                Avisar(nameof(NadaAchado));
            }
        }
    }

    public IReadOnlyList<ParametroNaTela> Parametros => [.. tabelas.Todos.Select(p => new ParametroNaTela(p)).Where(p => p.Contem(Busca))];

    /// <summary>O que dizer quando a busca não acha nada. Vazio quando acha.</summary>
    public string NadaAchado => Parametros.Count > 0 ? "" : $"Não achei \"{Busca.Trim()}\" nas tabelas. Tente o nome do imposto, a sigla do estado ou o número da lei.";

    public DateOnly Data => DateOnly.ParseExact(tabelas.Versao, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public string Rotulo => Rotular(Data, DateOnly.FromDateTime(DateTime.Today));

    /// <summary>Mais de 90 dias: a lei pode ter mudado.</summary>
    public bool Antigas => Venceram(Data, DateOnly.FromDateTime(DateTime.Today));

    public static string Rotular(DateOnly versao, DateOnly hoje) => $"Tabelas de {FormatoBr.Data(versao)}{(Venceram(versao, hoje) ? ": procure versão nova" : "")}";

    private static bool Venceram(DateOnly versao, DateOnly hoje) => hoje.DayNumber - versao.DayNumber > 90;
}

/// <summary>Um valor da lei, como aparece na página Tabelas.</summary>
public sealed record ParametroNaTela(ParametroListado Origem)
{
    private static readonly Dictionary<string, string> Nomes = new()
    {
        ["cbs"] = "CBS",
        ["ibsEstado"] = "IBS do estado",
        ["ibsMunicipio"] = "IBS do município",
        ["fatorIcmsIss"] = "ICMS e ISS que restam",
        ["parteDoIbs"] = "Parte do IBS cobrada",
        ["rateioEstado"] = "Parte do estado no IBS",
        ["rateioTotal"] = "Estado e município no IBS",
        ["redutorDoGoverno"] = "Redutor na venda ao governo",
        ["pis"] = "PIS",
        ["cofins"] = "Cofins",
        ["icms"] = "ICMS",
        ["fcp"] = "FCP",
        ["interestadual"] = "ICMS entre estados",
        ["cenario"] = "Cenário",
        ["seletivo"] = "Seletivo",
    };

    private static readonly Dictionary<string, string> Detalhes = new()
    {
        ["real"] = "no Lucro Real",
        ["presumido"] = "no Lucro Presumido",
        ["realCorte"] = "no Lucro Real, zero com corte",
        ["presumidoCorte"] = "no Presumido, zero com corte",
        ["zero"] = "alíquota zero",
        ["creditoBebidaDoSimples"] = "crédito de bebida fria comprada do Simples",
        ["geral"] = "geral",
        ["reduzida"] = "para Norte, Nordeste, Centro-Oeste e ES",
        ["importado"] = "de produto importado",
        ["aereo"] = "frete aéreo",
        ["cgibs"] = "27,91%",
        ["teto"] = "26,5%",
        ["mantida"] = "29,2%",
        ["ibs"] = "IBS",
        ["cbs"] = "CBS",
        ["cachaca"] = "cachaça",
    };

    private static readonly Dictionary<string, string> Encargos = new()
    {
        ["irpj"] = "IRPJ",
        ["adicionalIrpj"] = "Adicional de IRPJ",
        ["limiteDoAdicional"] = "Limite do adicional de IRPJ, por mês",
        ["csll"] = "CSLL",
        ["presumidoIrpjMercadoria"] = "Presunção do IRPJ, mercadoria",
        ["presumidoCsllMercadoria"] = "Presunção da CSLL, mercadoria",
        ["presumidoIrpjServico"] = "Presunção do IRPJ, serviço",
        ["presumidoCsllServico"] = "Presunção da CSLL, serviço",
        ["presumidoIrpjServicoPequeno"] = "Presunção do IRPJ, serviço de pequeno porte",
        ["presumidoIrpjCarga"] = "Presunção do IRPJ, transporte de carga",
        ["presumidoCsllCarga"] = "Presunção da CSLL, transporte de carga",
        ["presumidoIrpjPassageiros"] = "Presunção do IRPJ, passageiros",
        ["presumidoCsllPassageiros"] = "Presunção da CSLL, passageiros",
        ["presumidoIrpjHospitalar"] = "Presunção do IRPJ, hospitalar",
        ["presumidoCsllHospitalar"] = "Presunção da CSLL, hospitalar",
        ["presumidoIrpjCombustivel"] = "Presunção do IRPJ, combustível para consumo",
        ["presumidoCsllCombustivel"] = "Presunção da CSLL, combustível para consumo",
        ["presumidoIrpjConstrucao"] = "Presunção do IRPJ, construção com materiais",
        ["presumidoCsllConstrucao"] = "Presunção da CSLL, construção com materiais",
        ["limiteDoAcrescimo"] = "Limite do acréscimo na presunção, por ano",
        ["acrescimoIrpj"] = "Acréscimo na presunção do IRPJ",
        ["acrescimoCsll"] = "Acréscimo na presunção da CSLL",
        ["patronal"] = "Contribuição patronal",
    };

    public string Assunto => Origem.Assunto;

    public string Id => Origem.Id;

    /// <summary>"ICMS, SP" no lugar de "icms.SP". O ano não entra: a vigência está ao lado.</summary>
    public string Nome
    {
        get
        {
            var partes = Id.Split('.');
            if (partes is ["simples", var anexo, var faixa, _])
            {
                return $"Anexo {anexo}, faixa {faixa}";
            }
            if (partes is ["encargos", var qual, _])
            {
                return Encargos[qual];
            }
            return string.Join(", ", partes.Skip(1).Where(p => !char.IsAsciiDigit(p[0])).Select(p => Detalhes.GetValueOrDefault(p, p.Replace('-', ' '))).Prepend(Nomes.GetValueOrDefault(partes[0], partes[0])));
        }
    }

    public string Valor => Origem.Unidade == Operando.Porcentagem ? FormatoBr.Porcento(Origem.Valor)
        : Origem.Unidade == "R$" ? FormatoBr.Reais(Origem.Valor)
        : $"{FormatoBr.Numero(Origem.Valor)} {Origem.Unidade}";

    public string Vigencia => $"{FormatoBr.Data(Origem.De)} a {FormatoBr.Data(Origem.Ate)}";

    public Situacao Situacao => Origem.Situacao;

    public string NomeDaSituacao => Situacao.Nome();

    public string Regra => Origem.Regra;

    public IReadOnlyList<Fonte> Fontes => Origem.Fontes;

    /// <summary>O que o leitor de tela diz.</summary>
    public override string ToString() => $"{Nome}: {Valor}, de {Vigencia}, {NomeDaSituacao}";

    public bool Contem(string texto) => texto.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(p =>
        $"{Assunto} {Nome} {Regra} {NomeDaSituacao} {Valor} {string.Join(' ', Fontes.Select(f => f.Norma))}".Contains(p, StringComparison.CurrentCultureIgnoreCase));
}
