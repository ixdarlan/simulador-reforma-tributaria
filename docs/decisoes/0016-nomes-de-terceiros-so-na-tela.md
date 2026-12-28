# 16. Nomes de clientes e fornecedores, só na tela

**Contexto.** O mapa de clientes e fornecedores mostra de quem o custo sobe e com quem vale conversar. Sem o nome, a fila não serve. A [decisão 14](0014-nota-lida-e-esquecida.md) mandava não ler nome nenhum.

**Opções.** Mostrar só um número por CNPJ, ou ler o nome e nunca gravá-lo.

**Escolha.** Do XML, o nome é lido só de quem tem CNPJ, fica na memória junto da nota e aparece só na página "Clientes e fornecedores". Ele não vai para a empresa salva, para a recuperação, para os recentes nem para PDF, CSV ou imagem, e a página não tem exportação. O nome de pessoa com CPF não é lido: quem compra sem CNPJ entra numa linha só. A planilha de notas continua sem ler nomes, e as notas dela entram numa linha sem nome.

Cada item é a conta da página Nota fiscal, com o regime da empresa do mês e o imposto novo todo repassado ao preço. O regime do cliente sai das notas quando elas dizem: quem não tem CNPJ nem inscrição é consumidor, a nota diz quando a compra é de governo, e o CRT aparece quando ele também vende para a empresa. Empresa que compra como consumidor final, sem inscrição, pode ser prestadora de serviço que toma crédito, e por isso não é deduzida. Senão fica em "falta responder", e a resposta vale só enquanto o programa está aberto. O desconto a pedir ao fornecedor é o que deixa o custo depois do crédito igual ao de hoje, pela mesma proporção do [Comparar fornecedores](0011-ferramentas-partem-da-venda.md).

**Consequência.** O nome de uma empresa pode ser o de uma pessoa (um MEI, por exemplo): vale a mesma regra de ficar só na tela. A conta não usa o Simples por fora do DAS nem o repasse parcial dos fornecedores. A devolução abate por igual das contas de quem devolveu.
