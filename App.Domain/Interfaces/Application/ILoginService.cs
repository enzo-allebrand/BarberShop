using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

// Entrada no sistema (cliente e painel administrativo). O token é emitido pela controller
// (JwtIssuerOptions.Token) a partir do AuthData devolvido.
public interface ILoginService
{
    LoginResultadoDTO Logar(LoginUsuarioRequestDTO request, string? ip);
    LoginResultadoDTO LogarAdmin(LoginUsuarioRequestDTO request, string? ip);
}
