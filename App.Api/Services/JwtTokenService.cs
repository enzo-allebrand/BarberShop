using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using App.Domain.Entities;
using App.Domain.Interfaces.Application;
using Microsoft.IdentityModel.Tokens;

namespace App.Api.Services;

public class JwtTokenService : ITokenService
{
    private readonly string _secret;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly int _expirationMinutes;

    public JwtTokenService(IConfiguration configuration)
    {
        _secret = configuration["Jwt:Secret"]
                  ?? throw new InvalidOperationException("Configuração 'Jwt:Secret' não definida.");

        if (Encoding.UTF8.GetByteCount(_secret) < 32)
        {
            throw new InvalidOperationException("A chave 'Jwt:Secret' deve possuir pelo menos 32 bytes.");
        }

        _issuer = configuration["Jwt:Issuer"] ?? "BarberShop.Api";
        _audience = configuration["Jwt:Audience"] ?? "BarberShop.Web";
        _expirationMinutes = int.TryParse(configuration["Jwt:ExpirationMinutes"], out var minutos) && minutos > 0
            ? minutos
            : 480;
    }

    public string GerarToken(Usuarios usuario)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
            new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new(ClaimTypes.Name, usuario.Nome),
            new(ClaimTypes.Role, usuario.IsAdmin ? "Admin" : "Cliente"),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(_expirationMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
