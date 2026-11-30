namespace App.Domain.DTO.Auth;

// Resultado do LoginService: a controller emite o token a partir do Auth e devolve o Usuario.
public class LoginResultadoDTO
{
    public AuthData Auth { get; set; } = null!;
    public UsuarioAutenticadoResponseDTO Usuario { get; set; } = null!;
}
