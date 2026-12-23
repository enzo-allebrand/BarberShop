namespace App.Domain.DTO;

// Linha do painel administrativo (solicitações pendentes e agenda do dia). Sem a foto do cliente: o painel
// busca cada foto uma vez (Usuarios/FotoPerfil/{id}) e reaproveita nas atualizações automáticas.
public class AgendamentoPainelDTO
{
    public int Id { get; set; }
    public DateTime DataAgendamento { get; set; }
    public TimeSpan HorarioAgendamento { get; set; }
    public int StatusAgendamento { get; set; }
    public string? Observacao { get; set; }
    public string ClienteNome { get; set; } = string.Empty;
    public string? ClienteTelefone { get; set; }
    public int? ClienteUsuarioId { get; set; }
    public bool ClienteTemFoto { get; set; }
    public string ServicoNome { get; set; } = string.Empty;
    public TimeSpan ServicoDuracao { get; set; }
    public decimal ServicoValor { get; set; }
    public int? FuncionarioId { get; set; }
    public string? FuncionarioNome { get; set; }
}
