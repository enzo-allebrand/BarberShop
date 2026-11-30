namespace App.Domain.Exceptions;

// Usuário autenticado sem permissão para a funcionalidade (ex.: cliente tentando entrar no painel
// administrativo). A API responde HTTP 403 com status "acesso_negado". Não vai para o log de erros.
public class AcessoNegadoException : Exception
{
    public AcessoNegadoException(string message) : base(message)
    {
    }
}
