namespace App.Domain.DTO;

// Resumo devolvido ao cliente depois de enviar a solicitação (tela de confirmação do /agendar).
public class AgendamentoSolicitadoDTO
{
    public int Id { get; set; }
    public string NomeCliente { get; set; } = string.Empty;
    public string? TelefoneCliente { get; set; }
    public string Servico { get; set; } = string.Empty;
    public TimeSpan Duracao { get; set; }
    public decimal Valor { get; set; }
    public string Profissional { get; set; } = string.Empty;
    public DateTime DataAgendamento { get; set; }
    public TimeSpan HorarioAgendamento { get; set; }
    public string? Observacao { get; set; }
    public int StatusAgendamento { get; set; }
}
