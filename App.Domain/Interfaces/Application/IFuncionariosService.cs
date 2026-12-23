using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IFuncionariosService
{
    IEnumerable<FuncionarioResponseDTO> Listar();
    IEnumerable<FuncionarioPublicoResponseDTO> ListarAtivos();
    void Cadastrar(CadastrarFuncionarioRequestDTO request, AuthData auth, string? ip);
    void AlterarStatus(int id, bool ativo, AuthData auth, string? ip);
    void ConfigurarAgenda(ConfigurarAgendaRequestDTO request, AuthData auth, string? ip);
    SituacaoAgendaDTO SimularAgenda(ConfigurarAgendaRequestDTO request);
}
