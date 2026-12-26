namespace Simulador.Sped;

/// <summary>O arquivo não serve. A mensagem já é a que a pessoa lê: o que houve, e o que fazer.</summary>
public sealed class ErroDoSped(string mensagem) : Exception(mensagem)
{
    public const string Cortado = "O arquivo termina antes da hora: falta a linha 9999. Gere ou baixe de novo.";
    public const string NaoEhSped = "Não é um arquivo do SPED. Ele deveria começar com |0000|. Procure o .txt que o seu sistema contábil gerou.";
}
