namespace App.Domain.DTO;

// Situação da agenda de um profissional agora: o que o cliente pode agendar e quando abre a próxima leva.
public class SituacaoAgendaDTO
{
    public string Descricao { get; set; } = string.Empty;

    // Último dia que o cliente consegue agendar; null = sem limite.
    public DateTime? AbertaAte { get; set; }

    // Só no modo semanal: quando os próximos dias serão liberados.
    public DateTime? ProximaAbertura { get; set; }
}
