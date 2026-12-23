# Validação

Como o projeto confere as próprias contas, e o que cada prova cobre.

| Prova | O que cobre | Onde |
|---|---|---|
| Casos resolvidos à mão | ICMS, DIFAL, FCP, ISS, IPI, PIS, Cofins, CBS, IBS, Seletivo e Simples | [testes/Simulador.Testes](../testes/Simulador.Testes) |
| Sorteio de 6.000 vendas | O passo a passo contra a forma fechada | [testes/Simulador.Testes](../testes/Simulador.Testes) |
| Calculadora oficial | Seletivo, CBS e IBS | [oraculo.yml](../.github/workflows/oraculo.yml) |
| Tabelas | Fonte, situação, vigência sem buraco, repartições que somam 100% | comando `verificar` |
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

<!-- resultado -->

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
