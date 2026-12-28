# 14. A nota fiscal é lida e esquecida

**Contexto.** O cliente tem o XML da nota, com produto, NCM, CFOP, alíquotas e valores. O mesmo arquivo traz nome, CPF, CNPJ e endereço de quem vende e de quem compra.

**Opções.** Guardar a nota para abrir depois, transformar a nota em empresa ou ler, mostrar e esquecer.

**Escolha.** Ler cada NF-e sem DTD, sem endereço externo e com limite de tamanho, e no máximo 5.000 arquivos por vez. CPF, endereço, e-mail e o nome de quem não tem CNPJ não são lidos. O nome de quem tem CNPJ fica na memória, só para a tela do mapa de clientes e fornecedores ([decisão 16](0016-nomes-de-terceiros-so-na-tela.md)). Do CNPJ (os 8 primeiros números) e da chave de acesso fica só um resumo SHA-256, na memória: serve para achar nota repetida, casar o cancelamento com a nota e saber se a empresa vende ou compra. O resumo não é mostrado nem gravado, e não é sigilo: quem tem a lista de CNPJ refaz o resumo. A nota fica só na memória: não entra nos recentes, na recuperação nem em arquivo. Cada item é uma venda do [motor de sempre](0012-empresa-soma-de-operacoes.md), com as alíquotas que a nota declara. Na planilha de notas vale o mesmo: a coluna com o nome do cliente ou do fornecedor não é lida, o CPF é ignorado, e a do CNPJ só vira o resumo.

A soma do mês vira o mês da empresa pelo caminho do Importar: nada muda antes de a pessoa conferir e usar. O que se grava na empresa são os grupos de produtos com os valores somados, como no SPED, sem o CNPJ.

**Consequência.** Para rever a nota é preciso abrir o arquivo de novo. O que a nota não diz (o regime de quem tem CRT 3 quando o PIS não mostra, a receita de quem é do Simples e o que o cliente é) a página pergunta. Item que o programa não calcula fica fora, com o valor e o motivo.
