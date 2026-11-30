namespace App.Domain.Exceptions;

// Credenciais inválidas, usuário inativo ou sessão que não existe mais. A API responde HTTP 401
// (status "error") e o front limpa a sessão local. Não vai para o log de erros.
public class NaoAutenticadoException : Exception
{
    public NaoAutenticadoException(string message) : base(message)
    {
    }

    public NaoAutenticadoException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
