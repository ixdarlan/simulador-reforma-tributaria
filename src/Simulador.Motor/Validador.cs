namespace Simulador.Motor;

/// <summary>Confere a venda antes da conta. O texto é o que a tela mostra embaixo do campo.</summary>
public static class Validador
{
    public const decimal LimiteDoSimples = 4_800_000m;
    private const decimal MaiorValor = 999_999_999.99m;

    public static IReadOnlyList<ErroDeEntrada> Validar(Operacao op, Hipoteses h)
    {
        var erros = new List<ErroDeEntrada>();
        void Exigir(bool certo, string campo, string texto)
        {
            if (!certo)
            {
                erros.Add(new ErroDeEntrada(campo, texto));
            }
        }

        Exigir(op.Revenda is null || op.Papel == PapelDoVendedor.Revende, "Revenda", "Atacado ou varejo é só para quem revende.");
        const string positivos = "Use valores positivos.";
        const string grande = "O programa calcula vendas de até R$ 999.999.999,99.";
        Exigir(op.Valor > 0, "Valor", "Informe um valor maior que zero.");
        Exigir(op.Valor <= MaiorValor, "Valor", grande);
        foreach (var (campo, valor) in new[] { ("Frete", op.Frete), ("Seguro", op.Seguro), ("Outras", op.Outras), ("Desconto", op.Desconto) })
        {
            Exigir(valor >= 0, campo, positivos);
            Exigir(valor <= MaiorValor, campo, grande);
        }
        Exigir(op.Valor <= 0 || op.ValorDaOperacao > 0, "Desconto", "O desconto não pode ser maior que o valor da venda.");

        var hoje = op.Hoje;
        if (op.Vendedor == RegimeVendedor.SimplesNacional)
        {
            var receita = op.Simples?.Receita12Meses ?? -1;
            Exigir(receita >= 0, "Receita12Meses", "Informe a receita dos últimos 12 meses.");
            Exigir(receita <= LimiteDoSimples, "Receita12Meses", "O Simples vai até R$ 4.800.000,00 em 12 meses.");
            Exigir((op.Simples?.ReceitaDoMes ?? 0) is >= 0 and <= MaiorValor, "ReceitaDoMes", positivos);
        }
        else if (op.PagaIss)
        {
            Exigir(hoje.Iss is >= 2 and <= 5, "Iss", "O ISS vai de 2% a 5%.");
        }
        else if (op.PagaIcms)
        {
            Exigir(hoje.Icms >= 0 && hoje.Fcp >= 0, "Icms", positivos);
            Exigir(hoje.Icms + hoje.Fcp <= 40, "Icms", "Confira a alíquota: passou de 40%.");
            Exigir(hoje.ReducaoDaBase is >= 0 and <= 100, "ReducaoDaBase", "A redução vai de 0% a 100%.");
            Exigir(hoje.Ipi is >= 0 and <= 300, "Ipi", "Confira a alíquota do IPI.");
        }
        if (hoje.PisCofins == PisCofinsHoje.Informado)
        {
            Exigir(hoje.PisInformado is >= 0 and <= 20 && hoje.CofinsInformado is >= 0 and <= 20, "PisCofins", "Confira as alíquotas de PIS e Cofins.");
        }
        if (h.Cenario == "personalizado")
        {
            Exigir(h.CbsPersonalizada is >= 0 and <= 50 && h.IbsPersonalizado is >= 0 and <= 50, "Cenario", "Informe a CBS e o IBS, de 0% a 50%.");
        }
        return erros;
    }
}
