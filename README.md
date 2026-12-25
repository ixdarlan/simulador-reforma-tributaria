<div align="center">

<img src="docs/imagens/icone.png" width="88" alt="">

# Simulador da Reforma Tributária

**Quanto muda o preço de uma venda, de hoje até 2033, com a conta aberta e a norma de cada número.**

[![Verificação](https://github.com/ixdarlan/simulador-reforma-tributaria/actions/workflows/ci.yml/badge.svg)](https://github.com/ixdarlan/simulador-reforma-tributaria/actions/workflows/ci.yml)
[![Calculadora oficial](https://github.com/ixdarlan/simulador-reforma-tributaria/actions/workflows/oraculo.yml/badge.svg)](https://github.com/ixdarlan/simulador-reforma-tributaria/actions/workflows/oraculo.yml)
[![Versão](https://img.shields.io/github/v/release/ixdarlan/simulador-reforma-tributaria?label=vers%C3%A3o)](https://github.com/ixdarlan/simulador-reforma-tributaria/releases/latest)
[![Licença MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue)](LICENSE)

[**Baixar para Windows**](https://github.com/ixdarlan/simulador-reforma-tributaria/releases/latest) · [Metodologia](docs/metodologia.md) · [O que a lei ainda não resolveu](docs/pontos-em-aberto.md) · [English](#in-english)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/imagens/mercadoria-escuro.png">
  <img src="docs/imagens/mercadoria-claro.png" alt="A janela do programa: a venda descrita à esquerda; à direita, a resposta, o gráfico em pontos de 2026 a 2033 e a tabela de impostos" width="100%">
</picture>

</div>

De 2026 a 2033, cinco tributos saem de cena (PIS, Cofins, IPI quase todo, ICMS e ISS) e três entram: **CBS**, **IBS** e **Imposto Seletivo**. No meio do caminho, os dois sistemas valem juntos.

Você descreve **uma venda**. O programa calcula os impostos de hoje e os de cada etapa, lado a lado.

## O que ele responde

- **O preço sobe ou cai?** Em cada período, repassando todo o imposto.
- **E se eu segurar o preço?** Quanto sobra para quem vende.
- **Quanto custa para quem compra?** Depois dos créditos.
- **De onde saiu este número?** A conta, a norma e o link.
- **Isso já é lei?** O que é projeção aparece em pontos vazados, sempre com o nome escrito.

**Cada número abre a conta e a norma**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/imagens/memoria-escuro.png">
  <img src="docs/imagens/memoria-claro.png" alt="Aba A conta: o ICMS de 180,50 aberto, com a conta 1.002,78 × 18% e os links das normas" width="100%">
</picture>

**O que a lei não resolveu, em reais**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/imagens/em-aberto-escuro.png">
  <img src="docs/imagens/em-aberto-claro.png" alt="Aba Em aberto: cada dúvida da lei que mexe nesta venda, com quanto ela muda o preço" width="100%">
</picture>

## Uma conta explicada

Mercadoria de **R$ 1.000,00**, empresa no Lucro Real, ICMS de 18%, em março de 2027:

| Passo | Conta | Resultado |
|---|---|--:|
| 1. Tirar os impostos de hoje | 1.000,00 − 180,00 de ICMS − 75,85 de PIS e Cofins | **744,15** |
| 2. CBS | 744,15 × 10,4% | 77,39 |
| 3. IBS | 744,15 × 0,05%, duas vezes | 0,74 |
| 4. ICMS, que entra na própria base | (744,15 + 77,39 + 0,74) ÷ 0,82 × 18% | 180,50 |
| 5. **Preço novo** | 744,15 + 77,39 + 0,74 + 180,50 | **1.002,78** |

Em 2033, sem ICMS, a mesma venda sai por **R$ 951,85** se a alíquota somada for de 27,91%. Essa alíquota é estimativa oficial, não lei.

O resultado depende da venda. Um **serviço** de R$ 1.000,00 no Lucro Presumido vai no sentido contrário: **R$ 1.168,45** em 2033. Veja os [exemplos calculados](docs/gerado/exemplos.md).

## Dá para confiar?

- **Contra a Receita.** Seletivo, CBS e IBS foram comparados com a [calculadora oficial](https://github.com/ReceitaFederal/calculadora-rtc-regime-regular): **1.648 valores iguais, nenhuma diferença**. A comparação roda toda semana.
- **Contra a lei.** Seis listas com desconto, entre elas a cesta básica, são conferidas com a LC 214, produto a produto.
- **Contra si mesmo.** 6.000 vendas sorteadas são calculadas de dois jeitos independentes.
- **À mão.** Os casos da metodologia são testes automáticos.
- **À vista.** A [validação](docs/validacao.md) diz também o que nenhuma prova cobre.

## Baixar e abrir

1. Baixe o `SimuladorReforma.exe` na [página de versões](https://github.com/ixdarlan/simulador-reforma-tributaria/releases/latest).
2. Abra. Não precisa instalar nada. Windows 10 ou 11, 64 bits.

Usou uma versão antes da 2.0? Elas erravam em alguns casos, como salgados, energético, vacina e plano de saúde. [Veja o que foi corrigido](CHANGELOG.md).

> [!IMPORTANT]
> O executável **ainda não tem assinatura digital**. O Windows pode avisar que não conhece o programa, e o Controle Inteligente de Aplicativos pode bloqueá-lo. Não desligue proteções por causa dele: se bloquear, dá para compilar do código.

Para conferir se o arquivo é o que o GitHub gerou, compare com o SHA-256 da página da versão:

```powershell
Get-FileHash SimuladorReforma.exe
```

O programa não acessa a internet. O que você digita fica no seu computador: as preferências, os últimos arquivos e a venda não salva ficam em `%LOCALAPPDATA%\SimuladorReforma`, e um botão em Preferências apaga tudo.

São 17 exemplos prontos no menu do alto. **Ctrl+K** acha qualquer coisa pelo nome, e **F1** mostra as teclas. Dá para usar só com o teclado e com zoom de até 200%: veja [o que foi testado](docs/acessibilidade.md).

## Limites

- Explica e estima. **Não substitui o contador nem a legislação.**
- Calcula uma venda, não o imposto do mês. Ainda não lê SPED.
- Não calcula substituição tributária, combustíveis, bancos e seguros, apostas, ônibus e metrô na cidade, cigarros, veículos de fábrica, livros nem cashback. Quando não calcula, diz o motivo.
- O ICMS sugerido é o padrão do estado. Confira o do seu produto.
- Retrato da lei em **25/12/2026**. São [34 pontos em aberto](docs/pontos-em-aberto.md).

## Para desenvolver

C# e .NET 10, WPF, sem bibliotecas de terceiros no programa.

```powershell
git clone https://github.com/ixdarlan/simulador-reforma-tributaria
```

```powershell
dotnet run --project src/Simulador.App
```

```powershell
dotnet run --project src/Simulador.Cli -- simular exemplos/servico.json
```

| Documento | Responde |
|---|---|
| [Metodologia](docs/metodologia.md) | Que conta é feita |
| [Legislação](docs/legislacao.md) | Em que norma, e como ela foi lida |
| [Pontos em aberto](docs/pontos-em-aberto.md) | O que ainda não está definido |
| [Alíquotas](docs/gerado/aliquotas.md) | Todos os valores usados, com fonte |
| [Validação](docs/validacao.md) | Como as contas são provadas |
| [Acessibilidade](docs/acessibilidade.md) | O que funciona com teclado, zoom e leitor de tela |
| [Arquitetura](docs/arquitetura.md) | Como o código é dividido, e por quê |
| [Como contribuir](CONTRIBUTING.md) | Como propor uma correção |

## In English

A Windows app that computes the consumption taxes on a single sale in Brazil, today and at each step of the 2026–2033 tax reform, when five taxes (PIS, Cofins, most of IPI, ICMS, ISS) give way to a dual VAT (CBS and IBS) and an excise tax. Every figure shows its formula and its legal source, and estimates are visibly told apart from enacted rates. CBS, IBS and excise results are checked to the cent against the Brazilian tax authority's open-source calculator. Built with C#, .NET 10 and WPF, with no third-party libraries in the app.

## Licença

Código sob [MIT](LICENSE). Textos e imagens sob a [licença de conteúdo](LICENSE-CONTEUDO.md). Classificações, NCM e NBS vêm da calculadora oficial, também MIT: [avisos de terceiros](AVISOS-DE-TERCEIROS.md). Este projeto não tem vínculo com a Receita Federal nem com o Comitê Gestor do IBS.

Feito por [Darlan Alencar](https://github.com/ixdarlan).
