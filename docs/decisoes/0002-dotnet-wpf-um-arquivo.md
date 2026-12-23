# 2. .NET 10 e WPF em um arquivo

**Contexto.** O programa precisa ser um EXE que abre com dois cliques, sem instalar nada.

**Opções.** WPF, WinUI 3, Avalonia ou uma página dentro de um Electron.

**Escolha.** WPF com o .NET embutido, em um arquivo só, com compressão. Medido no projeto vazio: 131,5 MB sem compressão e 61,8 MB com.

**Consequência.** Só roda em Windows 10 e 11 de 64 bits. O arquivo é grande, porque o WPF não aceita corte de código. A versão pronta tem 62,2 MB e abriu em 1,7 s na primeira vez e 1,4 s na segunda, em uma máquina do GitHub (23/12/2026). Cada [verificação](../../.github/workflows/ci.yml) mede de novo.
