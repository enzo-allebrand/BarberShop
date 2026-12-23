namespace App.Domain.DTO;

public class FuncionarioResponseDTO
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string NumeroTelefone { get; set; } = string.Empty;
    public string? FotoPerfil { get; set; }
    public bool Ativo { get; set; }

    // Configuração e situação da agenda (formulário "Agenda" do painel).
    public int AgendaModo { get; set; }
    public int? AgendaDiaAbertura { get; set; }
    public TimeSpan? AgendaHoraAbertura { get; set; }
    public int? AgendaUltimoDia { get; set; }
    public int? AgendaDiasJanela { get; set; }
    public SituacaoAgendaDTO Agenda { get; set; } = new();
}
