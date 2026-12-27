# Arquitetura

A ideia central: **o motor não sabe que existe uma janela, e a lei não fica escrita no código.**

```mermaid
flowchart TD
  APP["Simulador.App<br>janela (WPF)"] --> EMP["Simulador.Empresa<br>o mês inteiro"]
  APP --> SPED["Simulador.Sped<br>lê a ECD e as EFD"]
  SPED --> EMP
  EMP --> REL["Simulador.Relatorio<br>PDF, CSV, arquivo salvo"]
  EMP --> TAB
  APP --> REL
  CLI["Simulador.Cli<br>linha de comando"] --> REL
  APP --> TAB["Simulador.Parametros<br>tabelas embutidas"]
  CLI --> TAB
  REL --> MOT["Simulador.Motor<br>cálculo"]
  TAB --> MOT
  OFI["Calculadora oficial"] --> IMP["Importador"]
  IMP -. gera .-> DAD[("dados/parametros")]
  DAD --> TAB
  OFI --> ORA["Oráculo"]
  ORA -. compara .-> MOT
```

| Projeto | Faz | Não faz |
|---|---|---|
| `src/Simulador.Motor` | Fórmulas, comparação e memória de cálculo | Ler arquivo, relógio ou rede |
| `src/Simulador.Parametros` | Lê e confere as tabelas; busca produto | Calcular imposto |
| `src/Simulador.Relatorio` | PDF, CSV, textos, geometria do gráfico, abrir e salvar | Decidir regra |
| `src/Simulador.Empresa` | Soma vendas, compras e despesas de um mês; caixa, agenda, estoque, máquinas, contratos e arquivo da empresa; classifica uma lista de produtos; lê NF-e por XML, revisa o código e a conta de IBS e CBS e soma as de um mês | Ter fórmula de imposto, salvo a soma do DAS |
| `src/Simulador.Sped` | Reconhece e lê os três arquivos do SPED, e monta a empresa | Guardar o arquivo, ler lançamento |
| `src/Simulador.Cli` | `simular`, `verificar`, `tabelas`, `tudo` | Ter fórmula de imposto |
| `src/Simulador.App` | A janela | Ter fórmula de imposto |
| `ferramentas/Simulador.Importador` | Transforma a base oficial em JSON | Ir dentro do EXE |
| `ferramentas/Simulador.Oraculo` | Compara o motor com a calculadora oficial | Ir dentro do EXE |

## Regras da casa

1. Dinheiro e alíquota são `decimal`. Um teste recusa `double` no motor e nas tabelas.
2. Toda alíquota tem norma, link, data de leitura e situação.
3. Todo número do resultado tem uma linha de memória, com a conta e a norma.
4. Nenhuma biblioteca de terceiros em `src/`. O PDF e o gráfico são escritos aqui.
5. O programa não acessa a internet. Um teste procura uso de rede em `src/`.

## Quando a lei muda

1. Abrir a norma no site oficial e anotar a data.
2. Editar o JSON em `dados/parametros`: fechar a vigência do valor antigo e criar o novo.
3. Rodar `simulador verificar` e `simulador tudo --saida docs/gerado`.
4. Registrar em [mudanças](../CHANGELOG.md) e, se um ponto se resolveu, em [pontos em aberto](pontos-em-aberto.md).

Os testes das fórmulas usam uma cópia congelada das tabelas, em `testes/tabelas-congeladas`. Mudar uma alíquota não quebra teste de fórmula.

## Decisões

| | Decisão |
|---|---|
| 1 | [Uma venda como unidade](decisoes/0001-uma-venda.md) |
| 2 | [.NET 10 e WPF em um arquivo](decisoes/0002-dotnet-wpf-um-arquivo.md) |
| 3 | [Nenhuma biblioteca de terceiros](decisoes/0003-sem-terceiros.md) |
| 4 | [Alíquota é dado, com fonte e situação](decisoes/0004-aliquota-como-dado.md) |
| 5 | [Arredondar metade para o par](decisoes/0005-arredondamento.md) |
| 6 | [CBS e IBS dentro da base do ICMS e do ISS](decisoes/0006-base-do-icms.md) |
| 7 | [Sem acesso à rede](decisoes/0007-sem-rede.md) |
| 8 | [Assinatura do executável](decisoes/0008-assinatura.md) |
| 9 | [Gráfico em pontos, cinza e violeta](decisoes/0009-pontos-cinza-e-violeta.md) |
| 10 | [O que fica no computador](decisoes/0010-o-que-fica-no-computador.md) |
| 11 | [As ferramentas partem da venda](decisoes/0011-ferramentas-partem-da-venda.md) |
| 12 | [A empresa é uma soma de vendas e compras](decisoes/0012-empresa-soma-de-operacoes.md) |
| 13 | [O SPED é lido e esquecido](decisoes/0013-sped-nao-guarda-o-arquivo.md) |
| 14 | [A nota fiscal é lida e esquecida](decisoes/0014-nota-lida-e-esquecida.md) |
| 15 | [O Raio X da nota aponta diferença, não erro](decisoes/0015-raio-x-so-aponta.md) |
