# Como contribuir

Achou uma alíquota errada ou uma norma nova? Abra uma [issue](https://github.com/ixdarlan/simulador-reforma-tributaria/issues) com:

- o link do **texto oficial** (Planalto, Diário Oficial, Confaz, Receita, CGIBS, STF);
- o artigo;
- um exemplo: valor da venda e o resultado que você esperava.

Notícia e artigo de escritório ajudam a achar a norma, mas não viram alíquota oficial no programa.

## Mexer no código

Precisa do [.NET 10](https://dotnet.microsoft.com/download) e do Windows, por causa da janela.

```powershell
dotnet test
dotnet format
dotnet run --project src/Simulador.Cli -- verificar
dotnet run --project src/Simulador.Cli -- tudo --saida docs/gerado
```

- Fórmula nova vem com um caso resolvido à mão.
- Alíquota nova vem com norma, link, data de leitura e situação.
- `src/` não usa pacote de terceiros nem rede.
- `classificacao.json`, `ncm.json` e `nbs.json` são gerados pelo importador. Não edite à mão.

O caminho completo está em [arquitetura](docs/arquitetura.md).
