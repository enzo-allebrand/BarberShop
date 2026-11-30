namespace App.Domain.Entities;

// Erro real (não RegraNegocio) registrado pelo ErroApi. O Codigo é devolvido ao usuário para
// informar ao suporte. Sem FK: o log não depende do cadastro do usuário.
public class LogErro
{
    public int Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public DateTime DataHora { get; set; }
    public int? UsuarioId { get; set; }
    public string? Ip { get; set; }
    public string? Metodo { get; set; }
    public string? Rota { get; set; }
    public string TipoExcecao { get; set; } = string.Empty;
    public string Mensagem { get; set; } = string.Empty;
    public string? StackTrace { get; set; }
    public string? Parametros { get; set; }
}
