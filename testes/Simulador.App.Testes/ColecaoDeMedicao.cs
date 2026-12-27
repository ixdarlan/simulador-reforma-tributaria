namespace Simulador.App.Testes;

/// <summary>Os testes de tempo na janela rodam sozinhos: nenhum outro teste disputa a CPU com eles.</summary>
[CollectionDefinition("Medicao", DisableParallelization = true)]
public sealed class ColecaoDeMedicao { }
