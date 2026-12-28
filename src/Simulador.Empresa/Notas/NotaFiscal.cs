namespace Simulador.Empresa.Notas;

/// <summary>
/// O que a conta precisa de uma NF-e. CPF, endereço, e-mail e o nome de quem não tem CNPJ não são lidos (decisão 14). Do CNPJ
/// e da chave de acesso fica só um resumo que não volta atrás, na memória, para achar nota repetida e saber de que lado a
/// empresa está. O nome de quem tem CNPJ fica na memória para o mapa de clientes e fornecedores.
/// </summary>
public sealed record NotaFiscal
{
    public required string Numero { get; init; }
    public required string Serie { get; init; }
    public DateOnly? Emissao { get; init; }

    /// <summary>1 normal, 2 complementar, 3 de ajuste, 4 devolução.</summary>
    public int Finalidade { get; init; } = 1;

    /// <summary>Emitida por quem recebeu a mercadoria, e não por quem a mandou.</summary>
    public bool Entrada { get; init; }

    /// <summary>Código de regime de quem emite: 1 Simples, 2 Simples acima do sublimite, 3 normal, 4 MEI.</summary>
    public required int Crt { get; init; }
    public required string UfDoEmitente { get; init; }

    /// <summary>"EX" quando vai para fora do país.</summary>
    public required string UfDoDestino { get; init; }
    public bool ConsumidorFinal { get; init; }

    /// <summary>Quem emite declara que não tem inscrição no ICMS.</summary>
    public bool EmitenteIsento { get; init; }

    /// <summary>Os totais de IBS e CBS que a nota escreveu. Nulo: a nota não traz o grupo.</summary>
    public TotaisDaReforma? Totais { get; init; }

    /// <summary>A nota traz o redutor das compras de governo.</summary>
    public bool CompraDeGoverno { get; init; }

    /// <summary>Quem recebe tem inscrição no ICMS.</summary>
    public bool Contribuinte { get; init; }

    /// <summary>O total que a nota diz.</summary>
    public required decimal Total { get; init; }

    /// <summary>Emitida no ambiente de teste da Sefaz.</summary>
    public bool DeTeste { get; init; }

    /// <summary>O arquivo traz o protocolo de autorização. O cancelamento posterior não aparece nele.</summary>
    public bool Autorizada { get; init; }
    public required IReadOnlyList<ItemDaNota> Itens { get; init; }

    /// <summary>Igual em duas cópias da mesma nota. Nulo quando não há como saber.</summary>
    public string? Identidade { get; init; }

    /// <summary>Igual na matriz e nas filiais. Nulo em quem não tem CNPJ.</summary>
    public string? Emitente { get; init; }
    public string? Destinatario { get; init; }

    /// <summary>Só de quem tem CNPJ, e só para a tela (decisão 14). Nunca vai para o arquivo salvo nem para o que se exporta.</summary>
    public string? NomeDoEmitente { get; init; }
    public string? NomeDoDestinatario { get; init; }

    /// <summary>O protocolo diz que a Sefaz não aceitou a nota.</summary>
    public bool Recusada { get; init; }

    /// <summary>O código do protocolo que recusou. Nulo quando não é um número.</summary>
    public string? Protocolo { get; init; }

    /// <summary>Por que a conta desta nota não se faz. Nulo quando ela pode ser feita.</summary>
    public string? PorQueNaoVale
    {
        get
        {
            if (!Recusada)
            {
                return null;
            }
            var (oQue, codigo) = Protocolo switch
            {
                "110" or "301" or "302" or "303" => ("A Sefaz denegou o uso desta nota", Protocolo),
                "101" or "151" or "155" => ("O protocolo diz que esta nota foi cancelada", Protocolo),
                _ => ("A Sefaz não autorizou esta nota", Protocolo),
            };
            return $"{oQue}{(codigo is null ? "" : $" (protocolo {codigo})")}: ela não vale, e a conta não é feita.";
        }
    }

    /// <summary>Veio de uma planilha de notas: não há XML nem protocolo, e o que falta é da planilha.</summary>
    public bool DePlanilha { get; init; }

    /// <summary>O arquivo mostra que quem vende é pessoa física: CPF, e não CNPJ.</summary>
    public bool VendedorPessoa { get; init; }

    public bool Devolucao => Finalidade == 4;
}

/// <summary>Um item, com os valores e as alíquotas que a nota declara. Alíquota em porcentagem (18, não 0,18).</summary>
public sealed record ItemDaNota
{
    public required int Numero { get; init; }
    public required string Nome { get; init; }
    public required string Ncm { get; init; }
    public required string Cfop { get; init; }
    public required decimal Valor { get; init; }
    public decimal Frete { get; init; }
    public decimal Seguro { get; init; }
    public decimal Outras { get; init; }
    public decimal Desconto { get; init; }

    /// <summary>Falso no item que não soma no total da nota.</summary>
    public bool NoTotal { get; init; } = true;

    /// <summary>CST ou, no Simples, CSOSN.</summary>
    public string CstDoIcms { get; init; } = "";

    /// <summary>A alíquota da origem, já sem a parte diferida. Zero no item isento ou não tributado.</summary>
    public decimal Icms { get; init; }
    public decimal ReducaoDaBase { get; init; }
    public decimal Fcp { get; init; }

    /// <summary>A alíquota interna do destino, quando a nota traz o DIFAL.</summary>
    public decimal? IcmsNoDestino { get; init; }

    /// <summary>O valor do IPI, em reais.</summary>
    public decimal Ipi { get; init; }

    /// <summary>ICMS e FCP cobrados por substituição tributária nesta nota, em reais.</summary>
    public decimal St { get; init; }
    public string CstDoPis { get; init; } = "";
    public decimal Pis { get; init; }
    public decimal Cofins { get; init; }
    public bool Combustivel { get; init; }

    /// <summary>Serviço com ISS dentro da NF-e.</summary>
    public bool Servico { get; init; }

    /// <summary>Os campos da reforma, como a nota escreveu. Nulo: o item não os traz.</summary>
    public IbsCbsDaNota? IbsCbs { get; init; }

    /// <summary>Quanto o item pesa no total da nota.</summary>
    public decimal NaNota => Valor + Frete + Seguro + Outras - Desconto + Ipi + St;
}

/// <summary>A situação, o código de classificação e a conta de IBS e CBS de um item.</summary>
public sealed record IbsCbsDaNota(string Cst, string Classificacao)
{
    /// <summary>Nulo quando o grupo não traz a conta, como no item isento ou no monofásico.</summary>
    public decimal? Base { get; init; }

    public TributoDaNota? IbsUf { get; init; }

    public TributoDaNota? IbsMun { get; init; }

    public TributoDaNota? Cbs { get; init; }

    /// <summary>O IBS do estado e do município, somados pela nota.</summary>
    public decimal? Ibs { get; init; }

    public ParcelasDaBase Parcelas { get; init; } = new();
}

/// <summary>O que, além do valor, do frete, do seguro, do desconto e das despesas, muda a base do IBS e da CBS. Em reais.</summary>
public sealed record ParcelasDaBase
{
    public decimal Importacao { get; init; }
    public decimal Seletivo { get; init; }

    /// <summary>O ICMS do item com o fundo, e o monofásico devido nesta venda.</summary>
    public decimal Icms { get; init; }

    /// <summary>O DIFAL e o fundo do destino.</summary>
    public decimal IcmsDoDestino { get; init; }

    public decimal Pis { get; init; }
    public decimal Cofins { get; init; }
    public decimal Iss { get; init; }

    /// <summary>Há ICMS desonerado, diferido ou cobrado antes, ou redução da base: o XML não diz quanto sai.</summary>
    public bool EmAberto { get; init; }
}

/// <summary>O grupo dos totais de IBS e CBS. Nulo no total que a nota não escreveu.</summary>
public sealed record TotaisDaReforma
{
    public decimal? Base { get; init; }
    public decimal? IbsUfDiferido { get; init; }
    public decimal? IbsUfDevolvido { get; init; }
    public decimal? IbsUf { get; init; }
    public decimal? IbsMunDiferido { get; init; }
    public decimal? IbsMunDevolvido { get; init; }
    public decimal? IbsMun { get; init; }
    public decimal? Ibs { get; init; }
    public decimal? CbsDiferido { get; init; }
    public decimal? CbsDevolvido { get; init; }
    public decimal? Cbs { get; init; }
}

/// <param name="Reducao">Zero quando a nota não traz redução.</param>
/// <param name="Efetiva">A alíquota depois da redução. Nulo quando a nota não a traz.</param>
public sealed record TributoDaNota(decimal Aliquota, decimal Reducao, decimal? Efetiva, decimal Diferido, decimal Devolvido, decimal Valor);
