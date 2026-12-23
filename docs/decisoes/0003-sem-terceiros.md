# 3. Nenhuma biblioteca de terceiros

**Contexto.** Gráfico, PDF e leitura de JSON costumam vir de pacotes.

**Opções.** Usar pacotes ou escrever o necessário.

**Escolha.** Nada de terceiros em `src/`. O gráfico são retângulos, e o PDF tem três páginas de texto e traços. Testes e ferramentas podem usar pacotes, com versão travada.

**Consequência.** Menos coisa para atualizar, licenciar e auditar. Em troca, o PDF é simples.
