using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IServicosService
{
    List<ServicoResponseDTO> ListarAtivos();
    List<ServicoResponseDTO> ListarTodos();
    void Incluir(CriarServicoRequestDTO request, AuthData auth, string? ip);
    void AlterarStatus(int id, bool ativo, AuthData auth, string? ip);
}
