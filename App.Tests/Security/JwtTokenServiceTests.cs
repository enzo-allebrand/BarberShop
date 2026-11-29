using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using App.Api.Services;
using App.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace App.Tests.Security;

public class JwtTokenServiceTests
{
    private const string ChaveValida = "ChaveSecretaDeTesteComMaisDeTrintaEDoisBytes_2026!";

    [Fact]
    public void Construtor_DeveRejeitarChaveFracaMenorQue32Bytes()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Secret"] = "curta-demais" })
            .Build();

        Assert.Throws<InvalidOperationException>(() => new JwtTokenService(config));
    }

    [Theory]
    [InlineData(true, "Admin")]
    [InlineData(false, "Cliente")]
    public void GerarToken_DeveEmitirJwtValidoAssinadoComClaimsCorretas(bool isAdmin, string roleEsperada)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = ChaveValida,
                ["Jwt:Issuer"] = "BarberShop.Api",
                ["Jwt:Audience"] = "BarberShop.Web",
                ["Jwt:ExpirationMinutes"] = "60"
            })
            .Build();

        var tokenService = new JwtTokenService(config);
        var jwt = tokenService.GerarToken(new Usuarios { Id = 42, Nome = "Enzo", IsAdmin = isAdmin });

        var handler = new JwtSecurityTokenHandler();
        var principal = handler.ValidateToken(jwt, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = "BarberShop.Api",
            ValidAudience = "BarberShop.Web",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(ChaveValida))
        }, out _);

        Assert.Equal("42", principal.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.Equal("Enzo", principal.FindFirstValue(ClaimTypes.Name));
        Assert.True(principal.IsInRole(roleEsperada));
    }
}
