# Metodologia

Todas as fórmulas do programa. As normas estão em [legislação](legislacao.md), as alíquotas na [tabela gerada pelo programa](gerado/aliquotas.md) e os resultados completos nos [exemplos calculados](gerado/exemplos.md). A prova de que as contas fecham está em [validação](validacao.md).

```mermaid
flowchart LR
  A["Preço de hoje"] --> B["Tira ICMS ou ISS, PIS e Cofins"]
  B --> N["Preço líquido (N)"]
  N --> C["Soma o Seletivo"]
  C --> D["Base da CBS e do IBS"]
  D --> E["Soma CBS e IBS"]
  E --> F["Soma o ICMS ou ISS que restou"]
  F --> G["Preço final do período"]
```

## 1. Convenções

| Símbolo | Significado |
|---|---|
| `VO` | Valor da operação = produto + frete + seguro + outras despesas − desconto incondicional |
| `N` | Preço líquido: o que sobra para quem vende, sem os tributos da venda |
| `PF` | Preço final: o que o comprador paga |
| `T` | Tributos da venda = PF − N |
| `aX` | Alíquota do tributo X, em fração (18% = 0,18) |
| `fator` | Parte do ICMS e do ISS que ainda vale no ano: 1; 0,9; 0,8; 0,7; 0,6; 0 |
| `arred2` · `arred4` | Arredonda para 2 casas (dinheiro) · 4 casas (alíquota em %) |

**Arredondamento** (o mesmo da calculadora oficial):
1. Metade para o par: 0,225 vira 0,22 e 0,235 vira 0,24.
2. As contas internas não arredondam. Só arredonda o número que aparece.
3. O número que aparece é o que segue para o passo seguinte.
4. Alíquota com redução: 4 casas. Valor: 2 casas.
5. O IBS é a soma do estadual com o municipal, cada um já arredondado.
6. Total da nota = soma dos itens como aparecem.

## 2. Hoje: mercadoria

| Passo | Fórmula | Base legal |
|---|---|---|
| 1 | `VO = vProd + vFrete + vSeguro + vOutras − vDesconto` | LC 87, art. 13, § 1º |
| 2 | `vIPI = arred2(VO × aIPI)` | RIPI, art. 190; RSF 1/2017 |
| 3 | `baseICMS = arred2((VO + vIPI se entrar) × (1 − redução da base))` | LC 87, art. 13, § 2º |
| 4 | `vICMS = arred2(baseICMS × alíquota)` | LC 87 |
| 5 | `vDIFAL = arred2(baseICMS × (aInterna do destino − aInterestadual))`, só para não contribuinte. Nunca negativo | Convênio 236/21 |
| 6 | `vFCP = arred2(baseICMS × aFCP)` | Lei de cada estado |
| 7 | `basePC = VO − vICMS − vDIFAL − vFCP` | Tema 69; STJ 1.372 |
| 8 | `vPIS = arred2(basePC × aPIS)` · `vCofins = arred2(basePC × aCofins)` | Leis 10.637, 10.833, 9.715 e 9.718 |
| 9 | `N = VO − vICMS − vDIFAL − vFCP − vPIS − vCofins` | — |
| 10 | `PF = VO + vIPI` | — |

**Qual alíquota no passo 4:**

| Venda | Alíquota |
|---|---|
| Dentro do estado | Interna |
| Para outro estado, comprador contribuinte | Interestadual |
| Para outro estado, consumidor final | Interestadual para a origem; DIFAL e FCP para o destino |

**Contribuinte**, aqui, é a empresa que compra para revender ou usar na produção. Pessoa física, governo e empresa que compra para uso próprio entram como consumidor final. Se essa empresa for contribuinte do ICMS, quem deve o DIFAL é ela: o programa não calcula essa parte e avisa.

**O IPI entra na base do ICMS?** Não, se as três condições valem: comprador contribuinte, compra para revender ou industrializar, e os dois tributos incidem. Senão, entra.

**PIS/Cofins do vendedor:** Lucro Real, 1,65% e 7,6%. Lucro Presumido, 0,65% e 3%.

**Pelo código do produto** (mercadoria, fora do Simples), até 28/02/2027:

| O produto | PIS e Cofins | Base legal |
| --- | --- | --- |
| Na Lei 10.925 e no Anexo I da LC 214 (arroz, feijão, café, carnes) | Zero | Lei 10.925/2004, art. 1º |
| Só na Lei 10.925 (papel higiênico, óleo de soja, trigo) | 10% da alíquota normal, desde 01/04/2026 | LC 224/2025, arts. 4º e 14, I |
| Hortícolas, frutas e ovos do Anexo XV da LC 214 | Zero | Lei 10.865/2004, art. 28, III |
| Fora das duas leis, mesmo que no Anexo I (arroz quebrado, sal) | Normal | — |

Onde a lei cobre o código só em parte (pão, queijo, leite pasteurizado), o programa pergunta, e a venda fica sem conta até a resposta. A escolha feita na venda vale mais que a regra. Na EFD-Contribuições, o que o arquivo declara cede à lei, com aviso; benefício daquela venda (CST 07, 08, 09 e venda para a Zona Franca) continua como declarado. A tabela está em [`dados/parametros/pis-cofins.json`](../dados/parametros/pis-cofins.json).

A tabela não traz as outras leis de alíquota zero (por exemplo, livros, Lei 10.865/2004, art. 28, VI): esses produtos saem com a alíquota normal, e a escolha é em PIS e Cofins.

Monofásicos pelo código do produto, fora do Simples, até 28/02/2027:

| O produto | Indústria ou importador | Quem revende | Base legal |
| --- | --- | --- | --- |
| Perfumaria e higiene | 2,2% + 10,3% | Zero | Lei 10.147/2000, arts. 1º e 2º |
| Remédios | 2,1% + 9,9% | Zero | Lei 10.147/2000, arts. 1º e 2º |
| Autopeças | 2,3% + 10,8%; para fabricante, 1,65% + 7,6% | Zero | Lei 10.485/2002, art. 3º |
| Pneus e câmaras | 2% + 9,5% | Zero | Lei 10.485/2002, art. 5º |
| Águas, refrigerantes e cervejas | 2,32% + 10,68%; para varejista ou consumidor, 1,86% + 8,54% | Zero no varejo; no atacado, como a indústria, com crédito da compra | Lei 13.097/2015, arts. 14, 17, 25, 28, 30 e 31 |

A venda fica sem conta até se saber o papel de quem vende (fabrica ou importa, atacado ou varejo) e, em bebidas e autopeças vendidas a empresa, o que o comprador faz. Na empresa, o papel é respondido uma vez por tipo de produto. Na compra, a pergunta é sobre o fornecedor, em "Nos monofásicos, o fornecedor": se ele fabrica ou importa, o preço de compra muda; se revende, o atacado ou varejo só importa em bebidas. Em bebidas, fábrica e importador são respostas separadas: o Seletivo do importador já está no custo, e só o da fábrica entra na venda dela. Sem a resposta, a compra fica fora da conta, e a página diz onde responder. O que a própria compra diz vale mais que a resposta do tipo. Quem compra para uso próprio paga como o consumidor. "Fabricante", nas autopeças, é o fabricante dos veículos e máquinas do art. 1º ou das autopeças da Lei 10.485, comprando para essa produção; outra fábrica paga 2,3% e 10,8%. "Varejo", nas bebidas, é quem teve 75% ou mais da receita do ano anterior de consumidor final (Lei 13.097, art. 17), e empresa ligada à fabricante não tem o zero. Ficam fora da conta a redução das cervejas especiais (Lei 13.097, art. 26) e a montadora que revende autopeça, que paga 2,3% e 10,8%. O corte de 10% da LC 224 na revenda é uma leitura à escolha em Hipóteses, e o padrão é não aplicar ([pontos em aberto](pontos-em-aberto.md), A41). Combustíveis, cigarros e veículos não têm regra: escolha a alíquota em PIS e Cofins. No Simples, a revenda de monofásico sai do DAS sem o PIS e a Cofins enquanto o monofásico existe (LC 123, art. 18, § 4º-A, I): no Anexo I, com R$ 600.000,00 em 12 meses, o DAS de uma venda de R$ 1.000,00 é R$ 60,76, e não R$ 71,90. Quando a CBS começa, o DAS volta inteiro, e o preço que deixa sobrar o mesmo sobe. Em bebidas isso vale só para o varejo, porque o atacado paga dentro do DAS; sem saber se é atacado ou varejo, a conta paga o DAS inteiro e avisa. Na empresa, o DAS do mês é um só, e o PIS e a Cofins saem só da receita monofásica. Quem fabrica ou importa e é do Simples também tira o PIS e a Cofins do DAS, mas os paga à parte, pelas alíquotas do produto (LC 123, art. 18, § 4º-A, I, e § 12): no Anexo II, com R$ 600.000,00 em 12 meses, a venda de R$ 1.000,00 de perfume paga R$ 66,14 no DAS e R$ 125,00 à parte. A conta à parte usa o preço inteiro, sem crédito das compras; não tirar o ICMS dessa base é interpretação, porque não há norma sobre o ICMS pago no DAS. Em bebidas a alíquota está em aberto, e a conta mostra o DAS inteiro e avisa. Na autopeça, sem a resposta sobre o que o cliente faz, também. A Receita manda usar o Anexo II; quem está no I é avisado, e o programa não troca sozinho. Quando a regra do produto depende de confirmação, a venda pergunta "É da lista?"; sem resposta, vale o DAS inteiro, com aviso. Que o atacado de bebidas paga o PIS e a Cofins dentro do DAS é interpretação nossa. Sem a resposta que falta, Comparar, a comparação de fornecedores e o preço para sobrar não mostram número, nem o de hoje. Na comparação de fornecedores, o atacado ou varejo só é perguntado em bebidas: nos outros monofásicos a revenda é zero nos dois.

## 3. Hoje: serviço

| Passo | Fórmula | Base legal |
|---|---|---|
| 1 | `VO = preço do serviço + outras despesas − desconto incondicional` | LC 116, art. 7º |
| 2 | `vISS = arred2(VO × aISS)`, com aISS de 2% a 5% | LC 116, arts. 8º e 8º-A |
| 3 | `basePC = VO`, ou `VO − vISS` com a opção do Tema 118 ligada | Tema 118 (A14) |
| 4 | `vPIS` e `vCofins` como na mercadoria | — |
| 5 | `N = VO − vISS − vPIS − vCofins` · `PF = VO` | — |

Em obra, o material aplicado sai da base do ISS (art. 7º, § 2º). O programa não trata esse caso.

**Serviço que hoje não paga ISS.** Pelo código NBS, o programa sugere o imposto certo e diz por quê. Dá para trocar: o frete dentro da cidade, por exemplo, paga ISS.

| Serviço | Paga hoje | PIS e Cofins | De um estado para outro | Base legal |
|---|---|---|---|---|
| Frete entre cidades | ICMS | Do regime | 7% ou 12% | LC 87, art. 2º, II; RSF 22/1989 |
| Frete aéreo entre cidades | ICMS | Do regime | 4% | LC 87, art. 2º, II; RSF 95/1996 |
| Passageiros entre cidades, por terra ou água | ICMS | Cumulativos | A alíquota interna de onde a viagem começa | LC 87, arts. 2º, II, e 11, § 8º |
| Passagem aérea nacional | Nenhum dos dois | Cumulativos | — | STF, ADI 1.600 |
| Telefonia, internet e TV por assinatura | ICMS | Cumulativos | A alíquota interna do destino | LC 87, art. 2º, III |
| Aluguel de imóvel | Nenhum dos dois | Do regime | — | LC 116, lista de serviços |
| Aluguel de bens móveis | Nenhum dos dois | Do regime | — | STF, Súmula Vinculante 31 |

- Com ICMS, valem os passos 3 a 9 da mercadoria, sem IPI e sem DIFAL. Com nenhum dos dois, `basePC = VO` e `N = VO − vPIS − vCofins`. Na reforma, a segunda conta não tem os passos 6 a 8 da seção 4.
- **Cumulativos** quer dizer 0,65% e 3% mesmo no Lucro Real (Lei 10.833, art. 10, VIII, XII e XVI).
- **Na internet, PIS e Cofins acompanham o ICMS.** Com ICMS, ela é tratada como telecomunicação, que é cumulativa. Sem ICMS, como conexão, que no Lucro Real paga 9,25% ([SC Cosit 2/2021](https://normas.receita.fazenda.gov.br/sijut2consulta/link.action?visao=anotado&idAto=115051)).
- O ICMS de telefonia, internet e TV não dá crédito a quem só usa o serviço (LC 87, art. 33, IV).
- O estado pode ter alíquota própria para o serviço. O programa sugere a padrão e avisa.
- Transporte internacional não tem regra própria aqui: entra como serviço comum, com ISS.

## 4. Reforma

O ponto de partida é o preço líquido `N`, igual ao de hoje.

| Passo | Fórmula | Base legal |
|---|---|---|
| 1 | `vIS = arred2(N × aIS)`. **Só quando o vendedor é o fabricante.** Na importação, o Seletivo é pago na entrada no país e já está no custo | LC 214, 409 a 424; Lei 15.588 |
| 2 | `baseNova = N + vIS` | LC 214, art. 12 |
| 3 | `aliqEfetiva = arred4(alíquota × (1 − redução) × (1 − redutor do governo))`, para cada tributo | LC 214, arts. 14 a 18 e 472 |
| 4 | `vCBS = arred2(baseNova × CBS)` | LC 214 |
| 5 | `vIBS = arred2(baseNova × IBS do estado) + arred2(baseNova × IBS do município)` | LC 214 |
| 6 | `aAno = arred4(aICMS × fator)`, ou a do ISS | LC 214, 501 e 508 |
| 7 | `baseVelha = arred2((baseNova + vCBS + vIBS) ÷ (1 − aAno))`. Com a opção "fora da base", sem `vCBS` e `vIBS` | LC 87, art. 13; A9 |
| 8 | `vICMS = arred2(baseVelha × aAno)`, ou `vISS` | — |
| 9 | `PF = baseNova + vCBS + vIBS + vICMS` | — |

**Detalhes que mudam o resultado:**
- **2026 e jan–fev/2027:** CBS de 0,9% e IBS de 0,1% são calculados sobre `N` e aparecem na nota, mas não somam ao preço. O preço é o de hoje.
- **Base do ICMS reduzida:** `baseVelha = dentro ÷ (1 − aAno × (1 − r)) × (1 − r)`, em que `dentro` é o que está entre parênteses no passo 7.
- **Interestadual para consumidor final:** a divisão usa a alíquota interna do destino mais o FCP. Depois o valor é repartido entre origem, destino e fundo.
- **Interestadual para contribuinte:** usa só a interestadual.
- **IPI:** zero a partir de março de 2027. Os incentivados da Zona Franca que continuarão com IPI ainda não estão no programa.
- **Redução de 100%:** CBS e IBS ficam zero, mas a venda não dá crédito ao comprador.

## 5. Comparação

### 5.1 As duas pontas do preço

| Hipótese | O que fica parado | O que muda |
|---|---|---|
| **Repassar tudo** | O preço líquido `N` | O preço final |
| **Segurar o preço** | O preço final `PF` | O preço líquido |

Para segurar o preço, o programa acha o `N` que leva ao `PF`:
1. Calcula `k`, o quanto o preço cresce por real líquido ([validação](validacao.md#as-duas-formas-de-calcular)).
2. `N₀ = arred2(PF ÷ k)`.
3. Testa `N₀` e os 6 centavos para cada lado, refazendo a conta inteira, e fica com o que mais se aproxima. Em empate, o maior `N`.
4. Se sobrar centavo, mostra como "sobra de arredondamento". Nas 6.000 vendas sorteadas dos testes, nunca passou de 2 centavos.

### 5.2 Carga
- **Por fora** = `T ÷ N`. É como a reforma mostra: 27,91%.
- **Por dentro** = `T ÷ PF`. É como o ICMS mostra hoje.
- `por dentro = por fora ÷ (1 + por fora)`.

| Por fora | Equivale, por dentro, a |
|--:|--:|
| 1% | 0,99% |
| 10,5% | 9,50% |
| 26,5% | 20,95% |
| 27,91% | 21,82% |
| 29,2% | 22,60% |

A tela sempre diz qual das duas está mostrando. Comparar "18% de ICMS" com "27,91% de IVA" sem converter é o erro mais comum.

### 5.3 Custo de quem compra
`custo = PF − créditos`

| Comprador | Créditos hoje | De mar/2027 a 2032 | 2033 |
|---|---|---|---|
| Pessoa física, governo, empresa do Simples | — | — | — |
| Lucro Real, para revender ou usar como insumo | ICMS + 9,25% × (preço − ICMS da nota) | ICMS + CBS + IBS | CBS + IBS |
| Lucro Presumido, para revender ou industrializar | ICMS | ICMS + CBS + IBS | CBS + IBS |
| Lucro Real ou Presumido, para uso da própria empresa | — | CBS + IBS | CBS + IBS |

- Em "A conta" e no PDF, `Créditos de quem compra` e `Custo de quem compra` são as duas últimas linhas, com a norma de cada crédito. Quem não toma crédito não tem essas linhas: o custo é o preço final.
- ISS nunca dá crédito. Uso pessoal de sócio ou empregado também não (LC 214, art. 57).
- IPI: quem industrializa toma crédito; quem revende, não. O programa trata o comprador como quem revende.
- Serviço dá 9,25% hoje só quando é insumo de quem compra. O programa pergunta. O frete dá também o ICMS.
- Vendedor do Simples: o crédito segue a seção 6.4.
- Operações sem direito a crédito (bares, hotéis, redução de 100%): crédito zero de CBS e IBS.

### 5.4 Comparar duas vendas com o crédito das compras

Sem compras informadas, a comparação é só sobre a venda, e a tela diz "antes dos créditos das compras". Com o valor das notas e o ICMS delas, o crédito entra nos dois lados, pelo mesmo valor, com o preço do fornecedor mantido em todos os períodos:

| Quem vende | Até fevereiro de 2027 | De março de 2027 em diante |
|---|---|---|
| Lucro Real | ICMS da nota e PIS e Cofins de 9,25% sobre o valor sem o ICMS | ICMS da nota até 2032 e CBS e IBS destacados |
| Lucro Presumido | ICMS da nota | ICMS da nota até 2032 e CBS e IBS destacados |
| Simples, dentro do DAS | Nenhum | Nenhum |

Cada tributo abate só o seu débito (ICMS, PIS e Cofins, CBS, IBS). O que passa é saldo credor, em linha separada. Venda sem ICMS não usa o ICMS da compra (LC 87, art. 20, § 3º). A conta supõe compra para revenda ou insumo, de fornecedor do regime normal, pagando CBS e IBS cheios. Ficam fora: energia, aluguel e máquinas; o fornecedor do Simples; o crédito de bebidas pelo valor da nota (Lei 13.097, art. 30); e a anulação do crédito em venda isenta ou imune (LC 214, art. 51). As compras não são gravadas no arquivo da comparação.

Até fevereiro de 2027, quem é do Lucro Real e compra para revender também não toma os 9,25% de PIS e Cofins do monofásico comprado de fornecedor do Simples: fica só o ICMS (Leis 10.637 e 10.833, art. 3º, I, "b"). Vale também em Uma venda, Fornecedores, Empresa e no PDF do contrato. Quem usa o produto na produção perde o crédito só quando o PIS e a Cofins saem do DAS do fornecedor; mantém quando ele fabrica ou importa, ou é atacadista de bebidas (interpretação do art. 3º, § 2º, II). O crédito próprio de quem compra como atacadista de bebidas ainda não é calculado: a conta mostra zero e avisa. Produto cujo código pede confirmação segue com os 9,25%, com aviso.

## 6. Simples Nacional

### 6.1 Alíquota efetiva
`efetiva = (receita de 12 meses × nominal − parcela a deduzir) ÷ receita de 12 meses` (LC 123, art. 18, § 1º-A)

A receita de 12 meses, a partir de 2027, exclui o mês anterior ao da apuração. Empresa que vende serviço do Anexo V vai para o III quando a folha é 28% ou mais da receita (Fator R).

### 6.2 Divisão
`percentual do tributo = efetiva × repartição da faixa` · `valor = arred2(receita do mês × percentual)`

A repartição muda em 2027, 2029, 2030, 2031, 2032 e 2033. Acima de R$ 3,6 milhões em 12 meses, ICMS, ISS e IBS saem do DAS e são pagos pelo regime normal.

### 6.3 Teto do ISS
Quando o ISS efetivo passa de 5% (4,5% em 2029; 4%; 3,5%; 3% em 2032), ele para no teto. O que passa vai para os outros tributos, nos percentuais da lei. Acontece na 5ª faixa: no Anexo III, com efetiva acima de 14,92537%; no Anexo IV, acima de 12,5%.

### 6.4 Crédito de quem compra
| Período | CBS e IBS, ou PIS/Cofins | ICMS |
|---|---|---|
| Hoje | Lucro Real toma 9,25% do valor | O ICMS efetivo dentro do DAS |
| De março de 2027 em diante | Só o que está no DAS, para qualquer empresa do regime regular | O ICMS efetivo dentro do DAS, até 2032 |

### 6.5 Vale a pena pagar CBS e IBS por fora?
Para quem vende a consumidor final, com o preço fixo. `d` = CBS e IBS dentro do DAS; `i` = ICMS ou ISS dentro do DAS, que sai da base (A16); `t` = CBS + IBS do regime regular; `c` = compras com crédito, sem impostos. Tudo como fração da receita:

`empata quando c = (1 − i) ÷ (1 + t) − d ÷ t`

Quem tem uma empresa conhece as compras pelo valor da nota, com os impostos. É esse o número que a tela mostra:

`c pelo valor da nota = c × (1 + t) ÷ (1 − ICMS das compras × parte do ICMS que resta no ano)`

| Ano | CBS + IBS no DAS (`d`) | ICMS no DAS (`i`) | CBS + IBS por fora (`t`) | Compras para empatar, sem impostos (`c`) | Pelo valor da nota, com ICMS de 18% |
|---|--:|--:|--:|--:|--:|
| 2027 (mar–dez) | 1,1144% | 2,4086% | 10,5% | 77,7% da receita | **104,7%** da receita |
| 2029 | 1,3553% | 2,1678% | 11,08% | 75,8% da receita | **100,5%** da receita |
| 2031 | 1,8370% | 1,6861% | 14,82% | 73,2% da receita | **96,2%** da receita |
| 2033 | 3,5231% | — | 27,91% | 65,6% da receita | **83,9%** da receita |

*Exemplo do Anexo I com receita de R$ 600.000,00 em 12 meses. Abaixo desse nível de compras, ficar no DAS é melhor. Acima de 100%, as compras sozinhas não bastam. O programa usa o ICMS padrão do estado de quem vende. A conta não inclui o efeito de vender para empresa que quer crédito, que puxa para o outro lado.*

Para quem vende a empresa, a tela "Simples por fora" conclui com dois reajustes do preço nas vendas para empresas. São **estimativa e método de cálculo, não regra legal**, e supõem as mesmas quantidades e a mesma faixa do Simples. `D` = por fora menos dentro; `s` = parte das vendas para empresas; `R` = receita do mês; `e` = alíquota efetiva; `x = (1 − i) × t ÷ (1 + t)`:

- Crédito a mais dos clientes: `(CBS e IBS por fora − d × R) × s`.
- Reajuste que empata para quem vende: `D ÷ (s × R × (1 − (e − d) − x))`.
- Reajuste máximo que o cliente aceita sem perder: `(1 − i − d) ÷ (1 − i − x) − 1`, para o cliente que também credita o ICMS. Em serviço, `i` sai desta fórmula (vale zero): o ISS não dá crédito ao cliente.

Com `s` igual a zero não há reajuste: o cliente não tem crédito.

**Preço do fornecedor.** A lei não diz se o fornecedor muda o preço quando a empresa sai do DAS. A tela "Simples por fora" e a conta da empresa do Simples, dentro ou fora do DAS, mantêm o preço de compra de hoje.

**Repassar e contratos, por fora.** Na conta da empresa e nos contratos de quem paga CBS e IBS por fora, repassar tudo é subir o preço até a venda deixar, depois dos impostos, o mesmo que hoje: `preço = o que sobra hoje ÷ parte do preço que sobra por fora`. O preço de dentro do DAS não serve, porque lá ele não muda. Este preço não desconta o crédito das compras, que fica com a empresa. Por isso, para a empresa sobrar o mesmo de hoje, o reajuste necessário pode ser menor: veja "Vendas que empatam".

### 6.6 Uma venda só
O programa aplica a alíquota efetiva à venda:

1. Hoje: `valor do tributo = arred2(VO × percentual do tributo)` · `N = VO − soma` · `PF = VO`.
2. Na reforma: `PF = arred2(N ÷ (1 − efetiva do período))`, com a divisão nova sobre esse `PF`.

Como a efetiva não muda, **o preço também não muda**. A exceção é a 6ª faixa em 2027 e 2028, que fica 0,1 ponto menor: com receita de 4,8 milhões, R$ 1.000,00 viram R$ 998,88. O que muda é a divisão, e com ela o crédito de quem compra:

| Venda de R$ 1.000,00 | 2026 | 2027–2028 | 2029 | 2033 |
|---|--:|--:|--:|--:|
| IRPJ | 3,95 | 3,95 | 3,95 | 3,95 |
| CSLL | 2,52 | 2,52 | 2,52 | 2,52 |
| CPP | 30,20 | 30,20 | 30,20 | 30,20 |
| PIS | 1,98 | — | — | — |
| Cofins | 9,16 | — | — | — |
| CBS | — | 11,02 | 11,14 | 11,14 |
| ICMS | 24,09 | 24,09 | 21,68 | — |
| IBS | — | 0,12 | 2,41 | 24,09 |
| **Total no DAS** | **71,90** | **71,90** | **71,90** | **71,90** |
| Preço líquido | 928,10 | 928,10 | 928,10 | 928,10 |
| Preço final | 1.000,00 | 1.000,00 | 1.000,00 | 1.000,00 |

*Empresa do Anexo I com R$ 600.000,00 em 12 meses.*

- IRPJ, CSLL e contribuição previdenciária (CPP) estão no DAS, mas a reforma não mexe neles.
- Não há DIFAL na venda a consumidor de outro estado ([legislação](legislacao.md)).
- Acima de R$ 3,6 milhões, ICMS, ISS e IBS ficam fora do DAS. A tela avisa e mostra só a parte de dentro.

## 7. O mês da empresa
Cada produto vendido, cada compra e cada despesa é uma operação das seções 2 a 6, com o valor do mês. A empresa soma. Nenhum imposto tem fórmula nova, salvo o DAS, que é calculado sobre a receita somada.

| Número | Conta |
|---|---|
| Imposto a recolher | `débito das vendas − crédito das compras`, imposto a imposto, sem ficar negativo |
| Saldo credor | o que passa quando o crédito é maior que o débito |
| Compras depois do crédito | `compras − créditos` |
| Sobra do mês | `vendas − compras − impostos a recolher`: o dinheiro do mês, sem o saldo credor. No CSV, a linha de sempre continua somando o saldo, e a sobra da tela vai no fim |
| Vendas que empatam no caixa | `f` × vendas de cada período, onde `f × vendas − compras − Σ máx(0, f × débito − crédito) = sobra de hoje`: mesma quantidade, todos os preços reajustados no mesmo tanto, cada tributo abatendo só o seu crédito. É método do programa, não regra legal |
| Preço para sobrar igual | o preço de um produto que deixa a mesma sobra de hoje, com a compra de mesmo nome |

**Saldo credor, como volta.** CBS e IBS abatem os meses seguintes ou são devolvidos a pedido, para usar em até 5 anos, com análise em até 180 dias ou menos em alguns casos (LC 214, arts. 39, 40, 53 e 54); quem está por fora e recebe a devolução não volta ao DAS no mesmo ano nem no seguinte (art. 41, § 5º). O ICMS abate os meses seguintes, em até 5 anos (LC 87, art. 23), e o que sobrar no fim de 2032, homologado, abate o IBS em 240 parcelas mensais (LC 227, arts. 132 a 137). PIS e Cofins abatem os meses seguintes, e o que restar na extinção abate a CBS (LC 214, art. 378). O programa não calcula as 240 parcelas: o saldo de um mês típico não diz quanto haverá em 2032.

**Fornecedores.** O imposto deles também muda, e com ele o preço de compra. O repasse vai de 0% a 100%: `preço = preço de hoje + repasse × (preço com tudo repassado − preço de hoje)`. Na empresa do Simples o repasse não se aplica: a conta mantém o preço de compra de hoje (seção 6.5), e o percentual informado fica guardado no arquivo.

A tela Fornecedores diz quem tem o menor custo depois do crédito em cada período, e em que ano o menor custo muda de proposta. Não entram IPI, redução de base do ICMS, FCP nem a alíquota de produto importado.

**Caixa.** Hoje, do meio do mês da venda até o vencimento passam cerca de 45 dias. Quando o banco separar CBS e IBS no pagamento, esse dinheiro deixa de girar: `−(CBS + IBS das vendas) × (45 − dias que o cliente leva para pagar) ÷ 30`. É uma vez só, e é estimativa.

**Estoque.** O PIS e a Cofins que já estão no preço do estoque de 28/02/2027 (31/12/2026 se a cobrança começar em janeiro) voltam como crédito contra a CBS, em 12 parcelas iguais (LC 214, art. 381). O que conta é como o item foi comprado, não como é vendido.

- **Lucro Presumido.** Entra o estoque todo, menos o comprado com alíquota zero ou isenção. A cesta básica sai, também a que paga os 10% da LC 224 (§ 7º do art. 4º). Sem a lista de itens, a conta é sobre o estoque inteiro.
- **Lucro Real.** Entram só os itens com PIS e Cofins cobrados na indústria ou na importação (art. 381, II): remédios, perfumaria, autopeças, pneus, veículos, máquinas e cigarros. Quem responde que fabrica ou importa o tipo do produto não o comprou assim, e o item não entra. O resto já deu crédito na compra. O programa acha esses itens pelo NCM: sem a lista, não há conta.
- **Pelo NCM.** O que o código diz ter alíquota zero, e a bebida fria, ficam fora mesmo que o item esteja marcado. Vale o código inteiro, de 8 dígitos. Quando a lei cobre só parte do código, o programa não decide: no Presumido o item segue a marca da pessoa, e no Real fica fora. O que pode ser bebida fria (2201.10, 2202.99 e 2106.90.10) vem desmarcado da importação e da colagem.
- **Fora desta conta.** Bebidas frias têm crédito próprio, o PIS e a Cofins informados na nota (Lei 15.588/2026, art. 39), que o programa ainda não calcula. Também não calcula a parte com crédito vedado por receita cumulativa (art. 381, III) nem o valor pago na importação (§ 3º, II): desmarque o item importado pela empresa, que o programa não calcula. Desmarque também o usado e o comprado de pessoa física, que não dão crédito (§ 1º, I). Cigarrilha divide o código com o charuto e não é reconhecida.

- **Conta**, como na [Nota Técnica EFD-Contribuições 13/2026](https://www.gov.br/sped/pt-br/assuntos/escrituracoes-digitais/efd-contribuicoes/documentos-tecnicos/nota-tecnica-013_2026-alteracoes-efd-contribuicoes-para-rtc-2027.pdf/@@display-file/file): `base = estoque ÷ 12`, `PIS = base × 1,65%`, `Cofins = base × 7,6%`, `parcela = PIS + Cofins` e `total = parcela × 12`. Cada passo é arredondado em 2 casas, com o meio para cima: é uma convenção do programa, porque a nota não define o arredondamento.
- **Quando.** O crédito é pedido de março a agosto de 2027 (de janeiro a junho se a cobrança começar em janeiro). Um mês fora do prazo é trazido para dentro dele, com aviso. As datas de março vêm das Perguntas e Respostas da Receita de 30/12/2026; o art. 381 da LC 214 ainda fala em 1º/01 e fim de junho. A primeira parcela vem no mês seguinte ao do pedido, e a última, 12 meses depois dele. Sem escolha, o programa usa o primeiro mês de cobrança da CBS, e o número sai como interpretação. Com o mês escolhido, sai como informado.
- **Limite.** A parcela é usada antes dos créditos das compras (LC 214, art. 382) e abate o débito de CBS das vendas. O que passa do débito do mês, ou cai em mês sem CBS, aparece como não abatido neste mês: não é somado ao seguinte (A40).
- **Fora da sobra.** A parcela não entra na sobra do mês nem no a recolher da Visão geral, porque acaba. Cada período é um mês típico: a tela diz quantas parcelas caem em cada ano.

**Máquinas.** O crédito de CBS e IBS vem inteiro na compra: `custo = preço − CBS − IBS`. O de ICMS vem em 48 parcelas e aparece à parte. No Lucro Real, hoje, o PIS e a Cofins também voltam. Para quem está no Lucro Presumido, uma máquina de R$ 10.000,00:

| | Hoje | mar–dez/27 | 2029 | 2031 | 2033 |
|---|--:|--:|--:|--:|--:|
| Preço | 10.000,00 | 10.027,88 | 9.863,99 | 9.776,11 | 9.518,42 |
| Crédito na hora | — | 781,36 | 824,52 | 1.102,82 | 2.076,92 |
| **Custo** | **10.000,00** | **9.246,52** | **9.039,47** | **8.673,29** | **7.441,50** |

**Contratos.** Cada mês usa a regra do período em que começa. Depois de 2033, vale a de 2033.

- `a cobrar a mais = Σ meses × (preço para sobrar o mesmo − preço de hoje)`
- `a menos de sobra = Σ meses × (sobra de hoje − sobra com o preço travado)`

São contas diferentes: a primeira inclui o imposto sobre o próprio reajuste. Um serviço de R$ 10.000,00 por mês no Lucro Presumido, de janeiro de 2027 a dezembro de 2033, precisa cobrar R$ 72.755,50 a mais, ou deixa de sobrar R$ 60.347,88. Na compra, a conta é a do fornecedor.

**Exemplo.** Loja no Lucro Presumido, em São Paulo: vende R$ 100.000,00 em mercadorias, compra R$ 60.000,00 em mercadorias, R$ 5.000,00 em serviços e R$ 2.000,00 de energia, que não dá crédito de ICMS.

| Por mês | Hoje | mar/27 | 2033 |
|---|--:|--:|--:|
| Impostos a recolher | 10.193,00 | 11.305,66 | 7.899,13 |
| Sobra, repassando tudo | 22.807,00 | 27.675,56 | 28.302,20 |

A loja de exemplo do programa tem os mesmos totais em 12 produtos. Como cada produto arredonda o seu imposto, ela difere em alguns centavos.

## 8. Memória de cálculo e PDF

- **Venda.** O PDF leva a memória de cálculo de hoje até o período escolhido, com a norma de cada linha. Pode trazer o nome do cliente e de quem fez a conta.
- **Simples com cliente identificado.** O PDF não abre o detalhe do DAS. Dentro do DAS, a memória mostra só o crédito de quem compra, do qual se estima a receita de quem vende, e a tela avisa isso.
- **Contrato.** O PDF diz quem vende, quem compra e o produto, e traz a memória de um mês até o período. No Simples, a memória traz só o crédito de quem compra.
