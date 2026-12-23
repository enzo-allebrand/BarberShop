using System.Globalization;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;

namespace App.Application.Services;

// Abertura da agenda de um profissional: até que dia o cliente pode agendar, conforme o modo configurado
// pelo administrador. O administrador agenda fora desse limite (agendamento manual e horários fixos).
//  - SempreAberta: sem limite.
//  - Semanal: a cada semana, no DiaAbertura às HoraAbertura, libera até o próximo UltimoDia
//    (ex.: domingo 08:00 libera até sábado). Antes da abertura vale o limite da semana anterior.
//  - JanelaMovel: hoje + DiasJanela.
public static class AberturaAgenda
{
    public const int DiasJanelaMaximo = 180;

    private static readonly CultureInfo PtBr = new("pt-BR");

    public record Configuracao(
        ModoAberturaAgendaEnum Modo,
        DayOfWeek? DiaAbertura,
        TimeSpan? HoraAbertura,
        DayOfWeek? UltimoDia,
        int? DiasJanela);

    public static Configuracao De(Funcionarios funcionario)
        => new(funcionario.AgendaModo, funcionario.AgendaDiaAbertura, funcionario.AgendaHoraAbertura,
            funcionario.AgendaUltimoDia, funcionario.AgendaDiasJanela);

    // Valida a requisição do painel e devolve a configuração normalizada (campos fora do modo ficam nulos).
    public static Configuracao Validar(ConfigurarAgendaRequestDTO request)
    {
        if (!Enum.IsDefined(typeof(ModoAberturaAgendaEnum), request.Modo))
        {
            throw new RegraNegocioException("Escolha como a agenda deve abrir.");
        }

        var modo = (ModoAberturaAgendaEnum)request.Modo;
        switch (modo)
        {
            case ModoAberturaAgendaEnum.Semanal:
                if (!DiaValido(request.DiaAbertura) || !DiaValido(request.UltimoDia))
                {
                    throw new RegraNegocioException("Informe o dia da abertura e o último dia liberado.");
                }

                if (request.HoraAbertura is not { } hora || hora < TimeSpan.Zero || hora >= TimeSpan.FromDays(1))
                {
                    throw new RegraNegocioException("Informe a hora da abertura.");
                }

                return new Configuracao(modo, (DayOfWeek)request.DiaAbertura!.Value,
                    new TimeSpan(hora.Hours, hora.Minutes, 0), (DayOfWeek)request.UltimoDia!.Value, null);

            case ModoAberturaAgendaEnum.JanelaMovel:
                if (request.DiasJanela is not (>= 1 and <= DiasJanelaMaximo))
                {
                    throw new RegraNegocioException($"Informe quantos dias à frente ficam abertos (de 1 a {DiasJanelaMaximo}).");
                }

                return new Configuracao(modo, null, null, null, request.DiasJanela);

            default:
                return new Configuracao(ModoAberturaAgendaEnum.SempreAberta, null, null, null, null);
        }
    }

    // Último dia que o cliente pode agendar; null = sem limite.
    public static DateTime? UltimoDiaLiberado(Configuracao configuracao, DateTime agora)
        => configuracao.Modo switch
        {
            ModoAberturaAgendaEnum.Semanal => UltimaAbertura(configuracao, agora).Date.AddDays(DiasAteUltimoDia(configuracao)),
            ModoAberturaAgendaEnum.JanelaMovel => DateTime.SpecifyKind(agora.Date.AddDays(configuracao.DiasJanela ?? 0), DateTimeKind.Unspecified),
            _ => null
        };

    // Só no modo semanal: quando a próxima leva de dias será liberada.
    public static DateTime? ProximaAbertura(Configuracao configuracao, DateTime agora)
        => configuracao.Modo == ModoAberturaAgendaEnum.Semanal
            ? UltimaAbertura(configuracao, agora).AddDays(7)
            : null;

    public static SituacaoAgendaDTO Situacao(Configuracao configuracao, DateTime agora)
        => new()
        {
            // Sem fuso na resposta, como as demais datas da API (horário de Brasília do container).
            Descricao = Descrever(configuracao),
            AbertaAte = UltimoDiaLiberado(configuracao, agora),
            ProximaAbertura = ProximaAbertura(configuracao, agora)
        };

    public static string Descrever(Configuracao configuracao)
        => configuracao.Modo switch
        {
            ModoAberturaAgendaEnum.Semanal =>
                $"Abre {NomeDia(configuracao.DiaAbertura)} às {configuracao.HoraAbertura:hh\\:mm}, liberando até {NomeDia(configuracao.UltimoDia)}",
            ModoAberturaAgendaEnum.JanelaMovel => configuracao.DiasJanela == 1
                ? "Sempre aberta para amanhã"
                : $"Sempre aberta para os próximos {configuracao.DiasJanela} dias",
            _ => "Sempre aberta"
        };

    // Recusa do agendamento do cliente fora da agenda aberta, com a próxima abertura quando houver.
    public static string MensagemForaDaAgenda(string profissional, Configuracao configuracao, DateTime agora)
    {
        var limite = UltimoDiaLiberado(configuracao, agora);
        var proxima = ProximaAbertura(configuracao, agora);

        var mensagem = limite is { } ate && ate >= agora.Date
            ? $"A agenda de {profissional} está aberta até {ate.ToString("dddd, dd/MM", PtBr)}."
            : $"A agenda de {profissional} ainda não foi aberta.";

        return proxima is { } abertura
            ? $"{mensagem} Os próximos horários abrem {abertura.ToString("dddd, dd/MM 'às' HH:mm", PtBr)}."
            : mensagem;
    }

    private static DateTime UltimaAbertura(Configuracao configuracao, DateTime agora)
    {
        agora = DateTime.SpecifyKind(agora, DateTimeKind.Unspecified);
        var diaAbertura = configuracao.DiaAbertura ?? DayOfWeek.Sunday;
        var diasDesde = ((int)agora.DayOfWeek - (int)diaAbertura + 7) % 7;
        var abertura = agora.Date.AddDays(-diasDesde) + (configuracao.HoraAbertura ?? TimeSpan.Zero);

        return abertura > agora ? abertura.AddDays(-7) : abertura;
    }

    // Domingo -> sábado = 6 dias; mesmo dia da abertura = a semana inteira (7).
    private static int DiasAteUltimoDia(Configuracao configuracao)
    {
        var dias = ((int)(configuracao.UltimoDia ?? DayOfWeek.Saturday) - (int)(configuracao.DiaAbertura ?? DayOfWeek.Sunday) + 7) % 7;
        return dias == 0 ? 7 : dias;
    }

    private static bool DiaValido(int? dia)
        => dia is >= 0 and <= 6;

    private static string NomeDia(DayOfWeek? dia)
        => dia is null ? "-" : PtBr.DateTimeFormat.GetDayName(dia.Value);
}
