namespace App.Domain.DTO;

public class PainelAgendamentosDTO
{
    // Todas as solicitações aguardando aprovação, da mais próxima para a mais distante.
    public List<AgendamentoPainelDTO> Pendentes { get; set; } = [];

    // Agendamentos aprovados ou cancelados do dia escolhido no filtro, por horário.
    public List<AgendamentoPainelDTO> AgendaDoDia { get; set; } = [];
}
