# Acessibilidade

O alvo é a WCAG 2.1, nível AA, no que cabe a um programa de Windows. Este documento diz o que foi conferido, o que falhou e foi consertado, e o que ninguém testou ainda. Conferido em 25/12/2026, na versão em andamento.

## Teclado

Percorrido na janela de verdade, com teclas de verdade e sem mouse, no Windows 11.

| Tecla | O que faz | Resultado |
|---|---|---|
| Tab e Shift+Tab | Próximo controle: menu, topo, entrada, números, gráfico, tabela | Funcionou |
| F6 e Shift+F6 | Próxima parte: menu, topo, entrada, resultado | Funcionou |
| ← → Home End | Período do gráfico | Funcionou |
| ← → | Opção de um segmento, número do alto, aba | Funcionou |
| ↑ ↓ | Menu, listas e linhas da conta | Funcionou |
| ← → ↑ ↓ | Número da tabela | Funcionou |
| Enter | Escolhe na busca e em Ir para, abre a conta de um número, abre a página | Funcionou |
| Esc | Fecha a busca, Ir para, Hipóteses, os menus e as janelas pequenas, e devolve o foco | Funcionou |
| Esc na conta | Volta ao número que a abriu | Faltava, e foi feito |
| Ctrl+K, Ctrl+H, Ctrl+E, F1 | Ir para, Hipóteses, Exportar, Sobre | Funcionou |
| Ctrl+Z, Ctrl+Y | Desfazer e refazer | Funcionou |
| Ctrl+N | Nova venda | Funcionou |
| Ctrl+I | Importar SPED | Só nos testes automáticos |
| Ctrl +, Ctrl −, Ctrl 0 | Zoom | Funcionou |
| Ctrl+O, Ctrl+S, Ctrl+Shift+S | Abrir, salvar, salvar como | Só nos testes automáticos, sem abrir a caixa do Windows |

## Leitor de tela

Foi lida a árvore que o Windows entrega ao Narrador: o nome, o tipo e o estado de cada controle, com a janela aberta e a venda mudando. Um teste automático repete a leitura nos 17 exemplos, em todas as abas e páginas.

**O que falhou e foi consertado**
- Produto da busca, tributação, ponto em aberto, item do menu e linha das tabelas eram lidos com o texto interno do programa.
- As caixas de escolha diziam o nome do campo, e não o que estava escolhido.
- "Ver todos os períodos" e "Copiar a conta" recebiam o foco, e o leitor dizia só o nome da janela.
- O resultado era lido antes da entrada.
- Depois de uma conta nova, uma linha igual à anterior podia sumir da leitura.
- A resposta nova não era dita. Agora é, um segundo depois da última tecla. O campo com erro, a busca e os recados também.

## Zoom

De 80% a 200%, sem texto cortado, conferido por testes e por imagens em 1024 × 640, 1280 × 760 e 1600 × 900.

## Cor

Os contrastes dos dois temas são medidos por teste, com as regras em [`DESIGN.md`](../DESIGN.md). Situação e projeção têm sempre uma palavra ou uma forma junto da cor.

## O que não foi testado

- A fala do Narrador, ouvida por uma pessoa. Foi conferido o texto que ele recebe, e não o que sai no alto-falante.
- NVDA e JAWS.
- O tema de alto contraste ligado no Windows. As cores dele são conferidas por teste, sem trocar a configuração do computador.
- A escala do Windows em 125%, 150% e 175% num monitor de verdade. Só o gráfico foi testado nessas escalas, fora da tela.
- Pessoas que usam leitor de tela, lupa ou só o teclado no dia a dia. Se você é uma delas e algo não funcionou, abra uma [issue](https://github.com/ixdarlan/simulador-reforma-tributaria/issues).
