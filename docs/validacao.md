# Validação

Como o projeto confere as próprias contas, e o que cada prova cobre.

| Prova | O que cobre | Onde |
|---|---|---|
| Casos resolvidos à mão | ICMS, DIFAL, FCP, ISS, IPI, PIS, Cofins, CBS, IBS, Seletivo e Simples | [testes/Simulador.Testes](../testes/Simulador.Testes) |
| Sorteio de 6.000 vendas | O passo a passo contra a forma fechada | [testes/Simulador.Testes](../testes/Simulador.Testes) |
| Calculadora oficial | Seletivo, CBS e IBS | [oraculo.yml](../.github/workflows/oraculo.yml) |
| Tabelas | Fonte, situação, vigência sem buraco, repartições que somam 100% | comando `verificar` |
| Listas com desconto | Cada produto dos anexos I, VII, VIII, XII, XIII e XV, contra o texto da LC 214 | [anexos-lc214.json](../testes/Simulador.Testes/anexos-lc214.json) |
| Janela | Regras do formulário e contraste das cores; cada exemplo abre e salva igual | [testes/Simulador.App.Testes](../testes/Simulador.App.Testes) |
| Documentos | Os números de `docs/gerado` são os que o programa calcula; nenhuma ligação interna quebrada | [testes/Simulador.Testes](../testes/Simulador.Testes) |

## As duas formas de calcular

O passo a passo arredonda em cada etapa, como na nota. A forma fechada calcula tudo de uma vez, sem arredondar. As duas precisam dar o mesmo preço, com folga de 5 centavos.

`a` é a alíquota do ICMS ou do ISS que ainda vale no ano; `g` = 1 ÷ (1 − a); `i` = Seletivo; `t` = CBS + IBS; `pc` = PIS + Cofins; `q` = IPI.

| Situação | Preço final por real líquido (`k`) |
|---|---|
| Hoje, mercadoria | `(1 + q) ÷ ((1 − a) × (1 − pc))` |
| Hoje, serviço, ISS dentro da base do PIS e da Cofins | `1 ÷ (1 − aISS − pc)` |
| Hoje, serviço, ISS fora | `1 ÷ ((1 − aISS) × (1 − pc))` |
| Reforma, CBS e IBS dentro da base do ICMS ou ISS | `(1 + i) × (1 + t) × g` |
| Reforma, fora da base | `(1 + i) × (t + g)` |
| 2033 | `(1 + i) × (1 + t)` |
| Vendedor do Simples | `1 ÷ (1 − efetiva)` |

## Contra a calculadora oficial

A Receita Federal publica o código da [calculadora da reforma](https://github.com/ReceitaFederal/calculadora-rtc-regime-regular). O projeto sobe essa calculadora na versão fixada em [`dados/manifesto.json`](../dados/manifesto.json), manda as mesmas vendas para as duas e exige diferença zero em cada tributo.

**Resultado em 24/12/2026** ([execução](https://github.com/ixdarlan/simulador-reforma-tributaria/actions/runs/51665916765), versão 1.7.3 da oficial):

| | |
|---|--:|
| Valores comparados e iguais | **1.648** |
| Diferenças | **0** |
| Classificações comparadas | 62 de 64 |

São vendas de R$ 1,00 a R$ 1.000.000,00, com as alíquotas de março de 2027 e de 2033, mais cinco produtos com Seletivo. Como a oficial não tem alíquota futura, a comparação informa a ela a mesma alíquota que o programa usa: prova a conta e as reduções, não a alíquota.

Ficaram fora as classificações `200022` (venda para a Zona Franca de Manaus) e `200024` (venda para as Áreas de Livre Comércio), porque a oficial exige para elas dados que o programa não pede.

**Produtos no limite das listas com desconto.** Oito também vão para as duas, cada um em uma lista. Elas aceitam peito de frango e hortaliça congelada, e recusam foie gras, salmão, lagosta, casca de cítrico e prótese de membro. Só discordam na carne de tilápia: a lei dá alíquota zero, e a base oficial recusa ([pontos em aberto](pontos-em-aberto.md), A31).

O mesmo fluxo refaz `classificacao.json`, `ncm.json` e `nbs.json` a partir da base oficial e confere que saem idênticos aos do repositório. Ele roda toda semana.

## O que nenhuma prova cobre

- **A calculadora oficial não calcula ICMS, ISS, PIS e Cofins.** Esses são conferidos pelos casos à mão e pelo sorteio, ou seja, por contas do próprio projeto.
- **As alíquotas de 2029 em diante não existem.** A conta está certa para a alíquota suposta; a alíquota pode mudar.
- **Interpretação da lei.** Se a leitura de um artigo estiver errada, os testes passam do mesmo jeito. Por isso cada linha da memória mostra a norma usada, e as dúvidas estão em [pontos em aberto](pontos-em-aberto.md).
- **ICMS de cada estado.** A tabela vem de fonte secundária e serve de sugestão: confira a do seu produto.

## Repetir em casa

```powershell
dotnet test
dotnet run --project src/Simulador.Cli -- verificar
```
