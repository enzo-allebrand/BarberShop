using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IHorariosFixosService
{
    IEnumerable<HorarioFixoResponseDTO> ListarPorUsuario(AuthData auth);
    void Incluir(IncluirHorarioFixoRequestDTO request, AuthData auth, string? ip);
    void Excluir(int id, AuthData auth, string? ip);
}
