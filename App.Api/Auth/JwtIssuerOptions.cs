using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using App.Domain.DTO.Auth;
using App.Domain.Exceptions;
using Microsoft.IdentityModel.Tokens;

namespace App.Api.Auth;

// Emissão e leitura do JWT de sessão. Configurado no Startup (seção "Jwt" do appsettings /
// variáveis Jwt__Secret, Jwt__Issuer, Jwt__Audience, Jwt__ExpirationMinutes, Jwt__SessaoMaximaHoras).
//  - Sessão deslizante (como no Portal do Servidor): o token vale ValidFor e é renovado em toda resposta
//    autenticada (RenovarTokenFilter); o painel aberto com atualização automática não cai.
//  - Teto: claim "sessao_expira" = login + SessaoMaxima (12h). Nenhuma renovação passa dele.
//  - Claims: "sub" = AuthData.ToTokenSubject() ("{IdUsuario}.{Permissao}") e "Permissao" = nome do
//    TipoUsuario, usado pelas policies ([Authorize(Policy = nameof(TipoUsuario.Administrador))]).
//  - GetAuthData valida de verdade (assinatura, algoritmo, issuer, audience e validade) antes de confiar
//    em qualquer claim. Nunca use ReadToken para extrair claims: só decodifica e aceita token forjado.
public class JwtIssuerOptions
{
    public const string SecaoConfiguracao = "Jwt";
    public const string ClaimPermissao = "Permissao";
    public const string ClaimSessaoExpira = "sessao_expira";

    public string Issuer { get; set; } = "BarberShop.Api";
    public string Audience { get; set; } = "BarberShop.Web";
    public TimeSpan ValidFor { get; set; } = TimeSpan.FromHours(8);
    public TimeSpan SessaoMaxima { get; set; } = TimeSpan.FromHours(12);
    public TimeSpan ClockSkew { get; set; } = TimeSpan.FromMinutes(1);
    public SigningCredentials SigningCredentials { get; set; } = null!;

    public TokenValidationParameters ParametrosValidacao()
        => new()
        {
            ValidateIssuer = true,
            ValidIssuer = Issuer,
            ValidateAudience = true,
            ValidAudience = Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = SigningCredentials.Key,
            RequireExpirationTime = true,
            ValidateLifetime = true,
            ClockSkew = ClockSkew,
            // Só HMAC-SHA256: bloqueia "alg:none" e troca de algoritmo.
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
        };

    public string Token(AuthData auth)
    {
        var agora = DateTime.UtcNow;

        // Teto em segundos inteiros (mesma precisão do claim), fixado na primeira emissão (login).
        var teto = auth.SessaoExpiraEm.HasValue
            ? DateTime.SpecifyKind(auth.SessaoExpiraEm.Value, DateTimeKind.Utc)
            : DateTimeOffset.FromUnixTimeSeconds(new DateTimeOffset(agora.Add(SessaoMaxima)).ToUnixTimeSeconds()).UtcDateTime;

        if (teto <= agora)
        {
            throw new NaoAutenticadoException("Sessão expirada. Faça login novamente.");
        }

        var expira = agora.Add(ValidFor) < teto ? agora.Add(ValidFor) : teto;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, auth.ToTokenSubject()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Iat, new DateTimeOffset(agora).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
            new(ClaimPermissao, auth.Permissao.ToString()),
            new(ClaimSessaoExpira, new DateTimeOffset(teto).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)
        };

        var jwt = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            notBefore: agora,
            expires: expira,
            signingCredentials: SigningCredentials);

        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    // Lê o header Authorization ("Bearer ...") validando o token. Sem token válido: NaoAutenticadoException (401).
    public AuthData GetAuthData(string? authorizationHeader)
    {
        if (string.IsNullOrWhiteSpace(authorizationHeader))
        {
            throw new NaoAutenticadoException("Autenticação obrigatória. Faça login para continuar.");
        }

        var token = authorizationHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? authorizationHeader["Bearer ".Length..].Trim()
            : authorizationHeader.Trim();

        ClaimsPrincipal principal;
        try
        {
            var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
            principal = handler.ValidateToken(token, ParametrosValidacao(), out _);
        }
        catch (SecurityTokenExpiredException ex)
        {
            throw new NaoAutenticadoException("Sessão expirada. Faça login novamente.", ex);
        }
        catch (Exception ex)
        {
            throw new NaoAutenticadoException("Sessão inválida ou expirada.", ex);
        }

        return GetAuthData(principal);
    }

    // Principal já validado pelo middleware JwtBearer (MapInboundClaims = false).
    public static AuthData GetAuthData(ClaimsPrincipal principal)
    {
        var auth = AuthData.Parse(principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value);

        if (long.TryParse(principal.FindFirst(ClaimSessaoExpira)?.Value, out var sessaoExpira))
        {
            auth.SessaoExpiraEm = DateTimeOffset.FromUnixTimeSeconds(sessaoExpira).UtcDateTime;
        }

        return auth;
    }
}
