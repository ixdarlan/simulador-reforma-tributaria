using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Simulador.Empresa.Notas;

/// <summary>Por que a nota não foi lida, dito a quem a escolheu.</summary>
public sealed class ErroDaNota(string texto) : Exception(texto)
{
    public const string NaoEhNota = "Este arquivo não é o XML de uma NF-e.";
    public const string Estragada = "O XML está incompleto ou estragado. Baixe a nota de novo no seu emissor.";
    public const string Grande = "O arquivo é grande demais para uma nota.";
    public const string Presa = "Não consegui ler o arquivo. Feche-o em outros programas e tente de novo.";
    public const string Evento = "Este XML é de um evento da nota, como o cancelamento. Abra o XML da própria nota.";
    public const string DeConsumidor = "Esta é uma NFC-e (modelo 65). Por enquanto o programa lê só a NF-e (modelo 55).";
    public const string OutroDocumento = "O programa lê só o XML da NF-e. CT-e e NFS-e ficam para depois.";
    public const string VariasNotas = "O arquivo tem mais de uma nota. Por enquanto, abra uma de cada vez.";
    public const string SemItens = "A nota não tem itens.";
}

/// <param name="Nota">Nulo quando o arquivo é um evento.</param>
/// <param name="Cancelada">A identidade da nota que um evento de cancelamento aceito cancela.</param>
public sealed record ArquivoXml(NotaFiscal? Nota, string? Cancelada);

/// <summary>
/// Lê o XML de uma NF-e modelo 55, sozinho ou com o protocolo. Sem DTD, sem endereço externo, com limite de tamanho
/// e de aninhamento. O arquivo é lido e esquecido: nada é copiado nem guardado.
/// </summary>
public static partial class LeitorDaNfe
{
    /// <summary>A Sefaz limita a nota a 500 KB. Com o protocolo e folga, isto sobra.</summary>
    private const int MaiorArquivo = 2_000_000;

    private const int MaiorProfundidade = 32, MaximoDeItens = 990, MaiorNome = 120;
    private const decimal MaiorValor = 9_999_999_999_999m, Cem = 100;

    private static readonly XNamespace Nfe = "http://www.portalfiscal.inf.br/nfe";

    private static readonly HashSet<string> Ufs =
        [.. "AC AL AM AP BA CE DF ES GO MA MG MS MT PA PB PE PI PR RJ RN RO RR RS SC SE SP TO".Split(' ')];

    /// <exception cref="ErroDaNota">Com o que dizer à pessoa.</exception>
    public static NotaFiscal Ler(Stream arquivo) => LerArquivo(arquivo).Nota ?? throw new ErroDaNota(ErroDaNota.Evento);

    /// <summary>Uma nota ou um evento dela, como os que ficam juntos na pasta do emissor.</summary>
    /// <exception cref="ErroDaNota">Com o que dizer à pessoa.</exception>
    public static ArquivoXml LerArquivo(Stream arquivo)
    {
        var bytes = Tudo(arquivo);
        try
        {
            Conferir(bytes);
            using var leitor = Abrir(bytes);
            return Montar(XDocument.Load(leitor).Root!);
        }
        catch (XmlException)
        {
            // Texto solto não chega a ser XML.
            var comeco = bytes.AsSpan(0, Math.Min(bytes.Length, 64));
            throw new ErroDaNota(comeco.IndexOf((byte)'<') < 0 ? ErroDaNota.NaoEhNota : ErroDaNota.Estragada);
        }
    }

    private static byte[] Tudo(Stream arquivo)
    {
        // O tamanho declarado pode mentir: conta o que chega.
        using var memoria = new MemoryStream();
        var bloco = new byte[81_920];
        int lidos;
        while ((lidos = arquivo.Read(bloco)) > 0)
        {
            memoria.Write(bloco, 0, lidos);
            if (memoria.Length > MaiorArquivo)
            {
                throw new ErroDaNota(ErroDaNota.Grande);
            }
        }
        return memoria.ToArray();
    }

    private static XmlReader Abrir(byte[] bytes) => XmlReader.Create(new MemoryStream(bytes), new XmlReaderSettings
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaiorArquivo,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
    });

    // Antes de montar a árvore: aninhamento sem fim não é nota.
    private static void Conferir(byte[] bytes)
    {
        using var leitor = Abrir(bytes);
        while (leitor.Read())
        {
            if (leitor.Depth > MaiorProfundidade)
            {
                throw new ErroDaNota(ErroDaNota.Estragada);
            }
        }
    }

    private static ArquivoXml Montar(XElement raiz)
    {
        var espaco = raiz.Name.NamespaceName;
        if (espaco != Nfe.NamespaceName)
        {
            throw new ErroDaNota(espaco.StartsWith("http://www.portalfiscal.inf.br/", StringComparison.Ordinal) ? ErroDaNota.OutroDocumento : ErroDaNota.NaoEhNota);
        }
        if (raiz.Name.LocalName.Contains("Evento", StringComparison.OrdinalIgnoreCase))
        {
            return new(null, Cancelada(raiz));
        }
        var notas = raiz.Name == Nfe + "NFe" ? [raiz] : raiz.Elements(Nfe + "NFe").ToList();
        if (notas.Count != 1)
        {
            throw new ErroDaNota(notas.Count > 1 ? ErroDaNota.VariasNotas : ErroDaNota.NaoEhNota);
        }
        var info = Filho(notas[0], "infNFe");
        var ide = Filho(info, "ide");
        if (Texto(ide, "mod") is var modelo && modelo != "55")
        {
            throw new ErroDaNota(modelo == "65" ? ErroDaNota.DeConsumidor : ErroDaNota.Estragada);
        }
        var emitente = Filho(info, "emit");
        var destinatario = info.Element(Nfe + "dest");
        var origem = Uf(Texto(Filho(emitente, "enderEmit"), "UF"), foraDoPais: false);
        var detalhes = info.Elements(Nfe + "det").ToList();
        if (detalhes.Count is 0 or > MaximoDeItens)
        {
            throw new ErroDaNota(detalhes.Count == 0 ? ErroDaNota.SemItens : ErroDaNota.Estragada);
        }
        var protocolo = raiz.Element(Nfe + "protNFe")?.Element(Nfe + "infProt") is { } info2 ? Texto(info2, "cStat") : null;
        return new(new()
        {
            Identidade = Resumo(info.Attribute("Id")?.Value.Replace("NFe", "", StringComparison.Ordinal) ?? ""),
            Emitente = Empresa(emitente),
            // Só o que o arquivo mostra: o número não é lido.
            VendedorPessoa = emitente.Element(Nfe + "CPF") is not null,
            Destinatario = destinatario is null ? null : Empresa(destinatario),
            NomeDoEmitente = NomeDaEmpresa(emitente),
            NomeDoDestinatario = destinatario is null ? null : NomeDaEmpresa(destinatario),
            Recusada = protocolo is not (null or "100" or "150"),
            Protocolo = protocolo is { Length: > 0 and <= 4 } codigo && codigo.All(char.IsAsciiDigit) ? codigo : null,
            Numero = Digitos(Texto(ide, "nNF"), 9),
            Serie = Digitos(Texto(ide, "serie"), 3),
            // dhEmi é "2026-12-26T10:15:00-03:00": vale o dia que está escrito.
            Emissao = DateOnly.TryParseExact(Texto(ide, "dhEmi") is { Length: >= 10 } quando ? quando[..10] : "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia) ? dia : null,
            Finalidade = Um(Texto(ide, "finNFe"), 1, 4),
            Entrada = Texto(ide, "tpNF") == "0",
            Crt = Um(Texto(emitente, "CRT"), 1, 4),
            EmitenteIsento = Texto(emitente, "IE") == "ISENTO",
            CompraDeGoverno = ide.Element(Nfe + "gCompraGov") is not null,
            UfDoEmitente = origem,
            UfDoDestino = destinatario?.Element(Nfe + "enderDest") is { } endereco ? Uf(Texto(endereco, "UF"), foraDoPais: true) : origem,
            ConsumidorFinal = Texto(ide, "indFinal") != "0",
            Contribuinte = destinatario is not null && Texto(destinatario, "indIEDest") == "1",
            Total = Valor(Filho(Filho(info, "total"), "ICMSTot"), "vNF", obrigatorio: true),
            DeTeste = Texto(ide, "tpAmb") == "2",
            Autorizada = protocolo is "100" or "150",
            Totais = Totais(Filho(info, "total")),
            Itens = [.. detalhes.Select(Item)],
        }, null);
    }

    // O cancelamento vale quando a Sefaz o registrou (135, 136 ou 155), e não quando o recusou.
    private static string? Cancelada(XElement raiz)
    {
        var pedido = raiz.Element(Nfe + "evento")?.Element(Nfe + "infEvento");
        var resposta = raiz.Element(Nfe + "retEvento")?.Element(Nfe + "infEvento");
        return pedido is not null && resposta is not null && Texto(pedido, "tpEvento") is "110111" or "110112" && Texto(resposta, "cStat") is "135" or "136" or "155"
            ? Resumo(Texto(pedido, "chNFe")) : null;
    }

    /// <summary>Para comparar com <see cref="NotaFiscal.Emitente"/>. Matriz e filiais têm o mesmo começo de CNPJ.</summary>
    public static string? ResumoDaEmpresa(string cnpj)
    {
        var numeros = string.Concat(cnpj.Where(char.IsAsciiLetterOrDigit));
        return numeros.Length == 14 ? Resumo(numeros[..8]) : null;
    }

    // O CPF não é lido.
    private static string? Empresa(XElement quem) => ResumoDaEmpresa(Texto(quem, "CNPJ"));

    // O nome de pessoa, com CPF, também não é lido. O do MEI antigo pode terminar no CPF dele, que sai antes do corte.
    private static string? NomeDaEmpresa(XElement quem) =>
        Empresa(quem) is null ? null : Nome(Cpf().Replace(Texto(quem, "xNome"), " ")).Trim(' ', '-');

    [GeneratedRegex(@"(?<!\d)\d{3}[.\s]?\d{3}[.\s]?\d{3}[-./\s]?\d{2}(?!\d)")]
    private static partial Regex Cpf();

    private static string? Resumo(string texto) => texto.Length == 0 ? null : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));

    private static ItemDaNota Item(XElement det, int i)
    {
        var produto = Filho(det, "prod");
        var imposto = Filho(det, "imposto");
        // Cada imposto vem em um grupo cujo nome muda com a situação: ICMS00, ICMSSN102, PISAliq...
        var icms = imposto.Element(Nfe + "ICMS")?.Elements().FirstOrDefault();
        var pis = imposto.Element(Nfe + "PIS")?.Elements().FirstOrDefault();
        var cofins = imposto.Element(Nfe + "COFINS")?.Elements().FirstOrDefault();
        var ipi = imposto.Element(Nfe + "IPI")?.Element(Nfe + "IPITrib");
        var noDestino = imposto.Element(Nfe + "ICMSUFDest");
        var cst = icms is null ? "" : Texto(icms, "CST") is { Length: > 0 } comum ? comum : Texto(icms, "CSOSN");
        var aliquota = icms is null ? 0 : Aliquota(icms, "pICMS");
        return new()
        {
            Numero = i + 1,
            Nome = Nome(Texto(produto, "xProd")),
            Ncm = Digitos(Texto(produto, "NCM"), 8),
            Cfop = Digitos(Texto(produto, "CFOP"), 4),
            Valor = Valor(produto, "vProd", obrigatorio: true),
            Frete = Valor(produto, "vFrete"),
            Seguro = Valor(produto, "vSeg"),
            Outras = Valor(produto, "vOutro"),
            Desconto = Valor(produto, "vDesc"),
            NoTotal = Texto(produto, "indTot") != "0",
            CstDoIcms = cst.Length > 3 ? "" : cst,
            Icms = icms is null ? 0 : decimal.Round(aliquota * (Cem - Aliquota(icms, "pDif")) / Cem, 4),
            ReducaoDaBase = icms is null ? 0 : Aliquota(icms, "pRedBC"),
            Fcp = (icms is null ? 0 : Aliquota(icms, "pFCP")) + (noDestino is null ? 0 : Aliquota(noDestino, "pFCPUFDest")),
            IcmsNoDestino = noDestino is null ? null : Aliquota(noDestino, "pICMSUFDest"),
            Ipi = ipi is null ? 0 : Valor(ipi, "vIPI"),
            St = icms is null ? 0 : Valor(icms, "vICMSST") + Valor(icms, "vFCPST"),
            CstDoPis = pis is null ? "" : Digitos(Texto(pis, "CST"), 2),
            Pis = pis is null ? 0 : Aliquota(pis, "pPIS"),
            Cofins = cofins is null ? 0 : Aliquota(cofins, "pCOFINS"),
            Combustivel = produto.Element(Nfe + "comb") is not null,
            Servico = imposto.Element(Nfe + "ISSQN") is not null,
            IbsCbs = IbsCbs(imposto),
        };
    }

    private static IbsCbsDaNota? IbsCbs(XElement imposto)
    {
        if (imposto.Element(Nfe + "IBSCBS") is not { } grupo)
        {
            return null;
        }
        var lido = new IbsCbsDaNota(Digitos(Texto(grupo, "CST"), 3), Digitos(Texto(grupo, "cClassTrib"), 6)) { Parcelas = Parcelas(imposto, grupo) };
        return grupo.Element(Nfe + "gIBSCBS") is not { } conta ? lido : lido with
        {
            Base = Valor(conta, "vBC", obrigatorio: true),
            IbsUf = Tributo(conta, "gIBSUF", "pIBSUF", "vIBSUF"),
            IbsMun = Tributo(conta, "gIBSMun", "pIBSMun", "vIBSMun"),
            Cbs = Tributo(conta, "gCBS", "pCBS", "vCBS"),
            Ibs = conta.Element(Nfe + "vIBS") is null ? null : Valor(conta, "vIBS"),
        };
    }

    private static ParcelasDaBase Parcelas(XElement imposto, XElement reforma)
    {
        var icms = imposto.Element(Nfe + "ICMS")?.Elements().FirstOrDefault();
        var pis = imposto.Element(Nfe + "PIS")?.Elements().FirstOrDefault();
        var cofins = imposto.Element(Nfe + "COFINS")?.Elements().FirstOrDefault();
        var destino = imposto.Element(Nfe + "ICMSUFDest");
        decimal Em(XElement? grupo, string nome) => grupo is null ? 0 : Valor(grupo, nome);
        return new()
        {
            Importacao = Em(imposto.Element(Nfe + "II"), "vII"),
            Seletivo = Em(imposto.Element(Nfe + "IS"), "vIS"),
            Icms = Em(icms, "vICMS") + Em(icms, "vFCP") + Em(icms, "vICMSMono"),
            IcmsDoDestino = Em(destino, "vICMSUFDest") + Em(destino, "vICMSUFRemet") + Em(destino, "vFCPUFDest"),
            Pis = Em(pis, "vPIS"),
            Cofins = Em(cofins, "vCOFINS"),
            Iss = Em(imposto.Element(Nfe + "ISSQN"), "vISSQN"),
            // CST 60 e 61: o ICMS foi cobrado antes por outro.
            EmAberto = Em(icms, "vICMSDeson") != 0 || Em(icms, "vICMSDif") != 0 || Em(icms, "vICMSMonoRet") != 0
                || (icms is not null && Texto(icms, "CST") is "60" or "61") || (icms is not null && Texto(icms, "CSOSN") == "500")
                || reforma.Element(Nfe + "gIBSCBS")?.Element(Nfe + "gRedBC") is not null,
        };
    }

    private static TotaisDaReforma? Totais(XElement total)
    {
        if (total.Element(Nfe + "IBSCBSTot") is not { } grupo)
        {
            return null;
        }
        var ibs = grupo.Element(Nfe + "gIBS");
        var uf = ibs?.Element(Nfe + "gIBSUF");
        var municipio = ibs?.Element(Nfe + "gIBSMun");
        var cbs = grupo.Element(Nfe + "gCBS");
        static decimal? Escrito(XElement? pai, string nome) => pai?.Element(Nfe + nome) is null ? null : Valor(pai, nome);
        return new()
        {
            Base = Escrito(grupo, "vBCIBSCBS"),
            IbsUfDiferido = Escrito(uf, "vDif"),
            IbsUfDevolvido = Escrito(uf, "vDevTrib"),
            IbsUf = Escrito(uf, "vIBSUF"),
            IbsMunDiferido = Escrito(municipio, "vDif"),
            IbsMunDevolvido = Escrito(municipio, "vDevTrib"),
            IbsMun = Escrito(municipio, "vIBSMun"),
            Ibs = Escrito(ibs, "vIBS"),
            CbsDiferido = Escrito(cbs, "vDif"),
            CbsDevolvido = Escrito(cbs, "vDevTrib"),
            Cbs = Escrito(cbs, "vCBS"),
        };
    }

    private static TributoDaNota? Tributo(XElement conta, string grupo, string aliquota, string valor)
    {
        if (conta.Element(Nfe + grupo) is not { } g)
        {
            return null;
        }
        var reducao = g.Element(Nfe + "gRed");
        return new(
            Aliquota(g, aliquota),
            reducao is null ? 0 : Aliquota(reducao, "pRedAliq"),
            reducao is null ? null : Aliquota(reducao, "pAliqEfet"),
            g.Element(Nfe + "gDif") is { } diferimento ? Valor(diferimento, "vDif") : 0,
            g.Element(Nfe + "gDevTrib") is { } devolucao ? Valor(devolucao, "vDevTrib") : 0,
            Valor(g, valor, obrigatorio: true));
    }

    // Vai para a tela: sem quebras, controles nem marcas que invertem o sentido da leitura.
    private static string Nome(string texto)
    {
        var limpo = string.Join(' ', new string([.. texto.Select(c => char.IsControl(c) || char.IsWhiteSpace(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format ? ' ' : c)])
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var fim = Math.Min(limpo.Length, MaiorNome);
        // Sem partir ao meio um caractere que ocupa dois.
        return limpo[..(fim < limpo.Length && char.IsHighSurrogate(limpo[fim - 1]) ? fim - 1 : fim)];
    }

    private static XElement Filho(XElement pai, string nome) => pai.Element(Nfe + nome) ?? throw new ErroDaNota(ErroDaNota.Estragada);

    private static string Texto(XElement pai, string nome) => pai.Element(Nfe + nome)?.Value.Trim() ?? "";

    private static string Digitos(string texto, int maximo) =>
        texto.Length <= maximo && texto.All(char.IsAsciiDigit) ? texto : throw new ErroDaNota(ErroDaNota.Estragada);

    private static int Um(string texto, int menor, int maior) =>
        int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= menor && n <= maior ? n : throw new ErroDaNota(ErroDaNota.Estragada);

    private static string Uf(string uf, bool foraDoPais) =>
        Ufs.Contains(uf) || (foraDoPais && uf == "EX") ? uf : throw new ErroDaNota(ErroDaNota.Estragada);

    // O esquema da NF-e usa ponto, sem sinal e sem separador de milhar.
    private static decimal Valor(XElement pai, string nome, bool obrigatorio = false)
    {
        var texto = Texto(pai, nome);
        if (texto.Length == 0 && !obrigatorio)
        {
            return 0;
        }
        return decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) && v <= MaiorValor
            ? v : throw new ErroDaNota(ErroDaNota.Estragada);
    }

    private static decimal Aliquota(XElement pai, string nome) => Valor(pai, nome) is var v && v <= Cem ? v : throw new ErroDaNota(ErroDaNota.Estragada);
}
