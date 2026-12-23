using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IAgendamentosService
{
    PainelAgendamentosDTO ObterPainel(DateTime data);
    IEnumerable<AgendamentoDashboardDiaDTO> ObterDashboardUltimos7Dias(int? funcionarioId);
    // Sem administrador logado, respeita a abertura da agenda do profissional (dias fora dela = lista vazia).
    IEnumerable<string> ListarHorariosDisponiveis(DateTime data, int servicoId, int funcionarioId, AuthData? auth);
    AgendamentoSolicitadoDTO Incluir(CriarAgendamentoRequest request, AuthData? auth, string? ip);
    void IncluirManual(CriarAgendamentoManualRequestDTO requestDto, AuthData auth, string? ip);
    string AprovarSolicitacao(int id, AuthData auth, string? ip);
    void Cancelar(int id, AuthData auth, string? ip);

    // Rotina semanal (AgendadorFixoWorker): cria os agendamentos da próxima semana a partir dos
    // horários fixos. Devolve quantos agendamentos foram criados.
    int GerarAgendamentosFixosDaProximaSemana();
}
