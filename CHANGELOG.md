# Mudanças

## 2.16.0 (2027-01-02)

- **Tabela de preços novos.** No menu do alto, traga a lista de preços da loja (produto, NCM, preço de uma unidade e, se tiver, o ICMS), colada do Excel ou em planilha. Cada produto ganha o preço novo de cada período, repassando o imposto, e cada preço abre a conta. Produto sem NCM ou fora da conta aparece como "sem preço novo", com o motivo. Dá para terminar os preços em ,90, vendo quanto muda na sobra, salvar em CSV e salvar um PDF para imprimir. Os preços de 2029 em diante são projeção.

## 2.15.0 (2026-12-28)

Passa o Raio X em todas as notas da pasta, avisa quando a coluna de preço pode ser de uma unidade e acerta os centavos no Simples.

- **Preço de venda na planilha.** Uma coluna "Preço de venda" ou "Preço de compra", sem dizer que é o total, deixava de avisar que pode ser o preço de uma unidade. Agora cada linha pede conferência, e com uma coluna de quantidade o programa pede a coluna do total.
- No Simples, uma diferença de centavos deixa de aparecer como "a menos".
- Uma coluna só "Preço", sem quantidade, continua entrando como o valor do mês, e a janela da planilha agora avisa para conferir ou trocar a coluna.
- **Raio X de todas as notas da pasta.** Depois de somar uma pasta de notas, o botão "Raio X das notas" revisa cada uma e lista as divergências, com o botão que abre a nota. A repetida, a cancelada, a que a Sefaz não autorizou e a de teste ficam de fora.

## 2.14.0 (2026-12-28)

Credita a bebida do fabricante, oferece os 16% ao serviço pequeno e faz a empresa lembrar o que foi suposto nas notas.

- No Comparar, o fabricante que compra bebida fria passa a creditar o PIS e a Cofins pelo valor da nota (Lei 13.097/2015, arts. 30 e 31).
- **Serviço pequeno a 16%.** Quem só presta serviço em geral e vende até R$ 120.000,00 no ano passa a responder, nos Regimes, se a profissão é regulamentada. Se não for, o IRPJ do Lucro Presumido usa 16% em vez de 32% (Lei 9.250, art. 40). Sem resposta, a conta continua com 32% e não conclui contra o Presumido.
- **Atividade respondida fica.** Ao atualizar a empresa com o SPED de novo, o mesmo grupo de venda continua com a atividade que você respondeu.
- **A empresa lembra o que foi suposto nas notas.** Sem resposta, a receita de 12 meses, o regime do fornecedor e o anexo e a receita do fornecedor do Simples ficam marcados na tela da empresa e no arquivo, até serem trocados. Nenhuma conta muda.

## 2.13.0 (2026-12-27)

Pergunta o que a pasta de notas supunha, corrige créditos de bebida no atacado e de compra de pessoa física e deixa de calcular nota denegada.

- **Compra de pessoa física sem crédito.** Quando o XML mostra que quem vendeu tem CPF (ou a planilha traz o CPF na coluna do CNPJ), a compra deixa de dar crédito de PIS e Cofins, que só vale de pessoa jurídica (Leis 10.637 e 10.833, art. 3º, § 3º, I), e o programa não pergunta o regime dele. Depois da reforma, supõe que ele não é contribuinte: o preço fica o de hoje, sem crédito de CBS e IBS, e a tela avisa do crédito presumido que não calcula. O ICMS segue o que a nota destaca.
- A conta somada das notas deixa de falar em EFD e em benefício, e diz que veio das notas.
- No Comparar, a bebida fria comprada no atacado passa a dar o crédito de PIS e Cofins, e o aviso pede também se quem compra é fabricante.
- **Nota denegada ou recusada.** A página Nota fiscal passa a dizer que a Sefaz não autorizou a nota, com o código do protocolo, e não faz a conta. Antes, uma nota denegada aparecia como "sem protocolo" e era calculada.
- **Conferência da pasta de notas.** "Vendas pelas notas" passa a dizer que compara a soma dos itens com o total das notas, e não o que entrou na conta.
- No mapa de clientes e fornecedores, a caixa "Comparar hoje com" mostra o nome do período.
- **Pasta de notas: o que era suposto agora é perguntado.** A receita de 12 meses no Simples, o regime do fornecedor que não tem PIS e Cofins na nota e se o fornecedor do Simples é comércio ou indústria viram perguntas. Sem resposta, a tabela diz o que foi suposto. O anexo do fornecedor do Simples passa a sair do CFOP (produção própria é o II, e não mais sempre o I), o que muda o crédito dessas compras.

## 2.12.0 (2026-12-27)

Mostra clientes e fornecedores a partir das notas, confere base e totais no Raio X e pergunta a presunção do Lucro Presumido por venda.

- Em Regimes ano a ano, cada venda de serviço pode ter a sua presunção no Lucro Presumido (transporte, hospitalar, construção com o material), e a venda que pode ser de combustível para consumo pergunta se é: sendo, o IRPJ usa 1,6%.
- Serviço com receita de até R$ 120.000,00 no ano avisa dos 16% e não conclui contra o Presumido.
- O aviso do prazo do "Simples por fora" traz as datas confirmadas em fonte oficial.
- **Raio X: base de cálculo e totais.** O Raio X da nota passa a refazer a base do IBS e da CBS de cada item (LC 214, art. 12: sem ICMS, ISS, PIS, Cofins e desconto) e a comparar os totais de IBS e CBS com a soma dos itens. Cada diferença vem com o valor escrito, o esperado, a composição e a norma. Onde o XML não diz quanto sai da base, o programa pede para conferir. A Receita não valida essa base: "Difere" não quer dizer nota rejeitada.
- **Clientes e fornecedores.** Depois de somar uma pasta de notas, "Ver clientes e fornecedores" mostra quem toma crédito e aceita reajuste, quem paga a conta inteira, quem falta responder e, nos fornecedores, quanto pedir de desconto, cada nome com as notas que formam o número. Os nomes aparecem só na tela: não vão para o arquivo salvo nem para o que se exporta. O nome de quem não tem CNPJ não é lido.

## 2.11.0 (2026-12-27)

Confere a nota fiscal com o Raio X, soma IRPJ, CSLL e CPP à comparação de regimes ano a ano e melhora legendas e áreas de clique.

- **Raio X da nota.** Ao abrir o XML de uma NF-e, a página Nota fiscal revisa a nota como foi emitida: se o código de classificação (cClassTrib) de cada item combina com o NCM, se a redução é a do código e se a conta de IBS e CBS fecha, inclusive a alíquota de teste de 2026. Cada ponto vem com o que a nota traz, o esperado e a norma. Onde o NCM tem mais de uma regra, o programa pede para conferir em vez de apontar diferença, e nota sem os campos da reforma é dita como tal, conforme a data em que passaram a ser obrigatórios para quem emitiu. Não confere a base de cálculo nem diz se a Sefaz aceita a nota.
- Caixas de marcar e opções ficaram com pelo menos 24 px de área de clique, e ganharam explicação as siglas das normas, as duas colunas de 2027, as linhas "empata" e "fora do DAS" e a "Situação".
- Em Regimes ano a ano, o Lucro Presumido passa a ter a estimativa de IRPJ e CSLL. Com o lucro, a folha, o pró-labore, o RAT e os terceiros respondidos, o Lucro Real e a contribuição sobre a folha também entram, e a página compara os regimes nos dois sentidos.
- No Simples Anexo IV, a CPP e o RAT passam a ser somados, e o bloqueio sai quando a folha está respondida.

## 2.10.0 (2026-12-27)

Soma as notas do mês por uma pasta de XML ou uma planilha e corrige o crédito de PIS e Cofins no Comparar.

- **Somar as notas do mês.** Arraste a pasta dos XML das NF-e para a janela, ou use "Somar uma pasta de notas (XML)": o programa monta o mês da empresa pelas notas, pelo mesmo caminho do Importar SPED, para conferir antes de usar. As devoluções abatem, a nota repetida conta uma vez, a cancelada (com o XML do cancelamento na pasta) e a não autorizada ficam fora, e item com substituição tributária, combustível ou que não é venda aparece à parte, com o valor e o motivo. As notas dos fornecedores que estiverem na pasta entram como compras. Com notas de mais de um mês, vale a média.
- **Planilha de notas.** Quem não tem os XML usa "Somar uma planilha de notas", com o relatório do próprio sistema (.xlsx ou .csv) e a empresa aberta: as linhas do mesmo número viram uma nota, e o CFOP separa venda, devolução, transferência e compra. Relatório sem o NCM diz que falta a regra do produto, e esses itens ficam fora da conta.
- No Comparar, quando o produto é monofásico ou tem alíquota zero, a compra para revender deixa de dar crédito de PIS e Cofins no Lucro Real. Antes, sem marcar "Sem PIS e Cofins", aparecia um saldo credor que não existe.

## 2.9.0 (2026-12-27)

Abre o XML de uma nota fiscal e mostra a nota hoje e em cada período, avisa melhor no PDF do contrato e na planilha, e explica mais termos na própria tela.

- Novas dicas: o que quer dizer "oficial", "informado", "interpretação" e "em disputa", o quadro do IBS no menu, "Tributação", "Anexo", "Sem crédito", "Sobra do mês" e outros. Textos mais claros em "Simples por fora", nas Hipóteses e no estoque.
- Os botões com jeito de ligação passam a ter pelo menos 24 px de área de clique.
- A Visão geral e os períodos lado a lado avisam quando "Vendas que empatam no caixa" ou a sobra mantendo o outro preço não contam um saldo credor que a conta da tela não mostra.
- Na planilha, uma célula com dois CFOP diferentes entra como venda e pede conferência, em vez de seguir o primeiro.
- **PDF do contrato de quem é do Simples:** em venda de bebida no atacado, o PDF avisa que o crédito de PIS e Cofins do atacadista (Lei 13.097, art. 30) não está na conta. Quando o código do produto não decide se ele é monofásico e a pergunta está sem resposta, o PDF avisa que o comprador que revende pode não ter os 9,25% mostrados. De quem fabrica ou importa monofásico e está no Anexo I, o PDF diz que a conta está incompleta. Os números do contrato não mudam.
- Página nova, "Nota fiscal", pelo menu do alto ("Abrir nota fiscal (XML)") ou arrastando o arquivo: abre o XML de uma NF-e (modelo 55) e mostra a nota hoje e em cada período até 2033, item por item e no total, com o que o cliente que toma crédito paga de verdade. Item com substituição tributária, combustível, serviço, devolução ou que não é venda fica fora, com o valor e o motivo. Nome, CPF, CNPJ e endereço não são lidos, e nada é gravado.
- "Abrir planilha" com o XML de uma nota agora diz que é uma nota e oferece abrir, em vez de mandar salvar como .xlsx.

## 2.8.0 (2026-12-27)

Compara a empresa nos quatro regimes, ano a ano, separa a sobra do mês do saldo credor e calcula o PIS e a Cofins à parte de quem fabrica ou importa monofásico no Simples.

- **Simples por fora, em serviço:** o reajuste máximo que o cliente aceita fica menor. O ISS não dá crédito ao cliente e deixou de ser descontado (Anexo III, março de 2027, com 1,2 milhão em 12 meses: 7,63%, e não 8,00%). Na mercadoria, nada muda.
- As páginas da empresa avisam, sem bloquear a conta, quando as vendas do mês não combinam com a receita em 12 meses ou passam do limite do Simples ou do Lucro Presumido.
- **O imposto de hoje de quem fabrica ou importa monofásico no Simples muda, até fevereiro de 2027:** em remédios, perfumaria, autopeças e pneus, o PIS e a Cofins saem do DAS e são pagos à parte, pelas alíquotas do produto, sobre o preço inteiro (não tirar o ICMS dessa base é interpretação). Na empresa, vão em linha própria, além do DAS. Bebidas continuam com o DAS inteiro e um aviso, e quem está no Anexo I é avisado de que a Receita manda usar o II.
- No Simples, a venda pergunta "É da lista?" quando o código do produto não decide, e "Cliente é" ao fabricante de autopeça. A empresa do Simples passa a perguntar o que ela é em todos os monofásicos.
- Página nova, "Regimes ano a ano": a empresa no Simples dentro do DAS, no Simples por fora, no Lucro Presumido e no Lucro Real, de hoje a 2033, nos impostos sobre vendas e compras. O IRPJ, a CSLL e a folha do Presumido e do Real não são calculados, e a página só conclui quando isso não muda a resposta. Quem não está no Simples informa o Anexo e a receita de 12 meses, que ficam salvos com a empresa.

**Sobra e caixa**

- **A "Sobra" da empresa muda quando há saldo credor:** o saldo não é dinheiro no mês e deixa de ser somado. Ele aparece em linha própria, com o prazo de uso de cada tributo (CBS e IBS, ICMS, PIS e Cofins). Os outros números de um período sem saldo credor não mudam, salvo os dois cenários abaixo.
- "Vendas que empatam" passa a se chamar "Vendas que empatam no caixa" e a não contar o saldo credor: o número muda quando há saldo no período ou no preço de empate, mesmo que a tela não mostre saldo em mês nenhum. O mesmo vale para "Mantendo o de hoje, sobram", quando o saldo só existe com o preço mantido. "Para sobrar igual" é por produto e não muda.
- Nos arquivos (CSV), "Sobra", "Fica" e as outras linhas continuam com o mesmo nome, número e ordem, com o saldo somado; a sobra da tela vai em linhas novas no fim, "sem o saldo credor (como na tela)".

## 2.7.0 (2026-12-27)

Mostra todos os períodos lado a lado, leva a memória de cálculo ao PDF, compara vendas com o crédito das compras e corrige a conta dos monofásicos e do Simples por fora do DAS.

- O CSV de uma venda leva os avisos da tela e do PDF, em linhas novas no fim. As colunas não mudam.
- A Visão geral mostra todos os períodos lado a lado, pelo botão "Ver todos os períodos", e as páginas da empresa exportam um arquivo novo, "Todos os períodos", com a empresa, as premissas e o que ficou fora da conta.
- Quando a conta deixa algo de fora, a Visão geral diz "Parcial" no começo.

**Telas, busca e PDF**

- O PDF da venda leva a memória de cálculo de hoje até o período, com a norma de cada linha, e pode trazer o nome do cliente e de quem fez a conta. Com o cliente identificado, o Simples não abre o detalhe do DAS, e a tela avisa que os valores ainda permitem estimar a receita.
- O PDF do contrato diz quem vende, quem compra e o produto, e traz a memória de um mês até o período. No Simples, a memória traz só o crédito de quem compra, que ainda permite estimar a receita de quem vende.
- A Visão geral diz de onde vem a sobra a mais ou a menos, Vendas diz por que "Para sobrar igual" difere de "Repassando", e Fiscal e Fornecedores explicam o saldo credor e o crédito menor do fornecedor no Simples. Na linha escolhida de "A conta", cada número mostra o nome.
- O título do gráfico diz quando os pontos mostram a diferença, e um ano igual a hoje não fica vazio.
- No PDF, "R$" não se separa do valor, e a data das tabelas sai como dia/mês/ano.
- Buscar "potes" ou "potes de plástico" abre o produto, e não um serviço.
- No contrato, quando a diferença é zero, a resposta diz que o cliente paga o mesmo.

**Planilha de vendas**

- **O total das vendas pode cair:** a planilha passa a ler a coluna CFOP. Devolução, transferência, brinde, remessa, exportação e nota de entrada não entram mais como venda, e cada linha diz o motivo. A devolução não é descontada das vendas: a tela mostra o valor dela.
- O CFOP de substituição tributária deixa a linha de fora, como o CST já fazia. CFOP que não dá para ler entra como venda, com aviso.

**Monofásicos no Simples**

- **O crédito de quem compra para revender cai, até fevereiro de 2027:** o Lucro Real não toma mais os 9,25% de PIS e Cofins no monofásico comprado de fornecedor do Simples (Leis 10.637 e 10.833, art. 3º, I, "b"); fica o ICMS. Vale em Uma venda, Comparar, Fornecedores, Empresa e no PDF do contrato. Quem usa o produto na produção também perde os 9,25% quando o fornecedor do Simples revende e o PIS e a Cofins saem do DAS dele; mantém quando ele fabrica ou importa, ou é atacadista de bebidas. Mercadoria comum e cesta não mudam. O crédito próprio do atacadista de bebidas ainda não é calculado (a conta mostra zero), e produto cujo código pede confirmação segue com os 9,25%: nos dois casos a conta avisa.
- **O DAS de hoje de quem revende produto monofásico fica menor:** o PIS e a Cofins saem dele (na bebida fria, só no varejo). Na bebida, a tela pergunta se a revenda é no atacado ou no varejo. A conta de quem fabrica ou importa ainda não é feita, e o programa avisa.

**Comparar com o crédito das compras**

- A tela Comparar pede as compras e o ICMS delas e abate o crédito de cada lado conforme o regime: Lucro Real e Presumido tomam, o Simples dentro do DAS não. O que passa do débito aparece como saldo credor, em linha separada. Sem compras informadas, nada muda, e o aviso "antes dos créditos das compras" continua.
- As compras não são gravadas no arquivo da comparação.
- No CSV de Comparar, o que já saía fica com os mesmos nomes, números e ordem. O que vem das compras vai para o fim do arquivo, com a diferença do que se paga em "B menos A, a pagar".
- Quando quem compra é do Lucro Real ou Presumido, em A ou em B, a tela mostra o crédito e o custo líquido dele nos dois lados; na planilha, essas linhas vão para o fim.
- Trocar só "Atacado ou varejo", o que o comprador faz ou a resposta sobre o PIS e a Cofins em B agora conta como mudança: a frase compara, B não se perde quando A muda, e dá para salvar.
- Em "Ver todos os períodos", a frase sobre o preço diz de que período fala.

**Fornecedores**

- A tela diz quem tem o menor custo em cada período, onde isso vira, e que o preço na nota é mantido; lista o que não entra (IPI, redução de base, FCP e importado).

**Simples com CBS e IBS por fora do DAS**

- **Os números da empresa do Simples mudam em relação à 2.6.0, também dentro do DAS.** A conta passa a manter o preço de compra de hoje, e o campo "Repassam" fica desativado, com o valor guardado no arquivo. Exemplo (Anexo I, R$ 600.000,00 em 12 meses, vendas de R$ 50.000,00 e compras de R$ 32.000,00 por mês): em 2033, dentro do DAS, a sobra mensal mostrada passa de R$ 15.729,45 para R$ 14.405,02, a mesma de hoje; por fora, repassando tudo, de R$ 22.422,86 para R$ 21.387,42.
- Com "Segurar o preço", a tela "Simples por fora" e a conta da empresa dão a mesma diferença entre ficar no DAS e sair. Com "Repassar tudo", a conta da empresa sobe o preço das vendas de quem está por fora, e a diferença é outra. As duas escrevem a premissa do preço de compra ao lado do número.
- Para quem está por fora, as páginas da empresa dizem, junto da sobra repassando tudo, que ela supõe clientes aceitando o preço maior, e que a comparação com ficar no DAS é com o mesmo preço.
- A tela "Simples por fora" conclui com o reajuste que empata e o reajuste máximo que o cliente aceita, como estimativa, e o crédito dos clientes segue a parte das vendas para empresas.

## 2.6.0 (2026-12-27)

Lê planilha do Excel e do CSV com um aviso para cada linha que não entra, mostra os avisos nas telas e nos PDFs, e pede o crédito do estoque em 12 parcelas. Os arquivos salvos na 2.5.1 continuam abrindo.

**Planilha**

- Abrir planilha lê .xlsx e .csv sem programa de fora. Você escolhe as colunas e confere as linhas antes de trazer; nada muda antes do último botão.
- Cada linha que não entra diz o motivo: total com devolução, linha oculta ou subtotal do Excel, sem código, alíquota zero, valor negativo ou fração duvidosa.
- CST com substituição tributária ou de combustível é avisado, com o valor em reais, para conferir com a planilha.
- O CST de um dígito, que o Excel grava no lugar de "02", vale como o de dois.
- O erro mostra o modelo de planilha, dicas de NCM e de alíquota, e os formatos aceitos.
- Copiar conta: um tab no nome não parte a célula ao colar no Excel.

**Avisos e siglas**

- As seis páginas da empresa, o CSV e o PDF mostram o que ficou fora da conta, com valor e percentual: sublimite, compra sem resposta, saldo credor, item fora da conta e ICMS-ST da EFD.
- O PDF de Contratos, que pode ir a terceiros, não mostra itens, ICMS-ST, saldo credor nem compra sem resposta. Acima do sublimite, avisa que a conta está incompleta, sem citar a receita.
- O PDF de venda lista as hipóteses usadas, destaca as que estão fora do padrão e mostra o efeito de cada uma em reais.
- CBS, IBS, ICMS, ISS, PIS e Cofins ganham explicação no dicionário e nas dicas.

**ICMS-ST da EFD**

- A EFD mostra, por mês, quanto de vendas e de compras tem ICMS-ST. Esse valor fica fora da conta e aparece como aviso, com o percentual sobre as vendas.
- Os CSTs de ICMS 12, 13, 52, 72 e 74 passam a contar como substituição tributária, junto com 10, 30, 60 e 70. O CST 02 de ICMS (combustível) não entra como substituição, e a planilha o avisa.
- Quem importou a EFD antes desta versão precisa importar de novo para ver o valor de ICMS-ST, que a versão anterior não guardava.

**PIS e Cofins de hoje**

- Cesta básica e monofásicos (remédios, perfumaria, autopeças, pneus e bebidas frias) seguem a regra do produto. A metodologia traz a tabela.
- O programa pergunta o que o código não responde: se a empresa fabrica ou importa, e se vende no atacado ou no varejo. Sem a resposta, não mostra número.
- Na compra de monofásico, pergunta também o que o fornecedor é. Sem a resposta, a compra fica fora da conta, e a página diz onde responder.
- Em bebidas, o fornecedor que importa não entra como fabricante: o Imposto Seletivo dele é pago na entrada no país, e não na venda que ele faz. A Visão geral pergunta fabricante e importador em separado só em bebidas, e diz o que falta responder quando nada foi respondido.
- O corte de 10% da LC 224 na revenda de monofásicos é uma hipótese: vem com zero marcado, e dá para escolher o outro em Hipóteses.
- No Simples, o DAS de quem revende monofásico está a mais, e o programa avisa. O PDF do contrato só diz que a conta está incompleta.
- Na EFD-Contribuições, o PIS e a Cofins de itens com CST 02 saíam errados: uma venda de R$ 1.000,00 dava R$ 69,93, e o certo é R$ 85,28. Um CST 05 com PIS ou Cofins no item deixa de ser tratado como zero. Quem importou a EFD antes precisa importar de novo.
- Imposto que não bate com a base no arquivo (acima de 20%) não vira alíquota: a conta usa a comum, com aviso.

**Estoque em 12 parcelas**

- O crédito de abertura do estoque de 31/12/2026 abate em 12 parcelas, a partir do mês seguinte ao do pedido. Cada parcela abate só a CBS das vendas, antes dos créditos das compras. O que não cabe no mês aparece como não abatido.
- Na tela, dá para escolher o mês do pedido em 2027. O automático acompanha o início da cobrança.
- Sem escolha, a nota do campo diz qual mês foi suposto.
- O NCM diz o que dá crédito. O item comprado com alíquota zero, como o da cesta básica, sai da conta mesmo marcado. No Lucro Real, remédio, perfumaria, autopeça, pneu, veículo e cigarro dão crédito a quem revende, com a lista de itens. Quem fabrica ou importa remédio, perfumaria, autopeça ou pneu não tem esse crédito, porque o imposto dele sai na venda.
- Bebida fria tem crédito próprio, que o programa ainda não calcula: fica fora das parcelas, e a página avisa.

**Cadastros**

- Mostra quantas regras tem cada NCM e por onde escolher. Colar na empresa avisa quando a primeira regra foi usada.
- A redução aparece como "Redução de 60% da alíquota".
- No CSV e na tabela copiada, um nome que começa com sinal de fórmula vira texto, e não é lido como fórmula no Excel.
- A lista de produtos e as escolhas podem ser salvas em arquivo próprio, abertas depois e recuperadas se o programa cair. Versões anteriores não abrem esse arquivo e pedem para atualizar.

**Comparar**

- Entre regimes diferentes, a diferença usa só os tributos que os dois lados calculam. IRPJ, CSLL e CPP, que só o DAS calcula, aparecem em linha à parte.
- A ressalva "antes dos créditos das compras" vai também no CSV e nas cópias.

**Simples por fora do DAS e contratos**

- No contrato de quem é do Simples e paga CBS e IBS por fora do DAS, "Para sobrar igual" e "A cobrar a mais" passam a mostrar o reajuste que deixa sobrar o mesmo que hoje. Antes ficavam no preço de hoje e em zero.
- Pela mesma causa, na conta da empresa "Repassar tudo" passa a subir o preço das vendas de quem está por fora, na página Vendas e nas que somam as vendas.
- Na página Contratos, em contrato de venda de quem é do Simples, a tela avisa que os valores do PDF permitem estimar a receita da empresa.
- No PDF de contrato, quando quem vende é do Simples, saem as colunas "Travado, sobra" e "A menos", que deixavam deduzir a receita.

**Telas e busca**

- Lista grande responde sem travar a janela: a conta de cada produto fica guardada, e só a do que mudou é refeita.
- O menu aparece por cima quando a janela está estreita.
- A busca distingue itens quase iguais, como 1006.30 e 1006.30.1, e aceita uma letra errada.
- "das" em Ir para leva à página Simples.

**Arquivos**

- **Salvar na 2.5.1 uma empresa feita na 2.6.0 apaga o mês do pedido do estoque e o aviso de ICMS-ST.** Essas duas perdas não mudam venda, compra, imposto nem sobra. Também apaga as respostas dos monofásicos, como fabricante ou importador, e atacado ou varejo.

**Linha de comando e textos**

- `simular` não quebra com um JSON que não é objeto.
- Mensagens de período, de alíquota zero e do `simular` dizem o que corrigir.
- A metodologia explica como as bebidas são tributadas no atacado.
- A nota do estoque diz que o valor é pelo custo, sem o que foi comprado com alíquota zero ou isenção.

**Limite desta versão**

- O CSV de uma venda avulsa não leva os avisos. Por exemplo, no Simples com monofásico, o DAS sai como oficial sem dizer que está a mais. A tela e o PDF avisam. A correção fica para a próxima versão.

## 2.5.1 (2026-12-26)

Conserta o que uma revisão crítica do programa achou. Nenhuma conta mudou, e os arquivos salvos continuam abrindo.

**Colar do Excel**

- Com as colunas Código e NCM, vale o NCM. Antes valia a primeira, e o arroz pagava como produto comum.
- Com o valor unitário e o total, vale o total. Só com o unitário, o programa avisa em vez de somar errado.
- Subtotais e totais ficam de fora, com qualquer nome, e o programa diz quais linhas eram.
- No estoque, uma coluna de ICMS com zero não tira mais o crédito de PIS e Cofins.
- Em Compras, salário, juros e impostos ficam de fora, com o valor à vista. Eles não dão crédito: some em Outras despesas.
- Contratos usam as datas de começo e fim da planilha.
- Alíquota escrita como 0,18 é lida como 18%. Sem os títulos, uma quantidade não vira mais alíquota.
- O recado diz o total em reais, para conferir com a planilha.

**Arquivos**

- Abrir, Nova e os exemplos perguntam antes de trocar uma empresa ou uma venda por salvar.
- Com uma empresa aberta, Ctrl+S salva a empresa em todas as páginas, menos em Uma venda e em Comparar. A dica e o aviso dizem o que é.
- Cadastros exporta mesmo com uma venda sem conta aberta.
- Atualizar com um SPED sem movimento não apaga mais o que já estava. Anos distantes entre a ECD e as EFD viram aviso, e o SPED salvo em UTF-8 entra com os acentos certos.
- Arquivo de uma versão mais nova diz que é preciso atualizar o programa.

## 2.5.0 (2026-12-26)

O que tem data para acabar, e os códigos da nota fiscal. Nenhuma conta de venda mudou, e os arquivos salvos continuam abrindo.

- **Estoque e máquinas.** Quanto o estoque de 31/12/2026 dá de crédito, item por item: do inventário da EFD, colado do Excel ou só o total. E quanto custa uma máquina em cada período, depois do crédito.
- **Contratos.** Com o preço travado, quanto sobra a menos até o fim. Com o preço livre, quanto cobrar para sobrar o mesmo. A conta sai em um PDF de uma página, para levar à conversa.
- **Cadastros.** Cole a lista de produtos e receba o cClassTrib de cada um, com o desconto e o artigo da lei. O programa pergunta quando o NCM tem mais de uma regra, e diz quais não existem. Exporta em CSV.
- Empresa salva com máquina ou contrato só abre da 2.5.0 em diante.

Estoque, máquinas e contratos não entram na sobra do mês, porque acabam.

## 2.4.0 (2026-12-26)

Agora com produtos. Nenhuma conta de venda mudou, e os arquivos salvos continuam abrindo.

- **Importar as duas EFD.** A EFD-Contribuições traz as vendas de cada produto, e a EFD ICMS/IPI, as compras por produto e fornecedor. Solte tudo de uma vez, com quantos meses quiser: vale a média.
- **Os três arquivos juntos.** A ECD dá o tamanho da empresa, e as EFD, a divisão. Se elas discordam em mais de 2%, o programa pergunta qual usar.
- **Cada produto com a regra do código dele,** como a cesta básica com alíquota zero.
- **Acha quem parece ser do Simples** pelo ICMS das notas, e pergunta antes de decidir.
- **Um arquivo só também serve.** Dá para juntar os outros depois, sem perder o que já foi respondido.
- **Confere com as EFD:** ICMS, PIS e Cofins a recolher.
- Produto vendido em mais de uma linha divide o custo entre elas no preço que deixa sobrar o mesmo. Antes, cada linha levava o custo inteiro.

Produto com ICMS-ST e exportação ficam fora da conta, com o valor à vista. A leitura foi testada só com arquivos inventados: confira os números antes de decidir.

## 2.3.0 (2026-12-26)

A contabilidade monta a empresa. Nenhuma conta mudou, e os arquivos salvos continuam abrindo.

- **Importar a ECD.** Solte o arquivo na janela ou aperte Ctrl+I. O programa monta receita, compras, despesas, estoque e prazos, e diz de onde veio cada número.
- **Pergunta o que o arquivo não diz,** começando pela resposta que mais muda a conta. Dá para pular todas.
- **Confere com o arquivo:** ICMS, PIS, Cofins e resultado, na conta do programa e na contabilidade.
- **Importar de novo não apaga o que você corrigiu.** Arquivo de outro CNPJ abre uma empresa nova.
- O programa não guarda o arquivo e não lê os lançamentos. [O que é lido, e o que não é](docs/sped.md).
- Uma ECD inventada vai dentro do programa, para testar.

As duas EFD ainda não são lidas. A leitura foi testada só com arquivos inventados: confira os números antes de decidir.

## 2.2.0 (2026-12-26)

O mês da empresa inteira. Nenhuma conta de venda mudou, e os arquivos salvos continuam abrindo.

- **Seis páginas novas, com a mesma empresa.** Visão geral, Vendas, Compras e despesas, Fiscal, Caixa e Resultado: o que muda no imposto a recolher, no crédito, no preço de cada produto, no caixa e no que sobra.
- **Preenchida à mão ou colada do Excel.** Nome, código, valor e alíquota, em qualquer ordem. O programa diz que código não achou.
- **Preço que deixa sobrar o mesmo, produto a produto,** quando a venda e a compra têm o mesmo nome.
- **Quanto os fornecedores repassam** do imposto deles muda a conta: de 0% a 100%.
- **Vencimentos de CBS e IBS de 2027** em um arquivo para a agenda. Feriado do estado ou da cidade pode adiantar o dia: confirme.
- **Todo número abre a conta,** e todo produto ou compra abre como venda avulsa.
- A empresa tem arquivo próprio, desfazer, planilha e volta se o computador desligar antes de salvar.
- Uma loja de exemplo, inventada, no menu do alto.
- Quatro pontos em aberto novos: estoque de abertura, PIS e Cofins no começo de 2027, contabilidade e base do IRPJ no Lucro Presumido.

É estimativa para decidir. Não serve para pagar imposto.

## 2.1.0 (2026-12-26)

Quatro páginas novas no menu. Nenhuma conta de venda mudou, e os arquivos salvos continuam abrindo.

- **Preço para sobrar.** Você diz quanto quer que sobre, e o programa acha o preço de cada período. "Abrir como venda" leva o preço para a página da venda.
- **Fornecedores.** De duas a quatro propostas, cada uma com o regime de quem vende. Mostra o custo depois do crédito e o preço em que cada uma empata com a melhor.
- **Simples.** Pagar CBS e IBS dentro ou por fora do DAS: a diferença por mês e o crédito que o seu cliente ganha.
- **Comparar.** Duas vendas lado a lado, com a lista do que é diferente. B pode ter outro regime, produto, estado, preço ou hipótese. Salva e abre as duas em um arquivo só.
- As quatro têm gráfico, tabela, conta com a norma de cada número, planilha e imagem.
- O relatório em PDF usa o gráfico em pontos da tela: cheio é lei, vazado é projeção. Antes mostrava o preço em barras; agora mostra os impostos.
- Ícone novo.
- O leitor de tela diz de qual campo se trata também nos campos que se repetem em uma lista.

## 2.0.0 (2026-12-25)

Janela nova e três correções de conta. **Se você usou uma versão anterior em algum dos casos abaixo, refaça a simulação.** Os arquivos salvos continuam abrindo.

**Três correções de conta.** O arquivo salvo abre como foi salvo: se for um destes casos, escolha o produto de novo. As listas inteiras estão em [legislação](docs/legislacao.md#34-reduções).

**Desconto a mais.** Em alguns códigos, a lei dá o desconto só a uma parte dos produtos, e o programa dava ao código inteiro. Agora vale a regra do resto, e a parte com desconto aparece na busca com nome próprio.

| Venda de R$ 1.000,00, ICMS de 18% | Imposto em 2033 até a 1.0.2 | Agora |
|---|--:|--:|
| Bolo, salgado e outros do código do pão francês (1905.90.90) | 0,00 | 207,70 |
| Preparação alimentícia do código da fórmula infantil (2106.90.90) | 0,00 | 207,70 |
| Energético, chá pronto e outros do código da bebida láctea (2202.99.00) | 83,07 | 207,70 |
| Conserva com sal, suco com açúcar, desinfetante | 83,07 | 207,70 |

**Desconto a menos.** A base oficial não diz a que produtos algumas regras se aplicam, e eles saíam com imposto cheio.

| Venda de R$ 1.000,00 | Imposto em 2033 até a 1.0.2 | Agora |
|---|--:|--:|
| Vacina e soro, ICMS de 18% | 220,52 | 0,00 |
| Boi, algodão, lenha e outros produtos do campo, in natura, ICMS de 18% | 220,52 | 88,21 |
| Passagem de ônibus entre cidades, ICMS de 12% | 236,64 | 141,98 |
| Plano de saúde, aula de esporte, ISS de 5% | 254,95 | 101,98 |
| Parque, agência de turismo, buffet para pessoa física, ISS de 5% | 254,95 | 152,97 |
| Academia de ginástica, ISS de 5% | 254,95 | 178,46 |
| Banco, seguro, aposta, ônibus e metrô na cidade | calculava | avisa, sem calcular |

**DIFAL negativo.** Na venda a consumidor de outro estado, um produto com ICMS menor no destino do que na saída (4% na Bahia, vindo de São Paulo a 7%) descontava a diferença do imposto. Agora o DIFAL é zero e valem os 7%.

Advogado, contador e as outras profissões da lei têm agora a opção da redução de 30%. A regra que tem condição diz qual é.

- Janela com menu à esquerda. As hipóteses abrem no lugar do formulário, com o resultado ao lado; as tabelas têm página própria.
- Gráfico em pontos: cada ponto vale um valor redondo, escrito no título. Ponto vazado é projeção.
- Formulário em lista: uma venda simples cabe na tela sem rolar. Os achados da busca abrem por cima, sem empurrar os campos.
- A busca entende a palavra do dia a dia. "Frango", "sabonete", "aluguel" e "frete" trazem primeiro o que a pessoa quis dizer, com nome curto. O texto oficial da tabela aparece ao passar o mouse.
- O código que na tabela se chama só "Outros" ou "Congelado" aparece com o nome do grupo: "Suco de laranja: congelado".
- Cada erro aparece embaixo do próprio campo.
- A resposta tem dois níveis: o preço em letra grande e, embaixo, o último ano e os avisos da venda.
- Tabela de impostos com a diferença contra hoje e a situação de cada um. O total continua à vista quando a lista rola.
- Na janela larga, a conta fica sempre aberta à direita.
- Clicar em um número da tabela abre a conta dele, na linha certa. No teclado, as setas vão de um número a outro e o Enter abre.
- A conta vai até o custo de quem compra, com os créditos e a norma de cada um. "Hoje" ao lado do período mostra a mesma linha antes da reforma.
- Dois pontos em aberto novos: o desconto do salmão e de outros pescados que a lei tira da cesta, e o das castanhas "regionais".
- Página dos 34 pontos em aberto: em cima, os que mudam o preço da venda aberta, com quanto mudam e o botão para trocar. Embaixo, os outros, com o que o programa faz e quem decide.
- O ponto que mais pesa no período escolhido vem em destaque: "Se ficarem fora, o preço de março de 2027 cai R$ 17,15."
- Página das tabelas em grupos, com as faixas do Simples, que faltavam na lista.
- Cores novas nos dois temas: cinza é o imposto de hoje, violeta é a reforma. No alto contraste, todas vêm do Windows.
- Botões, campos e listas redesenhados, com foco visível no teclado. As animações param se o Windows estiver com elas desligadas.
- Colunas de números alinhadas: todos os algarismos têm a mesma largura.
- Ir para, com Ctrl+K: acha pelo nome uma página, um ano, um produto, uma hipótese, um ponto em aberto, um arquivo recente ou uma ação.
- Teclado: Ctrl+H abre as hipóteses e F6 passa de uma parte da janela para a outra. A lista das teclas está em Sobre, no F1.
- Desfazer e refazer, com Ctrl+Z e Ctrl+Y, até cem passos. Abrir um arquivo ou começar outra venda também se desfaz.
- Salvar grava direto no arquivo aberto. O nome dele aparece na janela, com o aviso de alterações não salvas, e fechar pergunta antes de perder alguma coisa.
- Os dez últimos arquivos ficam em Abrir recente. Soltar um arquivo na janela também abre.
- 17 exemplos prontos no menu e em Ir para, com nome de gente: "Cerveja, da fábrica para o mercado".
- Venda que ainda não tem conta, como a de gasolina, mostra o motivo e o que dá para fazer: escolher outro produto ou ver o que falta na lei.
- Se o programa fechar sem avisar, ele oferece a venda que não foi salva na próxima vez que abrir.
- Preferências: tema do Windows, claro ou escuro, e o que o programa pode lembrar. Tudo fica em `%LOCALAPPDATA%\SimuladorReforma`, neste computador, e se apaga com um botão.
- A janela abre um segundo antes (de 2,3 para 1,4 segundo no computador do autor): a lista da busca é montada depois.
- Barra de título com a cor do tema, rolagem fina e fim do quadrado branco no canto das tabelas, no tema escuro.
- Produto sem CBS e IBS, como o arroz, não mostra mais o ICMS "em disputa". A disputa é se CBS e IBS entram na base do ICMS. O valor não muda.
- As regras do visual estão em [`DESIGN.md`](DESIGN.md), com testes de contraste e de medida.
- Zoom de 80% a 200%, por Ctrl + e Ctrl −, em Preferências ou em "Ir para". Com muito zoom, a entrada vai para cima do resultado, a página rola e a resposta continua no alto.
- O termo sublinhado com pontos, como "Sobra para você" ou "DIFAL", tem uma explicação de uma frase na dica.
- Leitor de tela: a resposta nova, o campo com erro, a busca e os recados são ditos em voz alta, e nenhum item é lido com texto interno do programa. O que foi testado e o que falta está em [`docs/acessibilidade.md`](docs/acessibilidade.md).
- Esc na conta volta ao número que a abriu.

Esta versão calcula uma venda por vez. A empresa inteira e a leitura do SPED ficam para as próximas.

O executável não é assinado: o Windows pode mostrar um aviso ou bloquear a abertura.

## 1.0.2 (2026-12-24)

Correção de tela. **As contas não mudam.**

- **Tributação na reforma** ficava em branco ao trocar um produto por outro com desconto diferente. O mesmo no **Anexo do Simples**, ao passar de mercadoria para serviço. O valor calculado estava certo; a caixa é que não mostrava a escolha. Acontecia em cerca de metade das vezes que o programa era aberto, desde a 1.0.0.

O executável não é assinado: o Windows pode mostrar um aviso ou bloquear a abertura.

## 1.0.1 (2026-12-24)

Correção de contas. **Se você usou a 1.0.0 em algum destes casos, refaça a simulação.** O arquivo salvo abre como foi salvo: escolha o produto de novo para pegar a regra certa.

| O que estava errado | Exemplo | 1.0.0 | 1.0.1 |
|---|---|--:|--:|
| **Alimentos.** 66 produtos que a lei tira das listas saíam com imposto zero ou 60% de desconto: salmão, atum, lagosta, foie gras e outros | Salmão de R$ 1.000,00: imposto em 2033 | 0,00 | 207,70 |
| **Frete e passageiros entre cidades, telefone, internet e TV por assinatura.** Saíam com ISS. Pagam ICMS | Frete de R$ 1.000,00, ICMS de 12%: preço em 2033 | 1.096,83 | 1.021,49 |
| **Aluguel de carro, máquina e outros bens; passagem aérea.** Saíam com ISS. Não pagam ISS nem ICMS | Aluguel de carro de R$ 1.000,00: preço em 2033 | 1.168,45 | 1.232,41 |
| **Aluguel de imóvel.** Saía com ISS e sem o desconto de 70% | Aluguel de R$ 5.000,00: preço em 2033 | 5.842,29 | 5.220,87 |
| **Obra, corretagem e administração de imóvel.** Saíam sem o desconto de 50% | Corretagem de R$ 1.000,00: preço em 2033 | 1.168,45 | 1.040,98 |
| **Absorvente.** Saía com 60% de desconto. A lei dá imposto zero | Venda de R$ 1.000,00: imposto em 2033 | 83,07 | 0,00 |
| **Livro, jornal e revista.** Saíam com imposto cheio. São imunes | Qualquer venda | calculava | avisa, sem calcular |
| **Simples.** A frase sobre pagar CBS e IBS fora do DAS media as compras sem imposto. Quem compra 80% da receita lia que compensava, e não compensa | Comércio, R$ 600.000,00 em 12 meses: compras para compensar em 2027 | 77,7% | 104,7% |

Os erros apareceram numa releitura da lei. A comparação dos alimentos com a LC 214, produto a produto, agora é um teste automático.

Também mudou:

- O serviço pode pagar ISS, ICMS ou nenhum dos dois. O programa sugere pelo código e diz por quê.
- PIS e Cofins cumulativos também no Lucro Real, para telecomunicação e transporte de passageiros.
- Duas dúvidas novas na aba Em aberto: a alíquota zero de alguns peixes e o ICMS na internet.
- Três exemplos novos: frete, internet e aluguel.

O executável não é assinado: o Windows pode mostrar um aviso ou bloquear a abertura.

## 1.0.0 (2026-12-23)

Primeira versão.

- Compara os impostos de uma venda hoje e em nove períodos, de 2026 a 2033.
- Mercadoria e serviço; Lucro Real, Lucro Presumido e Simples Nacional.
- Dois jeitos de ver: repassar todo o imposto ou segurar o preço.
- Custo de quem compra, depois dos créditos.
- Memória de cálculo com a conta e a norma de cada número.
- Pontos em aberto da lei, com o efeito em reais na sua venda.
- Busca por nome, NCM ou NBS.
- Exporta PDF, CSV e imagem. Salva e abre simulações.
- Linha de comando para desenvolvedores.

O executável não é assinado: o Windows pode mostrar um aviso ou bloquear a abertura.
