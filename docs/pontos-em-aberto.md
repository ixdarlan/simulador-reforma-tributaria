# Pontos em aberto

São **43 pontos** que as normas não resolviam em 27/12/2026. Para cada um: o que se sabe, o que falta e o que o programa faz enquanto isso. Na tela, a aba "Em aberto" mostra só os que mexem na venda simulada, com o efeito em reais. A partir da 2.0, a lista inteira também está no programa, no menu "Em aberto".

## 1. O que já dá para afirmar

Para não parecer que está tudo no ar:

- A cobrança começa em **01/03/2027**, enquanto valer o acordo homologado no STF.
- CBS de 2027: **10,4%**. IBS de 2027 e 2028: **0,05% + 0,05%**.
- ICMS e ISS caem para 90, 80, 70 e 60% de 2029 a 2032 e acabam em 2033.
- O IBS entra em 10, 20, 30 e 40% e chega a 100% em 2033.
- PIS e Cofins acabam quando a CBS começa.
- O Imposto Seletivo de 2027 tem lei, produtos e alíquotas.
- As tabelas do Simples de 2027 a 2033 estão na lei.
- As reduções por produto e serviço estão nos anexos da LC 214 e na base oficial.

## 2. Quanto isso pesa

| Venda de R$ 1.000,00 | Período | Preço final (padrão) | Se CBS/IBS ficarem fora da base do ICMS/ISS | Faixa entre os cenários de alíquota |
|---|---|--:|--:|--:|
| Mercadoria, Lucro Real, ICMS 18% | 2027 mar–dez | 1.002,78 | −17,15 | 0,00 |
| Mercadoria, Lucro Real, ICMS 18% | 2033 | 951,85 | 0,00 | −10,49 a +9,60 |
| Serviço, Lucro Presumido, ISS 5% | 2027 mar–dez | 1.062,55 | −5,05 | 0,00 |
| Serviço, Lucro Presumido, ISS 5% | 2033 | 1.168,45 | 0,00 | −12,87 a +11,79 |

Até 2032, o que mais pesa é a base do ICMS e do ISS (A9). Em 2033, é o tamanho da alíquota (A3 e A4).

## 3. Datas e alíquotas

| Nº | O que não está claro | O que se sabe | O que o programa faz | Quem decide |
|---|---|---|---|---|
| **A1** | Se o início fica mesmo em 01/03/2027 | O acordo está em vigor. O referendo tem 3 votos a favor e foi para o Plenário físico, sem data | Usa 01/03/2027. Opção de 01/01/2027 em Hipóteses | STF |
| **A2** | O que acontece com o cashback e o split payment em janeiro e fevereiro de 2027 | As páginas oficiais sobre a decisão não falam disso. O Simples já está resolvido: a [Resolução CGSN 200/2026](https://www.in.gov.br/web/dou/-/resolucao-cgsn-n-200-de-28-de-dezembro-de-2026-753087811) mantém nesses dois meses a sistemática de 31/12/2026 | O programa não calcula os dois. O Simples usa a tabela de 2026 | STF, Comitê Gestor do Simples |
| **A3** | CBS de 2028 em diante | Fixada ano a ano pelo Senado. Só 2027 saiu | 2028 repete 10,4%. De 2029 em diante, o cenário escolhido | Senado, com cálculo do TCU |
| **A4** | Tamanho do IBS de 2029 a 2033 | O ritmo está no ADCT. O nível é estimativa: 18,7% (CGIBS) ou 17,7% (Fazenda, primeira conta) | Três cenários e um personalizado. Pontos vazados | Senado, a partir de 2028 |
| **A5** | Quanto do IBS fica com o estado e quanto com o município | Não há número oficial | Divide pela arrecadação de 2025: ICMS 863 bi e ISS 155 bi. Dá 15,85% + 2,85% | Senado |
| **A6** | Se cada estado e município terá alíquota própria | Podem fixar por lei. Nenhuma saiu | Usa a de referência. Campo para informar outra | Estados e municípios |
| **A7** | O que acontece se a soma passar de 26,5% em 2033 | A LC 214 (art. 475) manda o governo propor corte de benefícios. Primeira avaliação com dados de 2030 | Cenário "Teto de 26,5%" mostra o efeito | Congresso |
| **A8** | Redutor das vendas ao governo depois de 2027 | 39,7% só para 2027 | Repete 39,7% até 2033, como projeção | Senado |

Em 2033, cada 0,1 ponto a mais de CBS ou IBS custa R$ 1,00 a cada R$ 1.000,00 de preço líquido.

## 4. Base de cálculo

| Nº | O que não está claro | O que se sabe | O que o programa faz | Quem decide |
|---|---|---|---|---|
| **A9** | Se CBS e IBS entram na base do ICMS e do ISS, de 2027 a 2032 | Nenhuma lei trata. Sete fiscos dizem que entram; contribuintes dizem que não ([legislação](legislacao.md)) | Entram, por padrão. Mostra sempre o valor do outro jeito | Congresso ou tribunais |
| **A10** | Se entram na base do IPI | Parecer da PGFN diz que não | Ficam fora | Receita |
| **A11** | Se CBS, IBS e IS entram na base do ICMS-ST de 2027 a 2032 | Os convênios são anteriores. A regra diz "tributos e outros encargos" | Não calcula substituição tributária | Confaz |
| **A12** | Se o FCP cai junto com o ICMS de 2029 a 2032 | A lei fala em alíquotas do ICMS. O FCP é um adicional dele | Cai na mesma proporção. Marcado como interpretação | Estados |
| **A13** | Como calcular o DIFAL de quem compra para uso próprio | Duas leituras da LC 87. Em R$ 1.000,00 (12% e 18%): 64,39 ou 73,17 | Não calcula. A tela avisa que quem paga é o comprador | Estados |
| **A14** | Desde quando o ISS sai da base do PIS e da Cofins | O STF tirou em 21/10/2026, por 6 a 5. Falta a modulação | Mantém dentro. Com a opção ligada: PIS/Cofins de 36,50 para 34,68 (−1,82); preço líquido de 913,50 para 915,32 | STF |
| **A15** | Produtos com alíquota zero de PIS/Cofins depois da LC 224 | Pagam uma parte desde 01/04/2026: 0,165% + 0,76%, ou 0,065% + 0,30%. Até 28/02/2027 o corte é de 10%. A LC 239/2026 (art. 15, I) sobe para 20% desde 01/03/2027, só para PIS e Cofins. Há ação no STF (ADI 8.002) | Cobra os 10% no que a Lei 10.925 zera e o Anexo I não inclui; a venda pode ser trocada | STF, Receita |
| **A16** | Qual é a base da CBS e do IBS quando a empresa do Simples paga por fora do DAS | A regra geral tira ICMS e ISS da base, mas no Simples eles estão dentro do DAS | Tira o valor do ICMS ou ISS que está no DAS. Marcado como interpretação. Só mexe no ponto de empate do Simples: sem tirar, o de 2027 passa de 104,7% para 107,6%, pelo valor da nota e com ICMS de 18% | CGIBS, Receita |
| **A17** | Como arredondar | Nenhuma norma fixa. A calculadora oficial usa metade para o par, por convenção dela | Metade para o par, com opção de metade para cima | CGIBS, Receita |

## 5. Produtos e regimes

| Nº | O que não está claro | O que se sabe | O que o programa faz | Quem decide |
|---|---|---|---|---|
| **A18** | Alíquotas do Seletivo de 2028 em diante | A lei de 2027 é transitória. O governo deve mandar projeto até 31/05/2027. De 2029 a 2033, o IS deve subir para compensar o ICMS | Repete as de 2027, como projeção | Congresso |
| **A19** | Regulamento do Seletivo | Falta fixar o arredondamento. Um decreto pode reduzir os fatores de conversão da lei | Usa os fatores da lei e 4 casas na alíquota | Receita |
| **A20** | Quais produtos continuam com IPI | Só os incentivados da Zona Franca. A lista estava em consulta até 09/12/2026 | IPI zero a partir de março, com aviso | Receita |
| **A21** | Regimes específicos: combustíveis, bancos e seguros, loteria, crédito presumido | Falta parte das alíquotas e dos percentuais | Não calcula. A tela avisa e explica o motivo. Plano de saúde e plano funerário têm conta: a redução é de 60%, sobre a mensalidade menos o que o plano gasta | Vários |
| **A22** | Cashback na prática | Percentuais na lei; a operação depende de regulamento | Não calcula | Receita, CGIBS |
| **A23** | Se o IS entra na receita bruta do Simples | A calculadora oficial deixou de fora; a nota técnica põe na fórmula | Deixa fora, como a calculadora | Comitê Gestor do Simples |
| **A24** | IBS das sociedades de futebol (SAF) | A tabela da lei e o art. 293 não batem | Não calcula | Congresso |
| **A25** | Crédito para quem compra de bares e hotéis | A lei veda. A base oficial marca que há | Segue a lei. Divergência registrada nos testes | Receita |
| **A31** | Se filé de merluza, linguado, garoupa, cação e outros peixes têm alíquota zero | A LC 214 (Anexo I) tira da cesta só salmonídeos, atuns, bacalhaus, hadoque e saithe. A base oficial recusa também estes: 43 códigos da posição 0304 | Segue a lei: zero, marcado como interpretação. Mostra o valor do outro jeito | Receita, CGIBS |
| **A32** | Se o acesso à internet paga ICMS hoje | Os estados cobram. A [Súmula 334 do STJ](https://arquivocidadao.stj.jus.br/index.php/sumula-334?sf_culture=pt_BR) diz que não cabe no provedor de acesso | Sugere ICMS, marcado "em disputa", e deixa trocar. Sem ICMS, o PIS e a Cofins de quem está no Lucro Real passam a 9,25%. Mostra o valor do outro jeito | STJ, estados |
| **A33** | Se salmão, atum, bacalhau, lagosta, ostra e outros pescados que a lei tira da cesta têm a redução do pescado in natura | Os Anexos I e VII tiram estes produtos da lista. O art. 137 dá redução de 60% ao pescado in natura e não repete a exclusão | Usa tributação integral, marcada como interpretação, e deixa trocar. Mostra o valor do outro jeito. Filé não entra: já passou por preparo | Receita, CGIBS |
| **A34** | Quais frutas de casca rija da posição 08.02 são "regionais" | O Anexo VII (item 14) dá redução de 60% e tira as não regionais. A lei não diz quais são. Castanha-de-caju e castanha-do-pará têm outro código, e a redução vale | Usa tributação integral, marcada como interpretação, e deixa trocar. Mostra o valor do outro jeito | Receita, CGIBS |

## 6. Operação e contexto

| Nº | O que não está claro | O que se sabe | O que o programa faz | Quem decide |
|---|---|---|---|---|
| **A26** | Quando o split payment passa a valer | Sem data fixada. A imprensa fala em uso opcional no segundo semestre de 2027 | Não muda o valor do imposto. Na página Caixa da empresa, estima quanto deixa de girar | Receita, CGIBS |
| **A27** | Efeito da regra fiscal da EC 143 | Pode limitar compensação de tributos federais. O crédito antigo de PIS/Cofins contra a CBS ficou a salvo | Nenhum efeito na venda | — |
| **A28** | Alíquota de ICMS e FCP de cada estado e produto | Tabela por estado de fonte secundária. Cada produto pode ter a sua | Sugere a do estado e deixa trocar. O que for digitado sai como "informado por você" | Estados |
| **A29** | Se o texto da lei no site está atualizado | Há trechos atrasados | Cada alíquota guarda a data em que foi lida | — |
| **A30** | Se a empresa vai repassar o imposto ao preço | Nenhuma norma diz. Depende do mercado | Mostra as duas pontas: repassar tudo ou segurar o preço | Quem vende |
| **A35** | Se o estoque que dá crédito de abertura continua a ser o de 31/12/2026 | O decreto e a nota técnica falam em inventário dessa data. Nada os alterou depois que a cobrança foi para março | Usa o estoque informado, em 12 parcelas iguais a partir do mês seguinte ao do pedido, abatidas só da CBS das vendas | Receita |
| **A36** | Se PIS e Cofins continuam em janeiro e fevereiro de 2027 | O acordo do STF leva a CBS para março. O [comunicado conjunto da Receita e do CGIBS de 24/12/2026](https://www.gov.br/receitafederal/pt-br/assuntos/noticias/2026/dezembro/comunicado-conjunto-receita-federal-do-brasil-2013-rfb-e-comite-gestor-do-ibs-2013-cgibs) diz que PIS e Cofins continuam até 28/02/2027 e que a primeira apuração assistida é a de março de 2027, sujeito ao referendo do STF. A Nota Técnica 013 da EFD-Contribuições e o ato dos vencimentos tratam a CBS como devida desde janeiro | Segue o acordo e o comunicado: a regra antiga vale até 28/02/2027 | STF, Receita |
| **A37** | Como CBS e IBS entram na contabilidade de 2027 | Não foi achado leiaute novo da ECD nem contas próprias. A orientação do CFC, lida em fonte secundária, é que não fazem parte da receita | Mostra os dois fora da venda sem impostos | CFC, Receita |
| **A38** | Se CBS e IBS entram na base do IRPJ e da CSLL no Lucro Presumido | Não foi achada posição oficial. Há [quem diga que não](https://www.conjur.com.br/2026-jul-18/ibs-e-cbs-nao-compoem-a-base-do-irpj-e-da-csll-no-lucro-presumido/), e o STJ manteve o ICMS nessa base (Tema 1.008) | Não calcula IRPJ nem CSLL, e explica | Receita, Justiça |
| **A39** | Se um contrato entre particulares pode ser revisto por causa da reforma | A LC 214 (arts. 373 a 377) só dá reequilíbrio aos contratos com o governo. Para os outros resta o Código Civil, caso a caso | Mostra o tamanho da diferença, sem dizer que há direito | Justiça |
| **A40** | O que acontece com a parte da parcela do estoque que não cabe no débito de CBS do mês | A LC 214 (arts. 381 a 383) manda usar a parcela antes dos créditos das compras, só contra a CBS, e não traz regra expressa para o que passa do débito do mês | Mostra como não abatida neste mês, e não soma ao mês seguinte | Receita |
| **A41** | Se o corte de 10% da LC 224 alcança a revenda de produtos monofásicos (perfumaria, remédios, autopeças, pneus, bebidas no varejo), que hoje sai com alíquota zero | A LC 224 cita a Lei 10.147 só pelo crédito presumido do art. 3º, e a IN RFB 2.305/2025 não traz a revenda. O anexo da IN não é exaustivo | Não aplica o corte. Em Hipóteses dá para escolher 10% da alíquota normal | Receita |
| **A42** | Se o ICMS pago no DAS sai da base do PIS e da Cofins que o fabricante e o importador do Simples pagam à parte nos monofásicos, até fevereiro de 2027 | A Receita manda calcular à parte, pelas alíquotas do produto (Perguntas e Respostas do Simples, 7.3; LC 123, art. 18, § 4º-A, I, e § 12). Não achamos norma sobre o ICMS que está dentro do DAS | Usa o preço inteiro, sem tirar o ICMS, como interpretação | Receita |
| **A43** | Qual a alíquota do PIS e da Cofins do fabricante e do importador de bebidas frias no Simples, até fevereiro de 2027 | A Cosit 115/2020 manda calcular à parte pelos arts. 14, 25 e 28 da Lei 13.097, e o art. 25, § 2º, tira o Simples das alíquotas do caput e do § 1º. As soluções foram lidas só em resumo | Mostra o DAS inteiro, com aviso, sem número à parte | Receita |

## 7. Como o programa mostra a incerteza

Todo número carrega uma situação. Quando um cálculo mistura várias, vale a **mais fraca**: a de baixo na tabela. No gráfico, o ponto vazado segue só a situação da **alíquota** do tributo.

| Situação | Quando | No gráfico |
|---|---|---|
| Oficial | Está em norma publicada | Cor cheia |
| Informado | O usuário digitou, ou aceitou a sugestão do estado | Cor cheia |
| Interpretação | A norma permite mais de uma leitura | Cor cheia |
| Em disputa | Fisco e contribuinte divergem, ou está nos tribunais | Cor cheia |
| Projeção | Estimativa, sem norma | **Ponto vazado**. No PDF, barra listrada |

A situação aparece sempre com o nome escrito, nunca só com a cor.

## 8. Limites desta pesquisa

- A decisão do STF de 21/12/2026: o arquivo não abriu (erro 403). A leitura veio das páginas da AGU, do STF e da Agência Brasil.
- As respostas dos sete fiscos sobre a base do ICMS vieram de escritórios e do Conjur. Só o parecer do ES tem o texto localizado.
- Os regulamentos da CBS e do IBS (Decreto 12.955 e Resolução CGIBS 6) não foram lidos por inteiro.
- A nota técnica 2025.002 v1.61 (campos da NF-e) foi localizada e não foi aberta.
- A tabela de ICMS por estado é de fonte secundária.
