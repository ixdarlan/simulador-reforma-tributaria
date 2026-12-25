using System.Text.Json;
using Simulador.Motor;
using Simulador.Parametros;

namespace Simulador.Testes;

/// <summary>As listas de produtos com desconto, e o que a lei tira de cada uma.</summary>
public class ListasDaLeiTestes
{
    private static readonly JsonSerializerOptions Leitura = new(JsonSerializerDefaults.Web);
    private static readonly BuscaDeProdutos Busca = Casos.Tabelas.Busca;

    private sealed record Lei(List<Anexo> Anexos, Dictionary<string, string> Diferencas);

    private sealed record Anexo(string Nome, string Classe, List<Grupo> Grupos);

    private sealed record Grupo(List<string> Inclui, List<string>? Exceto, List<string>? ForaDe);

    private static List<string> Tributacoes(string codigo) => [.. Busca.Tributacoes(codigo).Select(c => c.Codigo)];

    private static List<string> EmDuvida(string ponto) => [.. Casos.Tabelas.Ncm.Keys.Where(c => c.Length == 8 && Casos.Tabelas.DuvidaDoProduto(c)?.Ponto == ponto)];

    [Theory]
    [InlineData("03021400", "000001")] // salmão
    [InlineData("03047100", "000001")] // filé de bacalhau
    [InlineData("03048700", "000001")] // filé de atum
    [InlineData("02074300", "000001")] // foie gras
    [InlineData("03063100", "000001")] // lagosta
    [InlineData("08140000", "000001")] // casca de cítrico
    [InlineData("03048990", "200003")] // outro filé de peixe
    [InlineData("03045100", "200003")] // tilápia
    [InlineData("02071411", "200003")] // peito de frango
    public void Excecao_da_lei_vale(string ncm, string primeiraOpcao) => Assert.Equal(primeiraOpcao, Tributacoes(ncm)[0]);

    /// <summary>A lei tira da cesta só alguns filés do 0304. A base oficial tira grupos inteiros.</summary>
    [Fact]
    public void Files_em_que_a_lei_e_a_base_oficial_nao_batem()
    {
        var emDuvida = EmDuvida("A31");
        Assert.Equal(43, emDuvida.Count);
        Assert.All(emDuvida, c => Assert.Equal((new DuvidaDoProduto("200003", "A31"), "200003"), (Casos.Tabelas.DuvidaDoProduto(c), Tributacoes(c)[0])));
        Assert.Null(Casos.Tabelas.DuvidaDoProduto("03043100")); // filé de tilápia fresco: as duas dão zero
        Assert.Null(Casos.Tabelas.DuvidaDoProduto("03044100")); // filé de salmão: nenhuma dá
        Assert.Null(Casos.Tabelas.DuvidaDoProduto(null));
    }

    /// <summary>A lei tira salmão, lagosta e ostra da cesta, e não diz se inteiros eles têm o desconto de pescado in natura. Nem diz qual noz é regional.</summary>
    [Fact]
    public void Descontos_que_a_lei_nao_deixa_claros()
    {
        Assert.All(["03021400", "03031100", "03063100", "03071100"], c => Assert.Contains(c, EmDuvida("A33")));
        Assert.All(["08021200", "08023200", "08025100"], c => Assert.Contains(c, EmDuvida("A34")));
        Assert.All(EmDuvida("A33"), c => Assert.Equal((new DuvidaDoProduto("200036", "A33"), "000001"), (Casos.Tabelas.DuvidaDoProduto(c), Tributacoes(c)[0])));
        Assert.All(EmDuvida("A34"), c => Assert.Equal((new DuvidaDoProduto("200034", "A34"), "000001"), (Casos.Tabelas.DuvidaDoProduto(c), Tributacoes(c)[0])));
        Assert.Null(Casos.Tabelas.DuvidaDoProduto("03044100")); // filé não é mais in natura
        Assert.Null(Casos.Tabelas.DuvidaDoProduto("08013200")); // castanha-de-caju tem código próprio na lei
    }

    [Fact]
    public void Tomate_nao_oferece_60()
    {
        Assert.Equal("200014", Tributacoes("07020000")[0]);
        Assert.DoesNotContain("200034", Tributacoes("07020000"));
    }

    [Theory]
    [InlineData("90213991")]
    [InlineData("90213999")]
    public void Protese_de_membro_fica_de_fora(string ncm) => Assert.DoesNotContain("200004", Tributacoes(ncm));

    [Fact]
    public void Cada_classe_cita_o_codigo_uma_vez()
    {
        using var arquivo = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repositorio.Raiz, "dados", "parametros", "classificacao.json")));
        var repetidos =
            from classe in arquivo.RootElement.GetProperty("classificacoes").EnumerateArray()
            from tipo in new[] { "ncm", "nbs" }
            from codigo in classe.GetProperty(tipo).EnumerateArray().Select(a => a.GetProperty("codigo").GetString()).GroupBy(c => c)
            where codigo.Count() > 1
            select $"{classe.GetProperty("codigo").GetString()}: {codigo.Key}";
        Assert.Empty(repetidos);
    }

    [Theory]
    [InlineData("49019900")] // livro
    [InlineData("49021000")] // jornal
    [InlineData("49030000")] // livro infantil
    public void Livro_jornal_e_revista_sao_imunes(string ncm)
    {
        var regra = Busca.Tributacoes(ncm)[0];
        Assert.Equal(("410008", false), (regra.Codigo, regra.TemConta));
        Assert.StartsWith("Livro, jornal e revista são imunes", regra.MotivoSemConta);
    }

    [Theory]
    [InlineData("110021000")] // casa
    [InlineData("110022000")] // loja
    [InlineData("110011210")] // passagem de cabos, postes e dutos
    public void Aluguel_de_imovel_tem_reducao_de_70(string nbs) => Assert.Equal("200027", Tributacoes(nbs)[0]);

    [Theory]
    [InlineData("101011100")] // casa
    [InlineData("101021100")] // estrada
    [InlineData("101061100")] // instalação elétrica
    [InlineData("110011100")] // administração de imóvel
    [InlineData("110012100")] // corretagem
    [InlineData("110015000")] // condomínio
    public void Obra_corretagem_e_administracao_de_imovel_tem_reducao_de_50(string nbs) => Assert.Equal("200046", Tributacoes(nbs)[0]);

    /// <summary>A base oficial não liga estas regras a código nenhum. A lei diz de quem elas são.</summary>
    [Theory]
    [InlineData("103041000", "200048")] // residência de estudante
    [InlineData("103049000", "200048")] // pensão
    [InlineData("125071000", "200048")] // parque temático
    [InlineData("118051100", "200051")] // reserva de passagem
    [InlineData("118052400", "200051")] // pacote de viagem
    [InlineData("118054000", "200051")] // operadora de turismo
    [InlineData("122051200", "200041")] // escola de esporte
    [InlineData("104011610", "200021")] // trem na cidade
    [InlineData("104012110", "200021")] // barca na cidade
    [InlineData("104021110", "200049")] // ônibus entre cidades
    [InlineData("104021400", "200049")] // trem entre cidades
    [InlineData("104022110", "200049")] // barco entre cidades
    [InlineData("109041000", "200018")] // resseguro
    [InlineData("109101000", "011002")] // plano de saúde
    [InlineData("109032100", "011002")] // seguro-saúde
    [InlineData("109102000", "011003")] // corretagem de plano de saúde
    [InlineData("109061200", "011003")] // corretagem de seguro-saúde
    [InlineData("114055000", "011005")] // plano para animal de estimação
    public void Servico_com_regra_propria_ja_vem_com_ela(string nbs, string regra) => Assert.Equal(regra, Tributacoes(nbs)[0]);

    /// <summary>O regime é outro, e o programa ainda não faz a conta: dizer isso é melhor que cobrar a alíquota cheia.</summary>
    [Theory]
    [InlineData("109013300", "010002", "Banco, seguro e outros serviços financeiros têm alíquota e base próprias.")] // empréstimo
    [InlineData("109014000", "010002", "Banco, seguro e outros serviços financeiros têm alíquota e base próprias.")] // cartão de crédito
    [InlineData("109015111", "010002", "Banco, seguro e outros serviços financeiros têm alíquota e base próprias.")] // leasing
    [InlineData("109031100", "010002", "Banco, seguro e outros serviços financeiros têm alíquota e base próprias.")] // seguro de vida
    [InlineData("109032200", "010002", "Banco, seguro e outros serviços financeiros têm alíquota e base próprias.")] // seguro de acidentes
    [InlineData("109033100", "010002", "Banco, seguro e outros serviços financeiros têm alíquota e base próprias.")] // seguro de carro
    [InlineData("109056000", "010002", "Banco, seguro e outros serviços financeiros têm alíquota e base próprias.")] // câmbio
    [InlineData("109061100", "010002", "Banco, seguro e outros serviços financeiros têm alíquota e base próprias.")] // corretagem de seguro
    [InlineData("109080000", "010002", "Banco, seguro e outros serviços financeiros têm alíquota e base próprias.")] // factoring
    [InlineData("104011111", "400001", "Passagem de ônibus, metrô e VLT na cidade é isenta de CBS e IBS.")] // ônibus na cidade
    [InlineData("104011620", "400001", "Passagem de ônibus, metrô e VLT na cidade é isenta de CBS e IBS.")] // metrô
    [InlineData("104011690", "400001", "Passagem de ônibus, metrô e VLT na cidade é isenta de CBS e IBS.")] // VLT e monotrilho
    [InlineData("104013000", "400001", "Passagem de ônibus, metrô e VLT na cidade é isenta de CBS e IBS.")] // bilhete integrado
    public void Servico_de_regime_sem_conta_diz_por_que(string nbs, string regra, string motivo)
    {
        Assert.Equal([regra, "000001"], Tributacoes(nbs));
        var primeira = Busca.Tributacoes(nbs)[0];
        Assert.False(primeira.TemConta);
        Assert.StartsWith(motivo, primeira.MotivoSemConta);
    }

    /// <summary>A tabela não tem código de aposta: a regra só chega por um arquivo salvo.</summary>
    [Fact]
    public void Aposta_nao_tem_conta()
    {
        var r = Comparador.Comparar(Casos.Servico() with { Classificacao = "011004" }, new(), Casos.Tabelas);
        Assert.Empty(r.Periodos);
        Assert.StartsWith("Loteria e aposta pagam CBS e IBS sobre o que sobra depois dos prêmios", Assert.Single(r.Avisos).Texto);
    }

    [Theory]
    [InlineData("103011000", "200047")] // restaurante
    [InlineData("125071000", "200048")] // parque
    [InlineData("109101000", "011002")] // plano de saúde
    [InlineData("126030000", "011001")] // plano funerário
    [InlineData("114055000", "011005")] // plano de saúde de animal
    public void Quem_compra_nao_toma_credito(string nbs, string regra)
    {
        Assert.Contains(regra, Tributacoes(nbs));
        var r = Comparador.Comparar(Casos.Servico() with { Comprador = TipoComprador.LucroReal, Produto = nbs, Classificacao = regra }, new(), Casos.Tabelas);
        Assert.Equal(0, r.Custos[^1].Creditos);
        Assert.Contains(r.Avisos, a => a.Codigo == "sem-credito");
    }

    [Theory]
    [InlineData("01022990", "200036", "Só vale in natura")]
    [InlineData("125052000", "200042", "Só vale para clube ou associação filiada")]
    [InlineData("104011610", "200021", "Só vale para linha regular")]
    [InlineData("104021110", "200049", "Só vale para linha regular")]
    [InlineData("126023000", "200052", "Só vale com registro no conselho da profissão. Menos na academia,")]
    [InlineData("109101000", "011002", "A base do plano é a mensalidade menos o que ele gasta")]
    [InlineData("126030000", "011001", "A base do plano é a mensalidade menos o que ele gasta")]
    [InlineData("114055000", "011005", "A base do plano é a mensalidade menos o que ele gasta")]
    public void Regra_com_condicao_diz_a_condicao(string codigo, string regra, string comeco)
    {
        Assert.Contains(regra, Tributacoes(codigo));
        var r = Comparador.Comparar(Casos.Servico() with { Produto = codigo, Classificacao = regra }, new(), Casos.Tabelas);
        Assert.StartsWith(comeco, r.Avisos.Single(a => a.Codigo == "ressalva").Texto);
    }

    /// <summary>Parecem do regime, mas a lei deixa na regra geral.</summary>
    [Theory]
    [InlineData("109012200")] // conta em banco: a tarifa de banco fica de fora
    [InlineData("109063000")] // atuária
    [InlineData("104011300")] // táxi
    [InlineData("104011520")] // fretamento na cidade
    [InlineData("104021320")] // fretamento entre cidades: não vende lugar a qualquer pessoa
    [InlineData("104022120")] // cruzeiro
    [InlineData("118055000")] // guia de turismo
    public void Servico_parecido_fica_na_regra_geral(string nbs) => Assert.Equal(["000001"], Tributacoes(nbs));

    /// <summary>O código não diz quem vende, quem compra nem de onde o avião sai. A pessoa escolhe.</summary>
    [Theory]
    [InlineData("104021900", "200049", "000001")] // transporte entre cidades de outro tipo
    [InlineData("104023100", "200050", "000001")] // avião
    [InlineData("105031000", "200050", "000001")] // carga aérea
    [InlineData("11002", "200048", "200027")] // aluguel residencial de até 90 dias
    [InlineData("113012000", "200052", "000001")] // advocacia
    [InlineData("113032000", "200052", "000001")] // consultoria de imposto
    [InlineData("114011900", "200052", "000001")] // consultoria empresarial
    [InlineData("114021200", "200052", "000001")] // arquitetura
    [InlineData("114032110", "200052", "000001")] // engenharia
    [InlineData("114051200", "200052", "000001")] // veterinário
    [InlineData("125052000", "200042", "000001")] // clube
    [InlineData("114013200", "200040", "000001")] // relações públicas para o governo
    [InlineData("118053200", "200051", "000001")] // ingresso vendido por agência
    [InlineData("112011100", "200016", "000001")] // pesquisa feita por instituição de ciência
    [InlineData("122041000", "200025", "200028")] // faculdade no Prouni
    public void Regra_que_depende_do_caso_fica_como_opcao(string nbs, string opcao, string primeira)
    {
        Assert.Equal(primeira, Tributacoes(nbs)[0]);
        Assert.Contains(opcao, Tributacoes(nbs));
    }

    [Theory]
    [InlineData("01022990")] // boi
    [InlineData("01059400")] // frango vivo
    [InlineData("03019919")] // peixe vivo
    [InlineData("04071100")] // ovo para chocar
    [InlineData("50010000")] // casulo do bicho-da-seda
    [InlineData("51011900")] // lã suja
    [InlineData("52010020")] // algodão em pluma
    [InlineData("44011200")] // lenha
    [InlineData("44039800")] // tora de eucalipto
    [InlineData("14011000")] // bambu
    [InlineData("13012000")] // goma-arábica
    public void Produto_do_campo_in_natura_tem_reducao_de_60(string ncm) => Assert.Equal("200036", Tributacoes(ncm)[0]);

    /// <summary>O anexo tira o salmão da lista, e a regra do in natura não fala dele. No fumo, na borracha e na fibra, depende do preparo.</summary>
    [Theory]
    [InlineData("03021400")] // salmão inteiro
    [InlineData("03034200")] // atum congelado
    [InlineData("03063100")] // lagosta viva
    [InlineData("03071100")] // ostra
    [InlineData("24011030")] // fumo em folha
    [InlineData("40011000")] // látex
    [InlineData("53031010")] // juta
    public void In_natura_na_duvida_fica_como_opcao(string ncm)
    {
        Assert.Equal("000001", Tributacoes(ncm)[0]);
        Assert.Contains("200036", Tributacoes(ncm));
    }

    [Theory]
    [InlineData("44020000")] // carvão
    [InlineData("44031100")] // madeira tratada
    [InlineData("03044100")] // filé de salmão
    [InlineData("14042010")] // línter de algodão
    public void Produto_industrializado_nao_e_in_natura(string ncm) => Assert.DoesNotContain("200036", Tributacoes(ncm));

    [Theory]
    [InlineData("30024111", "200053")] // vacina da gripe
    [InlineData("30024125", "200053")] // vacina da meningite
    [InlineData("30021212", "200053")] // soro antitetânico
    [InlineData("30021223", "200032")] // fator VIII
    [InlineData("30021520", "200032")] // remédio biológico
    [InlineData("30063011", "200032")] // contraste
    [InlineData("30066000", "200032")] // anticoncepcional
    public void Vacina_e_soro_pagam_zero_e_remedio_tem_reducao_de_60(string ncm, string regra) => Assert.Equal(regra, Tributacoes(ncm)[0]);

    [Fact]
    public void Absorvente_e_fralda_tem_o_mesmo_codigo()
    {
        Assert.Equal(["200035", "200013"], Busca.Buscar("9619.00.00").Select(p => p.Classificacao.Codigo));
        Assert.Equal(("Absorvente higiênico", "200013"), Busca.Buscar("absorvente") is [var a, ..] ? (a.Nome, a.Classificacao.Codigo) : default);
        Assert.Equal("200035", Busca.Buscar("fralda")[0].Classificacao.Codigo);
    }

    [Fact]
    public void Absorvente_salvo_abre_como_absorvente()
    {
        var op = Casos.Mercadoria() with { Valor = 100, Produto = "96190000", Classificacao = "200013" };
        Assert.Equal("Absorvente higiênico", Busca.PorCodigo(op.Produto, null, op.Classificacao)!.Nome);
        Assert.Equal("200035", Busca.PorCodigo(op.Produto, null, "200035")!.Classificacao.Codigo);

        var periodos = Comparador.Comparar(op, new(), Casos.Tabelas).Periodos;
        Assert.Equal((90.76m, 74.42m), (periodos.Single(p => p.Periodo == "2027-03").PrecoFinal, periodos[^1].PrecoFinal));
    }

    /// <summary>A lei só dá o desconto a uma parte do que cabe no código: vale a regra do resto, e a parte aparece com o nome dela.</summary>
    [Theory]
    [InlineData("19059090", "000001", "Pão francês", "200003")]
    [InlineData("19012010", "000001", "Massa ou pré-mistura para pão francês", "200003")]
    [InlineData("19012090", "000001", "Massa ou pré-mistura para pão francês", "200003")]
    [InlineData("19019090", "000001", "Farinha com baixo teor de proteína", "200003")]
    [InlineData("21069090", "000001", "Fórmula infantil ou dietoterápica", "200003")]
    [InlineData("11029000", "200034", "Farinha de aveia", "200003")]
    [InlineData("11041900", "200034", "Milho esmagado ou em flocos", "200003")]
    [InlineData("02109990", "000001", "Carne de cabra salgada, seca ou defumada", "200003")]
    [InlineData("25010090", "000001", "Sal para consumo humano", "200003")]
    [InlineData("15153000", "000001", "Para consumo como alimento: óleo de rícino (mamona) e respectivas frações", "200034")]
    [InlineData("22029900", "000001", "Bebida láctea", "200034")]
    [InlineData("38089419", "000001", "Água sanitária", "200035")]
    [InlineData("08021200", "000001", "Se for fruta regional: amêndoas: sem casca", "200034")]
    [InlineData("20021000", "000001", "Sem sal nem outro ingrediente: tomates inteiros ou em pedaços", "200034")]
    [InlineData("20041000", "000001", "Sem sal nem outro ingrediente: batata pré-frita congelada", "200034")]
    [InlineData("20057000", "000001", "Sem sal nem outro ingrediente: azeitonas", "200034")]
    [InlineData("20081100", "000001", "Sem sal nem outro ingrediente: amendoins", "200034")]
    [InlineData("20088000", "000001", "Em polpa, sem açúcar nem conservante: morangos", "200034")]
    [InlineData("20095000", "000001", "Sem açúcar nem conservante: suco (sumo) de tomate", "200034")]
    [InlineData("18010000", "000001", "Cacau em amêndoa, cru", "200036")]
    [InlineData("09061900", "000001", "In natura, a granel: canela e flores de caneleira: outras", "200036")]
    [InlineData("09103000", "000001", "In natura, a granel: cúrcuma", "200036")]
    [InlineData("103013900", "000001", "Para pessoa física: fornecimento de alimentação, incluindo refeições, sob contrato não classificado em subposições anteriores", "200047")]
    [InlineData("103020000", "000001", "Bebida sem álcool preparada na hora", "200047")]
    [InlineData("126023000", "000001", "Academia de ginástica", "200052")]
    [InlineData("126030000", "200029", "Plano de assistência funerária", "011001")]
    public void Desconto_de_parte_do_codigo_tem_nome_proprio(string ncm, string resto, string nome, string classe)
    {
        Assert.Equal(resto, Tributacoes(ncm)[0]);
        Assert.Contains(classe, Tributacoes(ncm));
        var achados = Busca.Buscar(ncm);
        Assert.Equal([resto, classe], achados.Select(p => p.Classificacao.Codigo));
        Assert.NotEqual(nome, achados[0].Nome);
        Assert.Equal(nome, achados[1].Nome);
        Assert.Equal(nome, Busca.PorCodigo(ncm, null, classe)!.Nome);
        Assert.Equal(achados[0].Nome, Busca.PorCodigo(ncm, null, resto)!.Nome);
    }

    [Theory]
    [InlineData("20082010")] // abacaxi em calda
    [InlineData("20087010")] // pêssego em calda
    public void Fruta_em_calda_nao_tem_desconto(string ncm) => Assert.DoesNotContain("200034", Tributacoes(ncm));

    /// <summary>O que o programa muda na base oficial precisa dizer por quê.</summary>
    [Fact]
    public void Toda_correcao_diz_o_motivo()
    {
        using var arquivo = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repositorio.Raiz, "ferramentas", "Simulador.Importador", "Correcoes.json")));
        foreach (var bloco in new[] { "creditos", "excecoes", "produtos", "partes" })
        {
            Assert.All(arquivo.RootElement.GetProperty(bloco).EnumerateArray(), c => Assert.Contains("LC 214/2025", c.GetProperty("motivo").GetString()));
        }
    }

    /// <summary>Produto por produto. O que sobra está no arquivo, com o motivo.</summary>
    [Fact]
    public void Anexos_da_lei_batem_com_a_tabela()
    {
        var lei = JsonSerializer.Deserialize<Lei>(File.ReadAllText(Path.Combine(Repositorio.Raiz, "testes", "Simulador.Testes", "anexos-lc214.json")), Leitura)!;
        bool Cita(List<string>? codigos, string ncm) => codigos?.Any(c => ncm.StartsWith(c, StringComparison.Ordinal)) == true;
        bool Inclui(Anexo anexo, string ncm) => anexo.Grupos.Any(g =>
            Cita(g.Inclui, ncm) && !Cita(g.Exceto, ncm) && g.ForaDe?.Any(outro => Inclui(lei.Anexos.Single(a => a.Nome == outro), ncm)) != true);

        var diferencas =
            from ncm in Casos.Tabelas.Ncm.Keys
            where ncm.Length == 8
            let classes = Casos.Tabelas.ClassificacoesDoProduto(ncm)
            from anexo in lei.Anexos
            where Inclui(anexo, ncm) != classes.Any(c => c.Codigo == anexo.Classe)
            select ncm;
        Assert.Equal(lei.Diferencas.Keys.Order(), diferencas.Order());
    }
}
