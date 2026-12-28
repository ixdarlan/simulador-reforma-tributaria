# 15. O Raio X da nota aponta diferença, não erro

**Contexto.** Desde agosto de 2026 a NF-e de quem é do regime normal traz o código de classificação (cClassTrib) e a conta de IBS e CBS. O cliente quer saber se a nota que emitiu está certa. O NCM nem sempre decide o código: a regra pode depender de quem compra, do uso ou de uma parte do produto.

**Opções.** Dizer "certo" ou "errado", ou apontar o que difere, com o escrito, o esperado e a norma.

**Escolha.** "Difere" no código só quando o NCM tem uma resposta: nenhuma regra na tabela, ou uma regra do próprio produto. Código que a tabela lista para o NCM nunca difere do geral, porque depende da condição dele, e onde há regra assim o programa não diz quanto seria pelo código geral. Com mais de uma regra, parte, opção ou ponto em dúvida, "Confira". Redução, alíquota de teste de 2026 e conta que não batem são "Difere". Nota sem os campos é dita como tal: antes da data do emitente, só como aviso; quem é do Simples, a partir de 01/03/2027, como "Confira", porque o XML não diz se houve opção pelo regime regular. As datas são do Ato Conjunto RFB/CGIBS 4/2026, com as mudanças do 7 e do 27/2026.

**Base e totais (2.12.0).** A base é refeita pela LC 214, art. 12: valor, frete, seguro, outras despesas, Imposto de Importação e Seletivo, menos desconto, ICMS (com o fundo, o DIFAL e o monofásico), PIS, Cofins e ISS. A Receita não valida essa base (a NT 2025.002 tirou a regra UB16-10), e a folga de 1 centavo é escolha do programa. Vira "Confira" quando o XML não decide quanto sai: ICMS desonerado, diferido ou cobrado antes (CST 60 e 61), redução da base, devolução, item que não soma na nota, CST diferente de 000 e 200 ou código sem conta. Não é conferida no Simples, na importação nem em nota de complemento ou de ajuste. Os totais de IBS e CBS são a soma dos itens (regras W34 a W56).

**A pasta inteira (2.15.0).** O Raio X revisa as notas já lidas na soma do mês, na memória, sem ler arquivo de novo nem gravar. Entram as vendas, as compras, as devoluções e as entradas emitidas pela própria empresa; ficam de fora a repetida, a cancelada, a não autorizada, a de teste, a de terceiros e a linha de planilha. Só é listada a nota com "Difere" ou "Confira", primeiro o que difere; o aviso de nota antiga sem os campos é só contado. A lista não leva nome de cliente nem de fornecedor.

**Consequência.** O Raio X não confere os totais da nota fora do IBS e da CBS, os do monofásico, do crédito presumido e do estorno, a alíquota efetiva das compras de governo nem as alíquotas de 2027 em diante, e não diz que a Sefaz aceita a nota.
