using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IParametrosService
{
    ParametrosResponseDTO Obter();
    void Salvar(SalvarParametrosRequestDTO requestDto, AuthData auth, string? ip);
}
