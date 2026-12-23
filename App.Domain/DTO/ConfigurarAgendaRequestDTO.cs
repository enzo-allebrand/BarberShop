namespace App.Domain.DTO;

// Abertura da agenda de um profissional (Funcionarios/ConfigurarAgenda e Funcionarios/SimularAgenda).
// Dias da semana como no .NET: 0 = domingo ... 6 = sábado.
public class ConfigurarAgendaRequestDTO
{
    public int FuncionarioId { get; set; }
    public int Modo { get; set; }
    public int? DiaAbertura { get; set; }
    public TimeSpan? HoraAbertura { get; set; }
    public int? UltimoDia { get; set; }
    public int? DiasJanela { get; set; }
}
