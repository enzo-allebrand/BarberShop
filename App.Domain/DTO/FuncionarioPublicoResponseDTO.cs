namespace App.Domain.DTO;

public class FuncionarioPublicoResponseDTO
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? FotoPerfil { get; set; }

    // Até quando o cliente pode agendar com este profissional (calendário do /agendar).
    public SituacaoAgendaDTO Agenda { get; set; } = new();
}
