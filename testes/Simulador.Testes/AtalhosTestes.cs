using System.Text.Json;
using Simulador.Parametros;

namespace Simulador.Testes;

/// <summary>A pessoa escreve "frango"; a tabela oficial diz "carnes de aves da posição 01.05".</summary>
public class AtalhosTestes
{
    private static readonly BuscaDeProdutos Busca = Casos.Tabelas.Busca;

    private sealed record Arquivo(List<Atalho> Atalhos, List<Sinonimo> Sinonimos);

    private sealed record Atalho(List<string> Chaves, List<string>? Extras, string Codigo, string Nome, string? Classificacao);

    private sealed record Sinonimo(string Palavra, string Oficial);

    private static readonly Arquivo Dados = JsonSerializer.Deserialize<Arquivo>(
        File.ReadAllText(Path.Combine(Repositorio.Raiz, "dados", "parametros", "atalhos.json")), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    [Theory]
    [InlineData("frango", "02071300")]
    [InlineData("sabonete", "34011190")]
    [InlineData("sofá", "94016100")]
    [InlineData("farinha de trigo", "11010010")]
    [InlineData("manteiga", "04051000")]
    [InlineData("frete", "105011")]
    [InlineData("aluguel", "110022000")]
    [InlineData("aluguel de carro", "111011100")]
    [InlineData("pães", "19059090")]
    [InlineData("SABÃO EM PÓ", "34025000")]
    [InlineData("sabon", "34011190")] // ainda digitando
    public void Palavra_do_dia_a_dia_vem_primeiro(string palavra, string codigo) => Assert.Equal(codigo, Busca.Buscar(palavra)[0].Codigo);

    /// <summary>A tabela cita "pós de arroz" no estojo de maquiagem.</summary>
    [Fact]
    public void Arroz_nao_traz_bolsa() => Assert.DoesNotContain(Busca.Buscar("arroz", 100), p => p.Codigo.StartsWith("4202", StringComparison.Ordinal));

    [Fact]
    public void Carro_traz_automovel() => Assert.StartsWith("8703", Busca.Buscar("carro")[0].Codigo);

    /// <summary>"Refina" ajuda a escolher entre atalhos, mas não abre nenhum: quem procura um carro não quer alugar um.</summary>
    [Fact]
    public void Palavra_que_so_refina_nao_abre_o_atalho() =>
        Assert.DoesNotContain(Busca.Buscar("carro"), p => p.Codigo == "111011100");

    [Fact]
    public void Palavra_que_nao_e_do_atalho_fecha_o_atalho() =>
        Assert.DoesNotContain(Busca.Buscar("leite em pó"), p => p.Codigo == "04012010");

    [Theory]
    [InlineData("sabonete líquido", "34013000")]
    [InlineData("aluguel de casa", "110021000")]
    [InlineData("feijão carioca", "07133399")]
    public void Mais_palavras_certas_vem_antes(string texto, string codigo) => Assert.Equal(codigo, Busca.Buscar(texto)[0].Codigo);

    /// <summary>"Bola" não é o começo de "bolacha", nem "maçã" o de "macarrão": a palavra que a tabela já tem inteira vale por ela mesma.</summary>
    [Theory]
    [InlineData("maçã", "0808")]
    [InlineData("bola", "9506")]
    [InlineData("bar", "103020000")]
    [InlineData("cal", "2522")]
    [InlineData("sal", "25010020")]
    [InlineData("gin", "2208")] // e não ginástica
    public void Palavra_inteira_nao_abre_o_atalho_de_outra(string palavra, string comeco) => Assert.StartsWith(comeco, Busca.Buscar(palavra)[0].Codigo);

    /// <summary>A chave pode ter duas palavras: "batata" sozinha é a fresca.</summary>
    [Theory]
    [InlineData("batata", "0701")]
    [InlineData("batata frita", "20041000")]
    [InlineData("milho", "1005")]
    [InlineData("milho verde", "20058000")]
    [InlineData("carne de porco", "02031900")]
    [InlineData("leite condensado", "04029900")]
    [InlineData("conserto de celular", "120017000")]
    [InlineData("pintor", "101073000")] // e não quadro
    [InlineData("funerária", "126030000")] // e não a de animais
    [InlineData("convênio médico", "109101000")]
    [InlineData("plano de saúde", "109101000")]
    [InlineData("seguro de vida", "109031100")]
    [InlineData("leasing", "109015")]
    [InlineData("ônibus urbano", "104011111")]
    [InlineData("balsa", "104012110")]
    [InlineData("motel", "10303")]
    [InlineData("boi vivo", "01022990")]
    [InlineData("frango vivo", "01059400")]
    [InlineData("anticoncepcional", "30066000")]
    public void Expressao_abre_o_atalho_dela(string texto, string codigo) => Assert.StartsWith(codigo, Busca.Buscar(texto)[0].Codigo);

    /// <summary>Um código, duas regras: quem procura academia não quer a do spa.</summary>
    [Theory]
    [InlineData("academia", "Academia de ginástica", "200052")]
    [InlineData("massagem", "Massagem, sauna e spa", "000001")]
    [InlineData("plano funerário", "Plano de assistência funerária", "011001")]
    [InlineData("funerária", "Serviço funerário", "200029")]
    [InlineData("bar", "Bebida servida em bar", "000001")]
    [InlineData("suco natural", "Bebida sem álcool preparada na hora", "200047")]
    [InlineData("buffet", "Buffet para festa de pessoa física", "200047")]
    [InlineData("buffet empresa", "Buffet para evento de empresa", "000001")]
    [InlineData("amêndoa de cacau", "Cacau em amêndoa, cru", "200036")]
    public void Atalho_leva_a_parte_certa_do_codigo(string texto, string nome, string classe)
    {
        var primeiro = Busca.Buscar(texto)[0];
        Assert.Equal((nome, classe), (primeiro.Nome, primeiro.Classificacao.Codigo));
    }

    /// <summary>Com duas letras ainda não dá para saber a palavra: "fr" é frango, frete, fralda e fruta.</summary>
    [Theory]
    [InlineData("fr")]
    [InlineData("ba")]
    [InlineData("ma")]
    [InlineData("le")]
    [InlineData("ca")]
    public void Duas_letras_nao_abrem_atalho(string letras) => Assert.DoesNotContain(Busca.Buscar(letras), p => Dados.Atalhos.Any(a => a.Nome == p.Nome));

    /// <summary>"Funerária" é o serviço, e a tabela também diz "urnas funerárias".</summary>
    [Fact]
    public void Sinonimo_nao_apaga_a_palavra_digitada() => Assert.Contains(Busca.Buscar("funerária", 50), p => p.Codigo == "44212000");

    /// <summary>A lista mostra só o começo do nome do grupo, mas o que ficou de fora também acha: tremoço é forragem.</summary>
    [Fact]
    public void Palavra_cortada_do_nome_ainda_acha() => Assert.Contains(Busca.Buscar("tremoço"), p => p.Codigo == "12149000");

    /// <summary>O nome é "Copos com pé, exceto de vitrocerâmica: outros". Quem diz que é de vidro é o capítulo.</summary>
    [Fact]
    public void Palavra_do_grupo_tambem_acha() => Assert.Contains(Busca.Buscar("copo de vidro", 50), p => p.Codigo == "70132800");

    [Theory]
    [InlineData("fisioterapeuta", "123019200")]
    [InlineData("fisioterapeu", "123019200")]
    [InlineData("whisky", "220830")]
    [InlineData("porco", "02031900")]
    public void Sinonimo_vale_inteiro_ou_pela_metade(string texto, string codigo) => Assert.Equal(codigo, Busca.Buscar(texto)[0].Codigo);

    [Theory]
    [InlineData("óleo de soja", "óleo soja")]
    [InlineData("aluguel de uma casa", "aluguel casa")]
    public void Palavra_de_ligacao_nao_conta(string com, string sem) => Assert.Equal(Busca.Buscar(sem), Busca.Buscar(com));

    [Fact]
    public void Palavra_de_ligacao_sozinha_ainda_procura() => Assert.NotEmpty(Busca.Buscar("de"));

    [Fact]
    public void Todo_atalho_existe_na_tabela() => Assert.All(Dados.Atalhos, a =>
    {
        var achado = Assert.Single(Busca.Buscar(a.Codigo, 50), p => p.Codigo == a.Codigo && p.Nome == a.Nome);
        Assert.Equal(a.Classificacao ?? achado.Classificacao.Codigo, achado.Classificacao.Codigo);
    });

    [Fact]
    public void Atalho_nao_muda_a_tributacao() => Assert.All(Dados.Atalhos, a =>
    {
        var peloNome = Busca.Buscar(a.Nome, 50).First(p => p.Codigo == a.Codigo && p.Nome == a.Nome);
        var classes = Busca.Tributacoes(a.Codigo).Select(c => c.Codigo).ToList();
        Assert.Equal(a.Classificacao ?? classes[0], peloNome.Classificacao.Codigo);
        Assert.Contains(peloNome.Classificacao.Codigo, classes);
    });

    [Fact]
    public void Todo_atalho_abre_pela_chave_e_todos_da_mesma_chave_aparecem()
    {
        var porChave = Dados.Atalhos.SelectMany(a => a.Chaves.Select(c => (Chave: c, Atalho: a))).GroupBy(x => x.Chave);
        Assert.All(porChave, grupo =>
        {
            var achados = Busca.Buscar(grupo.Key).Select(p => (p.Codigo, p.Nome)).ToList();
            Assert.All(grupo, x => Assert.Contains((x.Atalho.Codigo, x.Atalho.Nome), achados));
        });
    }

    [Fact]
    public void Cada_codigo_tem_um_atalho_e_um_nome_curto()
    {
        Assert.All(Dados.Atalhos, a => Assert.InRange(a.Nome.Length, 3, 40));
        Assert.Empty(Dados.Atalhos.GroupBy(a => (a.Codigo, a.Classificacao)).Where(g => g.Count() > 1).Select(g => g.Key));
        Assert.Empty(Dados.Atalhos.GroupBy(a => a.Nome).Where(g => g.Count() > 1).Select(g => g.Key));
        Assert.Empty(Dados.Sinonimos.GroupBy(s => s.Palavra).Where(g => g.Count() > 1).Select(g => g.Key));
    }

    /// <summary>O nome curto ajuda a achar. O que vale para a lei é o texto da tabela, e ele não some.</summary>
    [Fact]
    public void Nome_oficial_continua_a_mao()
    {
        var sofa = Busca.PorCodigo("94016100", null)!;
        Assert.Contains("assentos, com armação de madeira", sofa.NomeOficial);
        Assert.NotEqual(sofa.Nome, sofa.NomeOficial);
        Assert.Null(Busca.PorCodigo("07020000", null)!.NomeOficial);
    }

    /// <summary>Na tabela, o nome do código é só "Congelado" ou "Outra". O grupo comprido entra pelo começo.</summary>
    [Theory]
    [InlineData("08029900", "Outra fruta de casca rija, fresca ou seca…: outra")]
    [InlineData("20091100", "Suco (sumo) de laranja: congelado")]
    [InlineData("10063011", "Arroz semibranqueado ou branqueado…: parboilizado: polido ou brunido")]
    [InlineData("10063021", "Arroz semibranqueado ou branqueado…: não parboilizado: polido ou brunido")]
    [InlineData("15159022", "Óleo de tungue: refinado")]
    [InlineData("61099000", "Camisetas (T-shirts), camisetas interiores…: de outras matérias têxteis")]
    public void Nome_diz_de_que_produto_se_trata(string codigo, string nome) => Assert.Equal(nome, Busca.PorCodigo(codigo, null)!.Nome);

    /// <summary>Quem vê a lista precisa saber qual é qual: o código é diferente, e o nome também.</summary>
    [Theory]
    [InlineData("1006.30")]
    [InlineData("1006.30.1")]
    [InlineData("arroz parboilizado")]
    public void Itens_quase_iguais_tem_nomes_diferentes(string texto)
    {
        var nomes = Busca.Buscar(texto).Select(p => p.Nome).ToList();
        Assert.Equal(nomes.Distinct(), nomes);
    }

    /// <summary>Há três "Batatas" na tabela, com três regras.</summary>
    [Theory]
    [InlineData("07101000", "Batatas: produtos hortícolas, não cozidos ou cozidos em água ou vapor, congelados")]
    [InlineData("02072600", "Pedaços e miudezas, frescos ou refrigerados: de peruas e de perus")]
    public void Nome_repetido_diz_de_onde_e(string codigo, string nome) => Assert.Equal(nome, Busca.PorCodigo(codigo, null)!.Nome);

    [Fact]
    public void O_texto_oficial_vem_inteiro()
    {
        var suco = Busca.PorCodigo("20091100", null)!;
        Assert.EndsWith(": suco (sumo) de laranja: congelado", suco.NomeOficial);
        Assert.StartsWith("Sucos (sumos) de fruta", suco.NomeOficial);
        Assert.Equal($"Suco (sumo) de laranja: congelado\nNCM 2009.11.00: {suco.NomeOficial}", suco.NomeInteiro);
        Assert.Equal("Tomates, frescos ou refrigerados", Busca.PorCodigo("07020000", null)!.NomeInteiro);
    }

    /// <summary>O plural sai dos dois lados sem dicionário: "cofres" vira "cofr", e quem digita "cofre" também acha.</summary>
    [Theory]
    [InlineData("amendoim", "amendoins")]
    [InlineData("anzol", "anzóis")]
    [InlineData("árvore", "árvores")]
    [InlineData("cofre", "cofres")]
    [InlineData("perfil", "perfis")]
    [InlineData("barril", "barris")]
    [InlineData("cão", "cães")]
    [InlineData("papel", "papéis")]
    public void Singular_e_plural_dao_no_mesmo(string um, string varios)
    {
        Assert.NotEmpty(Busca.Buscar(um));
        Assert.Equal(Busca.Buscar(varios)[0], Busca.Buscar(um)[0]);
    }

    /// <summary>As 93 palavras do dia a dia da primeira medição, com o código que tem de vir primeiro. "Pizza" não está na tabela.</summary>
    [Fact]
    public void As_93_palavras()
    {
        var linhas = File.ReadAllLines(Path.Combine(Repositorio.Raiz, "testes", "Simulador.Testes", "palavras.txt")).Select(l => l.Split(';')).ToList();
        Assert.Equal(93, linhas.Count);
        var erradas = linhas
            .Select(l => (Palavra: l[0], Esperado: l[1], Veio: Busca.Buscar(l[0]).FirstOrDefault()?.Codigo ?? ""))
            .Where(x => x.Esperado != x.Veio)
            .Select(x => $"{x.Palavra}: esperava {x.Esperado}, veio {x.Veio}");
        Assert.Empty(erradas);
        Assert.Equal(["pizza"], linhas.Where(l => l[1] == "").Select(l => l[0]));
    }

    /// <summary>"Potes de plástico" é o NCM 3924.10.00, cujo nome oficial começa com "Serviços de mesa". Quem procura potes não pode achar um serviço.</summary>
    [Fact]
    public void Potes_de_plastico_nao_aparece_como_servico()
    {
        var potes = Busca.Buscar("potes de plástico")[0];
        Assert.Equal("39241000", potes.Codigo);
        Assert.False(potes.Servico);
        Assert.Equal("Potes de plástico", potes.Nome);
    }
}
