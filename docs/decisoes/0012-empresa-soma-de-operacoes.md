# 12. A empresa é uma soma de vendas e compras

**Contexto.** Uma venda não responde quanto muda no mês. Quem tem empresa quer ver o imposto a recolher, o caixa e o que sobra.

**Opções.** Aplicar uma alíquota média ao faturamento, escrever um segundo motor para o mês ou somar operações do motor que já existe.

**Escolha.** Somar. Cada produto, compra ou despesa é uma operação do [motor de uma venda](0001-uma-venda.md), com o valor do mês. A conta da empresa junta débitos, tira créditos e não tem fórmula de imposto própria. A exceção é o DAS, que a lei manda calcular sobre a receita somada.

**Consequência.** Todo número da empresa abre na conta e chega à norma, e qualquer produto abre como venda avulsa. O imposto é arredondado por linha: com muitos produtos, o total pode diferir de uma conta só em alguns centavos. É estimativa: não vê substituição tributária, folha, IRPJ nem CSLL.
