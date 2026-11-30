namespace App.Common;

// Propriedade ou parâmetro de action com dado sensível que não pode ir para os logs
// (LogErro.Parametros e LogOperacoes.Antes/Depois). Senha, token e afins já são mascarados pelo nome.
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public class NaoLogarAttribute : Attribute
{
}
