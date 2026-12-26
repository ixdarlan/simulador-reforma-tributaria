# Importar o SPED

O programa lê a **ECD**, o arquivo da contabilidade, e monta a empresa sozinho: receita, compras, despesas, estoque e prazos, na média do mês. Nada é obrigatório: tudo também se digita ou se cola do Excel.

As duas EFD ainda não são lidas. Quem solta uma recebe essa resposta, e nada muda.

## O que é lido

| Registro | Para quê |
|---|---|
| `0000` | Nome, CNPJ, estado, período e plano de contas oficial |
| `I010` | Tipo do livro |
| `I050` e `I051` | As contas e o código oficial de cada uma |
| `I150` e `I155` | Saldos de cada mês: estoque, clientes e fornecedores |
| `I350` e `I355` | Resultado antes do encerramento: receita, custo e despesa |

O resto é pulado sem abrir. Os lançamentos e os históricos deles (`I200` e `I250`) **nunca são lidos**.

## De onde vem cada número

- **Lido:** está no arquivo.
- **Deduzido:** saiu de uma conta com o que está no arquivo. As compras, por exemplo, são o custo mais o que o estoque cresceu.
- **Falta responder:** o arquivo não diz. Entra sem crédito até alguém responder.
- **Fora da conta:** folha, imposto, depreciação e juros, cada um com o motivo.

Cada conta vai para uma área pelo código oficial. Sem código, vale o nome, se ele for claro. Nome vago, como "Despesas gerais", vira pergunta. Essa divisão é **interpretação do programa**, e não regra da Receita. Está em [`plano-referencial.json`](../dados/parametros/plano-referencial.json), a partir das [tabelas da ECF](https://www.gov.br/sped/pt-br/assuntos/escrituracoes-digitais/ecf/manuais-e-documentos-tecnicos/tabelas-dinamicas-e-planos-de-contas-referenciais-leiaute-12-atualizacao-28-05-2026).

## O que a ECD não diz

Ela é um resumo do ano. Não tem produto, NCM nem fornecedor. Por isso o programa pergunta, da resposta que mais muda a conta para a que menos muda:

- quanto das compras vem de fornecedor do Simples;
- quanto as vendas cresceram desde o ano do arquivo;
- quanto dos serviços vem de pessoa física ou do Simples;
- quanto se vende para outras empresas;
- se cada conta sem área dá crédito.

Dá para pular todas.

## Confere com o arquivo?

O programa calcula o ICMS, o PIS, a Cofins e o resultado do ano com o que montou, e compara com o que a contabilidade registrou. Quando não bate, mostra a diferença e o que costuma causar.

## Importar de novo

Com uma empresa aberta, dá para criar outra ou atualizar a que está na tela. Atualizar troca só o que veio de arquivo: o que alguém digitou ou corrigiu fica. Arquivo de outro CNPJ sempre abre uma empresa nova. As duas coisas se desfazem.

## Privacidade

O programa não usa a internet, não copia o SPED e não guarda nem o caminho dele. A empresa salva leva o nome, o CNPJ, os totais e o nome das contas. "Salvar sem nomes" tira o nome, o CNPJ e a origem de cada número. Os nomes das contas continuam: confira antes de mandar a alguém.

## Com que foi testado

Só com arquivos inventados, gerados por um teste que segue o manual da ECD. **Nenhum passou pelo validador da Receita, e nenhum SPED de empresa de verdade foi usado.** Se o seu não abrir ou não bater, conte em uma [issue](https://github.com/ixdarlan/simulador-reforma-tributaria/issues), sem mandar o arquivo.
