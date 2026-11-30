namespace App.Domain.Enums;

// Perfil do usuário no token (claim "Permissao" = nome do enum). Cada valor vira uma policy de
// autorização com o mesmo nome no Startup: [Authorize(Policy = nameof(TipoUsuario.Administrador))].
public enum TipoUsuario
{
    Administrador = 1,
    Cliente = 2
}
