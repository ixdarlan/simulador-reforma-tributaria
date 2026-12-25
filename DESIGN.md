# Design

Como a janela, o PDF e as imagens do Simulador são desenhados. O código usa os nomes desta página; os valores ficam em [`Temas/`](src/Simulador.App/Temas). Testes conferem o contraste, as chaves dos dois temas e que nenhuma tela tenha cor ou medida solta.

## Princípios

1. **A resposta vem primeiro.** Frase, depois números, depois gráfico, depois tabela, depois a conta.
2. **Cinza é hoje, violeta é a reforma.** Forte para a CBS, claro para o IBS. O Seletivo é rosa, porque não substitui nada.
3. **Cheio é lei, vazado é projeção.** No gráfico e na tabela. O PDF ainda usa barras, com listras na projeção.
4. **Um lugar ousado só:** a régua em pontos. Tudo em volta é quieto.
5. **Nada cobre a resposta.**
6. **Toda marca tem a palavra ao lado.** Cor e forma nunca falam sozinhas.
7. **Um painel existe se responde alguma coisa.**

## Cores

| Nome | Escuro | Claro | Papel |
|---|---|---|---|
| `Fundo` | `#0D0C0F` | `#F5F5F7` | Janela, menu, barra do topo |
| `Painel` | `#131215` | `#FFFFFF` | Painéis |
| `Relevo` | `#1B1A1F` | `#F0EFF3` | Campo, item escolhido, coluna acesa |
| `Realce` | `#232229` | `#E8E7ED` | Mouse em cima, opção marcada |
| `Fio` | `#26252B` | `#E3E2E8` | Linhas e contorno dos painéis |
| `Borda` | `#6A6973` | `#84838E` | Linha de baixo do campo, base do gráfico |
| `Marcada` | igual a `Realce` | igual a `Realce` | Contorno da opção marcada. Só aparece no alto contraste |
| `Texto` | `#F1F0F4` | `#1A191E` | Texto, foco, número escolhido |
| `Apoio` | `#A6A5AD` | `#5C5B65` | Texto de apoio, ícones |
| `Erro` | `#FF9A90` | `#B3261E` | Só erro |
| `ImpostosDeHoje` | `#808082` | `#6F6E77` | ICMS, ISS, PIS, Cofins, IPI |
| `Cbs` | `#6E50D9` | `#5B35C6` | CBS |
| `Ibs` | `#998DEE` | `#897AE1` | IBS |
| `Seletivo` | `#D45E93` | `#B3316D` | Imposto Seletivo |
| `PrecoLiquido` | `#4E4D55` | `#C6C5CD` | Preço sem imposto, sempre com o nome escrito |
| `Acento` · `AcentoMouse` | `#6E50D9` · `#6146BF` | `#5B35C6` · `#502FAE` | Período escolhido e botão de decisão |
| `AvisoFundo` · `AvisoBorda` | `#1E1B2B` · `#463B7A` | `#F1EEFC` · `#C9BFF3` | Aviso que pede decisão |
| `Principal` | `#ECECEE` | `#1A191E` | Botão principal, um por tela |
| `Certo` · `Atencao` | `#5DBB8D` · `#D9A13B` | `#1E7F55` · `#935F00` | Estado de arquivo |

- Texto tem contraste de 4,5 ou mais; marca, de 3 ou mais, sobre `Fundo`, `Painel` e `Relevo`.
- **Dado nunca fica sobre `Realce`:** ali a CBS cai para 2,86.
- Imposto que sobe ou desce **nunca** é vermelho ou verde. Subir é ruim para quem paga e pode ser bom para quem toma crédito.
- No alto contraste do Windows, todas as cores vêm do sistema.

## Letra

Segoe UI Variable, que já vem no Windows 11; no 10, Segoe UI. Nenhuma fonte é baixada nem distribuída.

| Nome | Tamanho/linha | Peso | Uso |
|---|---|---|---|
| `LetraPequena` | 12/16 | normal | Apoio, contagem, rótulo do gráfico. É o menor tamanho |
| `LetraCorpo` | 13/18 | normal | Tudo o mais |
| `LetraTitulo` | 15/20 | semi | Título de painel |
| `LetraMedia` | 17/23 | normal ou semi | No lugar da de 20, na janela estreita |
| `LetraNumero` | 20/27 | normal na frase, semi no número | A frase e os números de cima |
| `LetraDestaque` | 28/34 | semi | Um por página, no máximo |

Dois pesos: 400 e 600. Coluna de números com algarismos de mesma largura, alinhada à direita. `R$` e o número nunca se separam.

## Medidas

- **Espaço:** 2 · 4 · 6 · 8 · 12 · 16 · 24 · 32.
- **Canto:** 6 em controle, 10 em painel.
- **Linha:** 1 px em `Fio`. O campo tem linha de baixo em `Borda`.
- **Sombra:** só no que flutua (lista aberta, menu, "Ir para").
- **Controle:** 30 de altura, linha de tabela 30 (26 na janela estreita).
- **Ícone:** 16, com traço de 1,4 e ponta reta. Desenhos próprios, em `Icones.xaml`. O nome vai ao lado ou na dica.
- **Rolagem:** barra de 6 em `Borda`, sem trilho. Com o mouse em cima, 10.

## Componentes

| Componente | Regra |
|---|---|
| Botão principal | A ação da página. Um por tela |
| Botão de decisão | Violeta. Só para o que muda o resultado: "Trocar" |
| Botão comum, de ícone e ligação | O resto. Texto começa com verbo e diz o resultado |
| Campo | Nome à esquerda. Erro na linha do campo e no texto embaixo |
| Segmento | Duas a quatro opções curtas. ← e → trocam |
| Número | Três ou quatro no alto. Cada um escolhe o que o gráfico mostra |
| Régua em pontos | O gráfico é também o seletor de período |
| Painel | Fundo `Painel`, fio de 1 px, canto 10, sem sombra. No máximo uma caixa dentro |
| Aviso com decisão | Um por página, o de maior efeito, com o valor em reais |
| Tabela | Número à direita, total fixo embaixo quando a lista rola |

**Situação do número:** quadrado cheio, oficial · lápis, informado por você · quadrado meio cheio, interpretação · losango dividido, em disputa · quadrado vazado, projeção. Num conjunto, vale a mais fraca.

**Foco:** anel de 2 px em `Texto`, a 2 px do controle. No campo, a linha de baixo engrossa.

**Movimento:** 120 ms para o mouse, 160 ms para a coluna acesa e as barras. Com as animações do Windows desligadas, tudo troca de uma vez.

## Texto

Frase curta, voz ativa, a mesma palavra para a mesma coisa. Erro diz o que houve e como resolver. Nada em caixa-alta nem em itálico.
