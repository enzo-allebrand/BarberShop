namespace App.Domain.Enums;

// Como a agenda de um profissional fica aberta para os clientes (AberturaAgenda calcula o último dia liberado).
public enum ModoAberturaAgendaEnum
{
    // Sem limite de data (comportamento original).
    SempreAberta = 0,

    // Abre em um dia/hora fixos da semana (ex.: domingo 08:00) liberando até um dia da semana (ex.: sábado).
    Semanal = 1,

    // Sempre os próximos N dias a partir de hoje.
    JanelaMovel = 2
}
