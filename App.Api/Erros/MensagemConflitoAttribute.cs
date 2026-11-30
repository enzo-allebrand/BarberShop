namespace App.Api.Erros;

// Mensagem de aviso (HTTP 409) da action quando o banco recusa por índice único (corrida entre duas
// requisições que passaram pela validação do service). Lida pelo LogErroActionFilter/ErroApi.
[AttributeUsage(AttributeTargets.Method)]
public class MensagemConflitoAttribute : Attribute
{
    public string Mensagem { get; }

    public MensagemConflitoAttribute(string mensagem)
    {
        Mensagem = mensagem;
    }
}
