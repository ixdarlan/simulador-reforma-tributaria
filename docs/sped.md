# Importar o SPED

O programa lê três arquivos e monta a empresa na média do mês. **Um só já serve**, e dá para juntar os outros depois. Nada é obrigatório: tudo também se digita ou se cola do Excel.

| Arquivo | O que dá |
|---|---|
| **ECD** | O tamanho da empresa: receita, custo, despesas, estoque e prazos do ano |
| **EFD-Contribuições** | O que se vende, produto a produto, com o PIS e a Cofins de cada um |
| **EFD ICMS/IPI** | O que se compra, de quem, o ICMS das notas, a energia, o frete e o inventário, item por item |

Das EFD, quantos meses quiser: vale a média. Do mesmo mês fica a retificadora, ou a última. Filiais do mesmo CNPJ se somam. Arquivo de outra empresa é recusado.

## O que é lido

| Arquivo | Registros |
|---|---|
| ECD | `0000`, `I010`, `I050`, `I051`, `I150`, `I155`, `I350`, `I355` |
| EFD-Contribuições | `0000`, `0110`, `0200`, `A100`, `A170`, `C010`, `C100`, `C170`, `C175`, `C180` a `C191`, `F100`, `F500` a `F560`, `M200`, `M600` |
| EFD ICMS/IPI | `0000`, `0150`, `0200`, `C100`, `C170`, `C190`, `C500`, `D100`, `E110`, `H005`, `H010` |

O resto é pulado. Os lançamentos da ECD e os históricos deles (`I200` e `I250`) **nunca são lidos**. Venda registrada só em cupom ou em outro documento que o programa ainda não lê vira aviso, com o nome do registro.

## Como os três se juntam

- **O tamanho vem da ECD,** e a divisão por produto, das EFD. Se as vendas diferem em mais de 2%, o programa pergunta qual usar e diz o ano de cada uma.
- **Sem ECD,** o tamanho vem das EFD, e as despesas são só as que elas trazem: energia, frete, aluguel, serviços e material.
- **Cada produto recebe a regra do código dele** na reforma. Código que as tabelas não têm fica com a regra geral.
- **Fornecedor com ICMS entre 1,36% e 3,98%** passa um crédito do tamanho do que o Simples passa. O programa pergunta. Sem resposta, trata como Simples, que dá menos crédito.
- **Acima de 200 produtos,** os menores viram uma linha só.
- **Ficam fora da conta, com o valor à vista:** produto com ICMS-ST, exportação, compra de máquina e outras receitas que o arquivo não explica.

Esse jeito de juntar é **interpretação do programa**, e não regra da Receita.

## De onde vem cada número

- **Lido:** está no arquivo.
- **Deduzido:** saiu de uma conta com o que está nos arquivos. As compras da ECD, por exemplo, são o custo mais o que o estoque cresceu.
- **Falta responder:** o arquivo não diz. Entra sem crédito até alguém responder.
- **Fora da conta:** folha, imposto, depreciação, juros e os casos acima, cada um com o motivo.

Cada conta da ECD vai para uma área pelo código oficial. Sem código, vale o nome, se ele for claro. Nome vago, como "Despesas gerais", vira pergunta. A divisão está em [`plano-referencial.json`](../dados/parametros/plano-referencial.json), a partir das [tabelas da ECF](https://www.gov.br/sped/pt-br/assuntos/escrituracoes-digitais/ecf/manuais-e-documentos-tecnicos/tabelas-dinamicas-e-planos-de-contas-referenciais-leiaute-12-atualizacao-28-05-2026).

## O que os arquivos não dizem

O programa pergunta, da resposta que mais muda a conta para a que menos muda:

- qual tamanho usar, quando a ECD e as EFD discordam;
- quanto das compras vem de fornecedor do Simples, ou se os que parecem ser são mesmo;
- quanto as vendas cresceram desde o ano dos arquivos;
- quanto dos serviços vem de pessoa física ou do Simples;
- quanto se vende para outras empresas;
- se cada conta sem área dá crédito.

Dá para pular todas.

## Confere com os arquivos?

O programa calcula o ICMS, o PIS, a Cofins e o resultado com o que montou, e compara com o que a contabilidade e as EFD registraram. Quando não bate, mostra a diferença e o que costuma causar. Com o tamanho da ECD diferente do das EFD, o imposto das EFD não é comparado: seria de outro mês.

## Importar de novo

Com uma empresa aberta, dá para criar outra ou atualizar a que está na tela. Atualizar troca só o que veio de arquivo: o que alguém digitou ou corrigiu fica. Arquivo de outro CNPJ sempre abre uma empresa nova. As duas coisas se desfazem.

## Privacidade

O programa não usa a internet, não copia o SPED e não guarda nem o caminho dele. A empresa salva leva o nome, o CNPJ, os totais e o nome das contas e dos produtos. O nome dos fornecedores aparece só na pergunta, e não é salvo. "Salvar sem nomes" tira o nome, o CNPJ e a origem de cada número. Os nomes das contas e dos produtos continuam: confira antes de mandar a alguém.

## Com que foi testado

Só com arquivos inventados, gerados por testes que seguem o manual da ECD, o guia da EFD-Contribuições (versão 1.35) e o da EFD ICMS/IPI (versão 3.2.5). **Nenhum passou pelo validador da Receita, e nenhum SPED de empresa de verdade foi usado.** Se o seu não abrir ou não bater, conte em uma [issue](https://github.com/ixdarlan/simulador-reforma-tributaria/issues), sem mandar o arquivo.
