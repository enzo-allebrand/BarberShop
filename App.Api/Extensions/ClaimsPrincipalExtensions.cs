using System.Security.Claims;

namespace App.Api.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static int ObterUsuarioId(this ClaimsPrincipal user)
    {
        var claimValue = user.FindFirstValue(ClaimTypes.NameIdentifier)
                         ?? user.FindFirstValue("sub");

        if (!int.TryParse(claimValue, out var usuarioId) || usuarioId <= 0)
        {
            throw new UnauthorizedAccessException("Sessão inválida ou expirada.");
        }

        return usuarioId;
    }

    public static bool EhAdmin(this ClaimsPrincipal user)
        => user.IsInRole("Admin");
}
