# 14. A nota fiscal é lida e esquecida

**Contexto.** O cliente tem o XML da nota, com produto, NCM, CFOP, alíquotas e valores. O mesmo arquivo traz nome, CPF, CNPJ e endereço de quem vende e de quem compra.

**Opções.** Guardar a nota para abrir depois, transformar a nota em empresa ou ler, mostrar e esquecer.

**Escolha.** Ler uma NF-e de cada vez, sem DTD, sem endereço externo e com limite de tamanho. Nome, documento, endereço e chave de acesso não são lidos. A nota fica só na memória: não entra nos recentes, na recuperação nem em arquivo. Cada item é uma venda do [motor de sempre](0012-empresa-soma-de-operacoes.md), com as alíquotas que a nota declara.

**Consequência.** Para rever a nota é preciso abrir o arquivo de novo. O que a nota não diz (o regime de quem tem CRT 3 quando o PIS não mostra, a receita de quem é do Simples e o que o cliente é) a página pergunta. Item que o programa não calcula fica fora, com o valor e o motivo.
