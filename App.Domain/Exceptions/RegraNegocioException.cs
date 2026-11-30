namespace App.Domain.Exceptions;

// Situação esperada com mensagem escrita para o usuário (entrada inválida, registro não encontrado,
// estado que não permite a operação...). Não vai para o log de erros e a mensagem chega ao front sem
// alteração, como aviso (HTTP 400, status "aviso"). Qualquer outra exceção é tratada como erro real.
public class RegraNegocioException : Exception
{
    public RegraNegocioException(string message) : base(message)
    {
    }

    public RegraNegocioException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
