using Simulador.Empresa;
using Simulador.Motor;

namespace Simulador.Sped;

/// <summary>Lê a EFD-Contribuições: as vendas por produto, os serviços, as despesas com crédito e o que ficou a recolher.</summary>
public static class LeitorDaEfdContribuicoes
{
    private const string Consolidado = "1", PorNota = "2", ServicoTomado = "0";
    // A maior alíquota de PIS ou de Cofins que a venda aceita (Validador): 20%.
    private const decimal TetoDaAliquota = 0.2m;

    // Venda por cupom, bilhete ou conta: tem registro próprio, e o programa ainda não lê.
    private static readonly HashSet<string> NaoLidos = ["C380", "C400", "C490", "C600", "C860", "D200", "D300", "D350", "D600", "I100"];

    private static readonly HashSet<string> Registros =
    [
        "0000", "0110", "0200", "A100", "A170", "C010", "C100", "C170", "C175", "C180", "C181", "C185", "C190", "C191",
        "F100", "F500", "F510", "F550", "F560", "M200", "M600", .. NaoLidos,
    ];

    private readonly record struct Chave(string Ncm, bool TemSt, PisCofinsDoProduto PisCofins, string Motivo);

    private sealed class Soma
    {
        public decimal Valor { get; set; }
        public decimal Pis { get; set; }
        public decimal Cofins { get; set; }

        /// <summary>A base que o arquivo declara para cada imposto, sem o ICMS.</summary>
        public decimal BaseDoPis { get; set; }
        public decimal BaseDaCofins { get; set; }
        public Dictionary<string, decimal> PorItem { get; } = [];

        public void Somar(Soma outra)
        {
            Valor += outra.Valor;
            Pis += outra.Pis;
            Cofins += outra.Cofins;
            BaseDoPis += outra.BaseDoPis;
            BaseDaCofins += outra.BaseDaCofins;
            foreach (var (item, valor) in outra.PorItem)
            {
                PorItem[item] = PorItem.GetValueOrDefault(item) + valor;
            }
        }
    }

    public static EfdContribuicoes Ler(Stream arquivo, IProgress<decimal>? progresso = null, CancellationToken cancelar = default)
    {
        var l = new LeitorDeLinhas(arquivo, Registros, progresso, cancelar);
        EfdContribuicoes? efd = null;
        var itens = new Dictionary<string, (string Nome, string Ncm)>(StringComparer.Ordinal);
        Dictionary<Chave, Soma> vendas = [];
        Dictionary<string, decimal> devolucoes = [], despesas = [];
        List<string> pulados = [];
        decimal semProduto = 0, exportacao = 0, servicos = 0, iss = 0, outras = 0, aRecolher = 0;
        var (escrita, notaVale, notaSai, servicoVale, servicoTomado, ncm, item) = ("", false, false, false, false, "", "");

        // PIS e Cofins podem vir em linhas separadas: só no fim se sabe se o item tem percentual nos dois.
        Dictionary<(Chave Chave, string Item), Soma> informadas = [];
        HashSet<(Chave Chave, string Item)> semPercentual = [];

        void Vendeu(string cfop, string cstDoIcms, string cst, decimal valor, decimal pis, decimal cofins, decimal baseDoPis, decimal baseDaCofins)
        {
            var movimento = cfop.Length == 0 ? Movimento.Venda : Movimentos.Ler(cfop);
            if (movimento == Movimento.Exportacao)
            {
                exportacao += valor;
            }
            if (movimento != Movimento.Venda)
            {
                return;
            }
            // CST 05 é substituição tributária: com imposto no item, a venda não é zero.
            var tipo = cst switch
            {
                "02" => PisCofinsDoProduto.Informado,
                "05" when pis > 0 || cofins > 0 => PisCofinsDoProduto.Informado,
                "04" or "05" or "06" or "07" or "08" or "09" => PisCofinsDoProduto.Zero,
                _ => PisCofinsDoProduto.Normal,
            };
            // O que a regra do produto não pode trocar, ou precisa perguntar, fica separado.
            var motivo = cst switch
            {
                "04" or "06" when cfop is "5109" or "5110" or "6109" or "6110" => "zonaFranca",
                "05" or "07" => cst,
                "08" or "09" => "08",
                _ => "",
            };
            var chave = new Chave(ncm, Movimentos.TemSt(cfop, cstDoIcms), tipo, motivo);
            // Alíquota por unidade não tem base em reais, e imposto acima de 20% da base é erro do arquivo: nenhum dos dois
            // vira porcentagem. Acima desse teto a empresa salva não reabre.
            if (tipo == PisCofinsDoProduto.Informado && (pis > baseDoPis * TetoDaAliquota || cofins > baseDaCofins * TetoDaAliquota))
            {
                semPercentual.Add((chave, item));
            }
            var soma = tipo == PisCofinsDoProduto.Informado ? Em(informadas, (chave, item)) : Em(vendas, chave);
            soma.Valor += valor;
            soma.Pis += pis;
            soma.Cofins += cofins;
            soma.BaseDoPis += baseDoPis;
            soma.BaseDaCofins += baseDaCofins;
            soma.PorItem[item] = soma.PorItem.GetValueOrDefault(item) + valor;
        }

        void Devolveu(string cfop, decimal valor)
        {
            if (Movimentos.Ler(cfop) == Movimento.DevolucaoDeVenda)
            {
                devolucoes[ncm] = devolucoes.GetValueOrDefault(ncm) + valor;
            }
        }

        string NcmDe(string codigo) => itens.TryGetValue(codigo, out var i) ? i.Ncm : "";

        while (l.Proxima())
        {
            if (efd is null && l.Registro != "0000")
            {
                throw new ErroDoSped(ErroDoSped.NaoEhSped);
            }
            switch (l.Registro)
            {
                case "0000":
                    efd = new() { Nome = l.Campo(8), Cnpj = l.Campo(9), Uf = l.Campo(10), Inicio = l.Data(6), Retificadora = l.Campo(3) == "1" };
                    break;
                case "0110":
                    efd = efd! with { Regime = l.Campo(2) switch { "1" => 1, "2" => 2, "3" => 3, _ => null } };
                    break;
                case "0200":
                    itens[l.Campo(2)] = (l.Campo(3), Numeros(l.Campo(8)));
                    break;
                case "A100":
                    (servicoVale, servicoTomado) = (!Movimentos.NaoVale(l.Campo(5)), l.Campo(2) == ServicoTomado);
                    if (servicoVale && !servicoTomado)
                    {
                        servicos += l.Valor(12);
                        iss += l.Valor(21);
                    }
                    break;
                case "A170" when servicoVale && servicoTomado:
                    Gastou(l.Campo(7), l.Valor(5) - l.Valor(6));
                    break;
                case "C010":
                    escrita = l.Campo(3);
                    break;
                case "C100":
                    (notaVale, notaSai) = (!Movimentos.NaoVale(l.Campo(6)), l.Campo(2) == "1");
                    break;
                // Quem escritura consolidado e também manda as notas não vende duas vezes.
                case "C170" when notaVale && escrita != Consolidado:
                    (item, ncm) = (l.Campo(3), NcmDe(l.Campo(3)));
                    if (notaSai)
                    {
                        Vendeu(l.Campo(11), l.Campo(10), l.Campo(25), l.Valor(7) - l.Valor(8), l.Valor(30), l.Valor(36), l.Valor(26), l.Valor(32));
                    }
                    else
                    {
                        Devolveu(l.Campo(11), l.Valor(7) - l.Valor(8));
                    }
                    break;
                case "C175" when notaVale:
                    (item, ncm) = ("", "");
                    Vendeu(l.Campo(2), "", l.Campo(5), l.Valor(3) - l.Valor(4), l.Valor(10), l.Valor(16), l.Valor(6), l.Valor(12));
                    break;
                case "C180":
                    (item, ncm) = (l.Campo(5), Numeros(l.Campo(6)) is { Length: > 0 } codigo ? codigo : NcmDe(l.Campo(5)));
                    break;
                case "C181" when escrita != PorNota:
                    Vendeu(l.Campo(3), "", l.Campo(2), l.Valor(4) - l.Valor(5), l.Valor(10), 0, l.Valor(6), 0);
                    break;
                // O mesmo valor do C181, agora para a Cofins: só ela entra.
                case "C185" when escrita != PorNota:
                    Vendeu(l.Campo(3), "", l.Campo(2), 0, 0, l.Valor(10), 0, l.Valor(6));
                    break;
                case "C190":
                    ncm = Numeros(l.Campo(6)) is { Length: > 0 } doItem ? doItem : NcmDe(l.Campo(5));
                    break;
                case "C191" when escrita != PorNota:
                    Devolveu(l.Campo(4), l.Valor(5) - l.Valor(6));
                    break;
                case "F100":
                    if (l.Campo(2) == "0")
                    {
                        Gastou(l.Campo(15), l.Valor(6));
                    }
                    else
                    {
                        outras += l.Valor(6);
                    }
                    break;
                case "F500" or "F510" or "F550" or "F560":
                    semProduto += l.Valor(2) - l.Valor(4);
                    break;
                case "M200" or "M600":
                    aRecolher += l.Valor(13);
                    break;
                case var outro when NaoLidos.Contains(outro) && !pulados.Contains(outro):
                    pulados.Add(outro);
                    break;
            }
        }

        void Gastou(string natureza, decimal valor)
        {
            if (natureza.Length > 0)
            {
                despesas[natureza] = despesas.GetValueOrDefault(natureza) + valor;
            }
        }

        if (efd is null)
        {
            throw new ErroDoSped(ErroDoSped.NaoEhSped);
        }
        foreach (var (de, soma) in informadas)
        {
            Em(vendas, semPercentual.Contains(de) ? de.Chave with { PisCofins = PisCofinsDoProduto.Normal } : de.Chave).Somar(soma);
        }
        var lidas = SemDevolucoes(vendas, devolucoes, itens);
        List<Aviso> avisos = [];
        if (pulados.Count > 0)
        {
            avisos.Add(new("efd-pulados", $"A EFD-Contribuições tem vendas em registros que o programa ainda não lê ({string.Join(", ", pulados.Order())}). O total pode estar menor."));
        }
        var daNotaSemItem = lidas.Where(v => v.Ncm.Length == 0).Sum(v => v.Valor);
        if (semPercentual.Count > 0)
        {
            avisos.Add(new("efd-aliquota-por-unidade", "Há venda com PIS e Cofins cobrados por unidade, ou com um imposto que não bate com a base. O programa não faz essa conta e usou a alíquota comum. Confira em Vendas."));
        }
        if (semProduto > 0 && lidas.Count == 0)
        {
            avisos.Add(new("efd-sem-produto", "Este arquivo só tem o total das vendas. Para separar por produto, cole a lista do Excel em Vendas."));
        }
        return efd with
        {
            Vendas = [.. lidas.Where(v => v.Ncm.Length > 0)],
            // Quem declara o total em F500 ou F550 pode mandar também as notas, para informar: vale um dos dois.
            VendaSemProduto = lidas.Count > 0 ? daNotaSemItem : semProduto,
            Exportacao = exportacao,
            ServicosPrestados = servicos,
            Iss = iss,
            OutrasReceitas = outras,
            Despesas = despesas,
            ARecolher = aRecolher,
            Avisos = avisos,
        };
    }

    private static List<VendaDoProduto> SemDevolucoes(Dictionary<Chave, Soma> vendas, Dictionary<string, decimal> devolucoes, Dictionary<string, (string Nome, string Ncm)> itens)
    {
        List<VendaDoProduto> lidas = [];
        foreach (var doCodigo in vendas.GroupBy(v => v.Key.Ncm))
        {
            var total = doCodigo.Sum(v => v.Value.Valor);
            var fica = total <= 0 ? 0 : Math.Max(0, total - devolucoes.GetValueOrDefault(doCodigo.Key)) / total;
            foreach (var (chave, soma) in doCodigo.Where(v => v.Value.Valor * fica > 0))
            {
                var maior = soma.PorItem.MaxBy(i => i.Value).Key;
                // Sobre a base do arquivo, que já vem sem o ICMS, como a conta a aplica.
                decimal Aliquota(decimal imposto, decimal sobre) => chave.PisCofins == PisCofinsDoProduto.Informado && sobre > 0 ? decimal.Round(imposto / sobre * 100, 4) : 0;
                lidas.Add(new(chave.Ncm, itens.TryGetValue(maior, out var i) ? i.Nome : "", soma.Valor * fica, chave.TemSt, chave.PisCofins, Aliquota(soma.Pis, soma.BaseDoPis), Aliquota(soma.Cofins, soma.BaseDaCofins), chave.Motivo));
            }
        }
        return [.. lidas.OrderByDescending(v => v.Valor)];
    }

    internal static string Numeros(string texto) => new([.. texto.Where(char.IsAsciiDigit)]);

    private static Soma Em<TChave>(Dictionary<TChave, Soma> onde, TChave chave)
        where TChave : notnull
    {
        if (!onde.TryGetValue(chave, out var soma))
        {
            onde.Add(chave, soma = new());
        }
        return soma;
    }
}
