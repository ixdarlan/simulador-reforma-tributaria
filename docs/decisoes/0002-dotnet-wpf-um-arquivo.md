# 2. .NET 10 e WPF em um arquivo

**Contexto.** O programa precisa ser um EXE que abre com dois cliques, sem instalar nada.

**Opções.** WPF, WinUI 3, Avalonia ou uma página dentro de um Electron.

**Escolha.** WPF com o .NET embutido, em um arquivo só, com compressão. Medido no projeto vazio: 131,5 MB sem compressão e 61,8 MB com.

**Consequência.** Só roda em Windows 10 e 11 de 64 bits. O arquivo é grande, porque o WPF não aceita corte de código. O tempo de abertura sai no log de cada [verificação](../../.github/workflows/ci.yml).
