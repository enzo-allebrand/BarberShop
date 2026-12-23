using App.Domain.Enums;

namespace App.Domain.Entities;

public class Funcionarios
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public Usuarios Usuario { get; set; } = null!;
    public bool Ativo { get; set; }
    public DateTime DataCriacao { get; set; }

    // Abertura da agenda para os clientes (regras em AberturaAgenda). Os campos usados dependem do modo:
    // Semanal = DiaAbertura + HoraAbertura + UltimoDia; JanelaMovel = DiasJanela.
    public ModoAberturaAgendaEnum AgendaModo { get; set; }
    public DayOfWeek? AgendaDiaAbertura { get; set; }
    public TimeSpan? AgendaHoraAbertura { get; set; }
    public DayOfWeek? AgendaUltimoDia { get; set; }
    public int? AgendaDiasJanela { get; set; }
}
