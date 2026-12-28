<div align="center">

<img src="docs/imagens/icone.png" width="88" alt="">

# Simulador da Reforma Tributária

**Quanto muda o preço de uma venda, de hoje até 2033, com a conta aberta e a norma de cada número.**

[![Verificação](https://github.com/ixdarlan/simulador-reforma-tributaria/actions/workflows/ci.yml/badge.svg)](https://github.com/ixdarlan/simulador-reforma-tributaria/actions/workflows/ci.yml)
[![Calculadora oficial](https://github.com/ixdarlan/simulador-reforma-tributaria/actions/workflows/oraculo.yml/badge.svg)](https://github.com/ixdarlan/simulador-reforma-tributaria/actions/workflows/oraculo.yml)

[**Baixar para Windows**](https://github.com/ixdarlan/simulador-reforma-tributaria/releases/latest)

[Metodologia](docs/metodologia.md) · [O que a lei ainda não resolveu](docs/pontos-em-aberto.md) · [English](#in-english)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/imagens/mercadoria-escuro.png">
  <img src="docs/imagens/mercadoria-claro.png" alt="A janela do programa: a venda descrita à esquerda; à direita, a resposta, o gráfico em pontos de 2026 a 2033 e a tabela de impostos" width="100%">
</picture>

</div>

De 2026 a 2033, cinco tributos saem de cena (PIS, Cofins, IPI quase todo, ICMS e ISS) e três entram: **CBS**, **IBS** e **Imposto Seletivo**. No meio do caminho, os dois sistemas valem juntos.

Você descreve **uma venda** ou **o mês da empresa**. O programa calcula os impostos de hoje e os de cada etapa, lado a lado.

## O que ele responde

- **O preço sobe ou cai?** Em cada período, repassando todo o imposto.
- **E se eu segurar o preço?** Quanto sobra para quem vende.
- **Quanto custa para quem compra?** Depois dos créditos.
- **Por quanto vender para sobrar o mesmo?** O preço de cada período.
- **Qual fornecedor sai mais barato?** De duas a quatro propostas, depois do crédito, e o preço em que cada uma empata.
- **No Simples, vale pagar CBS e IBS por fora do DAS?** O que muda por mês, para você e para o seu cliente.
- **E se fosse outro regime, estado ou produto?** Duas vendas lado a lado, em um arquivo só.
- **E a empresa inteira?** Vendas, compras, imposto a recolher, caixa e o que sobra no mês. Os produtos entram um a um, colados do Excel ou abertos de uma planilha .xlsx ou .csv.
- **O contrato aguenta até 2033?** Quanto sobra a menos com o preço travado, em um PDF com a tabela na primeira página e a conta de um mês, período a período, nas seguintes.
- **O estoque e as máquinas dão crédito?** Quanto, e até quando pedir.
- **Que código vai na nota?** O cClassTrib de uma lista inteira de produtos, com o artigo da lei.
- **De onde saiu este número?** A conta, a norma e o link.
- **Isso já é lei?** O que é projeção aparece em pontos vazados, sempre com o nome escrito.

**O mês da empresa, área por área**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/imagens/empresa-escuro.png">
  <img src="docs/imagens/empresa-claro.png" alt="Página Visão geral: uma loja que vende R$ 100.000,00 por mês, com o imposto a recolher, a sobra, os créditos e as vendas que empatam, e a tabela de cada área" width="100%">
</picture>

**Cada número abre a conta e a norma**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/imagens/memoria-escuro.png">
  <img src="docs/imagens/memoria-claro.png" alt="Aba A conta: o ICMS de 180,50 aberto, com a conta 1.002,78 × 18% e os links das normas" width="100%">
</picture>

**Qual fornecedor sai mais barato, depois do crédito**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/imagens/fornecedores-escuro.png">
  <img src="docs/imagens/fornecedores-claro.png" alt="Página Fornecedores: a proposta A, de R$ 1.000,00, custa 742,08 depois do crédito; a B, do Simples, de R$ 900,00, custa 868,29" width="100%">
</picture>

**A empresa montada a partir do SPED**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/imagens/importar-escuro.png">
  <img src="docs/imagens/importar-claro.png" alt="Página Importar: a ECD e as duas EFD lidas, as vendas de cada produto, de onde veio cada número, o que falta responder e se confere com os arquivos" width="100%">
</picture>

**A nota fiscal, pelo XML**

Abra o XML de uma NF-e, ou arraste o arquivo para a janela: a página Nota fiscal mostra cada item e o total, hoje e em cada período até 2033. No alto, o Raio X revisa a nota como foi emitida: o código de classificação (cClassTrib) contra o NCM, a redução, a base de cálculo, a conta de IBS e CBS e os totais, cada diferença com o escrito, o esperado e a norma. Ele não diz se a Sefaz aceita a nota. CPF e endereço não são lidos, do CNPJ só fica um resumo na memória, e nada é gravado. Depois de somar uma pasta de notas na página Importar, o botão Raio X das notas faz essa revisão em todas e lista só as que têm divergência; cada uma abre na página Nota fiscal.

Arraste a pasta com os XML do mês e o programa soma as notas na empresa: vendas por produto, devoluções abatidas, nota repetida contada uma vez e as compras dos fornecedores que estiverem na pasta. Sem os XML, o relatório de notas do seu sistema em planilha entra pelo mesmo caminho. Depois de somar a pasta, "Ver clientes e fornecedores" separa quem toma crédito, quem paga a conta inteira e de quem pedir desconto. Os nomes aparecem só na tela e não são gravados.

**Um contrato com o preço travado**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/imagens/contratos-escuro.png">
  <img src="docs/imagens/contratos-claro.png" alt="Página Contratos: um serviço de R$ 10.000,00 por mês até 12/2033 deixa sobrar R$ 60.347,88 a menos com o preço travado, com a conta de cada período" width="100%">
</picture>

**O código de cada produto para a nota fiscal**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/imagens/cadastros-escuro.png">
  <img src="docs/imagens/cadastros-claro.png" alt="Página Cadastros: oito produtos com o cClassTrib, o desconto e o artigo da lei; um pede escolha, um está sem NCM e um tem NCM que não existe" width="100%">
</picture>

**Duas vendas lado a lado**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/imagens/comparar-escuro.png">
  <img src="docs/imagens/comparar-claro.png" alt="Página Comparar: a mesma venda no Lucro Real e no Lucro Presumido, com a diferença de imposto em cada período" width="100%">
</picture>

**O que a lei não resolveu, em reais**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/imagens/em-aberto-escuro.png">
  <img src="docs/imagens/em-aberto-claro.png" alt="Aba Em aberto: cada dúvida da lei que mexe nesta venda, com quanto ela muda o preço" width="100%">
</picture>

## Uma conta explicada

Mercadoria de **R$ 1.000,00**, empresa no Lucro Real, ICMS de 18%, em março de 2027:

| Passo | Conta | Resultado |
|---|---|--:|
| 1. Tirar os impostos de hoje | 1.000,00 − 180,00 de ICMS − 75,85 de PIS e Cofins | **744,15** |
| 2. CBS | 744,15 × 10,4% | 77,39 |
| 3. IBS | 744,15 × 0,05%, duas vezes | 0,74 |
| 4. ICMS, que entra na própria base | (744,15 + 77,39 + 0,74) ÷ 0,82 × 18% | 180,50 |
| 5. **Preço novo** | 744,15 + 77,39 + 0,74 + 180,50 | **1.002,78** |

Em 2033, sem ICMS, a mesma venda sai por **R$ 951,85** se a alíquota somada for de 27,91%. Essa alíquota é estimativa oficial, não lei.

O resultado depende da venda. Um **serviço** de R$ 1.000,00 no Lucro Presumido vai no sentido contrário: **R$ 1.168,45** em 2033. Veja os [exemplos calculados](docs/gerado/exemplos.md).

## Dá para confiar?

- **Contra a Receita.** Seletivo, CBS e IBS foram comparados com a [calculadora oficial](https://github.com/ReceitaFederal/calculadora-rtc-regime-regular): **1.648 valores iguais, nenhuma diferença**. A comparação roda toda semana.
- **Contra a lei.** Seis listas com desconto, entre elas a cesta básica, são conferidas com a LC 214, produto a produto.
- **Contra si mesmo.** 6.000 vendas sorteadas são calculadas de dois jeitos independentes.
- **À mão.** Os casos da metodologia são testes automáticos.
- **À vista.** A [validação](docs/validacao.md) diz também o que nenhuma prova cobre.

## Baixar e abrir

1. Baixe o `SimuladorReforma.exe` na [página de versões](https://github.com/ixdarlan/simulador-reforma-tributaria/releases/latest).
2. Abra. Não precisa instalar nada. Windows 10 ou 11, 64 bits.

Usou uma versão antes da 2.0? Elas erravam em alguns casos, como salgados, energético, vacina e plano de saúde. [Veja o que foi corrigido](CHANGELOG.md).

> [!IMPORTANT]
> O executável **ainda não tem assinatura digital**. O Windows pode avisar que não conhece o programa, e o Controle Inteligente de Aplicativos pode bloqueá-lo. Não desligue proteções por causa dele: se bloquear, dá para compilar do código.

Para conferir se o arquivo é o que o GitHub gerou, compare com o SHA-256 da página da versão:

```powershell
Get-FileHash SimuladorReforma.exe
```

O programa não acessa a internet. O que você digita fica no seu computador: as preferências, os últimos arquivos e o que ainda não foi salvo ficam em `%LOCALAPPDATA%\SimuladorReforma`, e um botão em Preferências apaga tudo.

São 17 vendas prontas e uma empresa de exemplo no menu do alto. **Ctrl+K** acha qualquer coisa pelo nome, e **F1** mostra as teclas. Dá para usar só com o teclado e com zoom de até 200%: veja [o que foi testado](docs/acessibilidade.md).

## Limites

- Explica e estima. **Não substitui o contador nem a legislação.**
- A empresa é **estimativa para decidir. Não serve para pagar imposto.** Os números são digitados, colados ou abertos de planilha (.xlsx e .csv), ou lidos do SPED (ECD, EFD-Contribuições e EFD ICMS/IPI), em uma leitura testada só com arquivos inventados.
- Não recomenda regime: isso depende da folha e do lucro, que ele não vê.
- Não calcula substituição tributária, combustíveis, bancos e seguros, apostas, ônibus e metrô na cidade, cigarros, veículos de fábrica, livros nem cashback. Quando não calcula, diz o motivo.
- O cClassTrib sugerido vem do NCM. A lei dá a regra ao produto, e não só ao código: a classificação final é da empresa.
- O ICMS sugerido é o padrão do estado. Confira o do seu produto.
- Retrato da lei em **26/12/2026**. São [43 pontos em aberto](docs/pontos-em-aberto.md).

## Para desenvolver

C# e .NET 10, WPF, sem bibliotecas de terceiros no programa.

```powershell
git clone https://github.com/ixdarlan/simulador-reforma-tributaria
```

```powershell
dotnet run --project src/Simulador.App
```

```powershell
dotnet run --project src/Simulador.Cli -- simular exemplos/servico.json
```

| Documento | Responde |
|---|---|
| [Metodologia](docs/metodologia.md) | Que conta é feita |
| [Legislação](docs/legislacao.md) | Em que norma, e como ela foi lida |
| [Pontos em aberto](docs/pontos-em-aberto.md) | O que ainda não está definido |
| [Alíquotas](docs/gerado/aliquotas.md) | Todos os valores usados, com fonte |
| [Validação](docs/validacao.md) | Como as contas são provadas |
| [Importar o SPED](docs/sped.md) | O que é lido da ECD e das EFD, e o que não é guardado |
| [Acessibilidade](docs/acessibilidade.md) | O que funciona com teclado, zoom e leitor de tela |
| [Arquitetura](docs/arquitetura.md) | Como o código é dividido, e por quê |
| [Como contribuir](CONTRIBUTING.md) | Como propor uma correção |

## In English

A Windows app that computes the consumption taxes on a sale in Brazil, or on a company's whole month, and compares two sales, suppliers, contracts and tax regimes, today and at each step of the 2026–2033 tax reform, when five taxes (PIS, Cofins, most of IPI, ICMS, ISS) give way to a dual VAT (CBS and IBS) and an excise tax. Every figure shows its formula and its legal source, and estimates are visibly told apart from enacted rates. CBS, IBS and excise results are checked to the cent against the Brazilian tax authority's open-source calculator. Built with C#, .NET 10 and WPF, with no third-party libraries in the app.

## Licença

Código sob [MIT](LICENSE). Textos e imagens sob a [licença de conteúdo](LICENSE-CONTEUDO.md). Classificações, NCM e NBS vêm da calculadora oficial, também MIT: [avisos de terceiros](AVISOS-DE-TERCEIROS.md). Este projeto não tem vínculo com a Receita Federal nem com o Comitê Gestor do IBS.

Feito por [Darlan Alencar](https://github.com/ixdarlan).
