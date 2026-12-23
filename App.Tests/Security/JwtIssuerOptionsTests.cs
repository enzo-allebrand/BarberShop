using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using App.Api;
using App.Api.Auth;
using App.Domain.DTO.Auth;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Tests.Helpers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;
using Xunit;

namespace App.Tests.Security;

public class JwtIssuerOptionsTests
{
    private readonly JwtIssuerOptions _options = MockHelper.CriarJwtOptions();

    [Theory]
    [InlineData(42, TipoUsuario.Administrador)]
    [InlineData(7, TipoUsuario.Cliente)]
    public void Token_DeveFazerRoundTripViaGetAuthData(int idUsuario, TipoUsuario permissao)
    {
        var token = _options.Token(new AuthData(idUsuario, permissao));

        var auth = _options.GetAuthData("Bearer " + token);

        Assert.Equal(idUsuario, auth.IdUsuario);
        Assert.Equal(permissao, auth.Permissao);
    }

    [Fact]
    public void Token_RenovadoMantemOTetoDaSessaoFixadoNoLogin()
    {
        var login = _options.Token(new AuthData(5, TipoUsuario.Administrador));
        var auth = _options.GetAuthData(login);

        Assert.NotNull(auth.SessaoExpiraEm);
        Assert.InRange(auth.SessaoExpiraEm!.Value, DateTime.UtcNow.AddHours(11.9), DateTime.UtcNow.AddHours(12));

        var renovado = _options.GetAuthData(_options.Token(auth));
        Assert.Equal(auth.SessaoExpiraEm, renovado.SessaoExpiraEm);
    }

    [Fact]
    public void Token_PertoDoTetoExpiraNoTetoEDepoisDeleNaoRenova()
    {
        var teto = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds()).UtcDateTime;
        var auth = new AuthData(5, TipoUsuario.Administrador) { SessaoExpiraEm = teto };

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(_options.Token(auth));
        Assert.Equal(teto, jwt.ValidTo);

        auth.SessaoExpiraEm = DateTime.UtcNow.AddSeconds(-1);
        Assert.Throws<NaoAutenticadoException>(() => _options.Token(auth));
    }

    [Fact]
    public async Task RenovarTokenFilter_ColocaTokenNovoSoEmRespostaAutenticadaDeSucesso()
    {
        var principal = new JwtSecurityTokenHandler { MapInboundClaims = false }
            .ValidateToken(_options.Token(new AuthData(5, TipoUsuario.Administrador)), _options.ParametrosValidacao(), out _);
        var filtro = new RenovarTokenFilter(Microsoft.Extensions.Options.Options.Create(_options));

        async Task<App.Domain.DTO.RetornoApi> Executar(ClaimsPrincipal usuario, int? statusCode)
        {
            var retorno = App.Domain.DTO.RetornoApi.Sucesso();
            var http = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = usuario };
            var contexto = new Microsoft.AspNetCore.Mvc.Filters.ResultExecutingContext(
                new Microsoft.AspNetCore.Mvc.ActionContext(http, new Microsoft.AspNetCore.Routing.RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()),
                [],
                new Microsoft.AspNetCore.Mvc.ObjectResult(retorno) { StatusCode = statusCode },
                new object());
            await filtro.OnResultExecutionAsync(contexto, () => Task.FromResult<Microsoft.AspNetCore.Mvc.Filters.ResultExecutedContext>(null!));
            return retorno;
        }

        Assert.NotNull((await Executar(principal, null)).Token);
        Assert.Null((await Executar(principal, 400)).Token);
        Assert.Null((await Executar(new ClaimsPrincipal(new ClaimsIdentity()), null)).Token);
    }

    [Fact]
    public void GetAuthData_DeveAceitarPrefixoBearerEmQualquerCaixaETokenSemPrefixo()
    {
        var token = _options.Token(new AuthData(5, TipoUsuario.Cliente));

        Assert.Equal(5, _options.GetAuthData("bearer " + token).IdUsuario);
        Assert.Equal(5, _options.GetAuthData(token).IdUsuario);
    }

    [Theory]
    [InlineData(42, TipoUsuario.Administrador, "42.1", "Administrador")]
    [InlineData(7, TipoUsuario.Cliente, "7.2", "Cliente")]
    public void Token_DeveConterSubEPermissaoSemDadosPessoais(int idUsuario, TipoUsuario permissao, string subEsperado, string permissaoEsperada)
    {
        var token = _options.Token(new AuthData(idUsuario, permissao));

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.Equal(SecurityAlgorithms.HmacSha256, jwt.Header.Alg);
        Assert.Equal(subEsperado, jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal(permissaoEsperada, jwt.Claims.Single(c => c.Type == JwtIssuerOptions.ClaimPermissao).Value);
        Assert.Equal("BarberShop.Api", jwt.Issuer);
        Assert.Contains("BarberShop.Web", jwt.Audiences);
        Assert.DoesNotContain(jwt.Claims, c => c.Type is ClaimTypes.Name or "name" or "unique_name");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Bearer ")]
    [InlineData("Bearer nao-e-um-jwt")]
    public void GetAuthData_HeaderAusenteOuInvalidoDeveLancarNaoAutenticado(string? header)
    {
        Assert.Throws<NaoAutenticadoException>(() => _options.GetAuthData(header));
    }

    [Fact]
    public void GetAuthData_DeveRejeitarTokenAssinadoComOutraChave()
    {
        var outraChave = MockHelper.CriarJwtOptions("OutraChaveSecretaComMaisDeTrintaEDoisBytes_Atacante!");
        var tokenForjado = outraChave.Token(new AuthData(1, TipoUsuario.Administrador));

        Assert.Throws<NaoAutenticadoException>(() => _options.GetAuthData("Bearer " + tokenForjado));
    }

    [Fact]
    public void GetAuthData_DeveRejeitarTokenComAlgNone()
    {
        var tokenValido = _options.Token(new AuthData(7, TipoUsuario.Cliente));
        var payload = tokenValido.Split('.')[1];
        var headerNone = Base64UrlEncoder.Encode("{\"alg\":\"none\",\"typ\":\"JWT\"}");

        // Payload idêntico ao legítimo, sem assinatura
        var tokenSemAssinatura = $"{headerNone}.{payload}.";

        Assert.Throws<NaoAutenticadoException>(() => _options.GetAuthData("Bearer " + tokenSemAssinatura));
    }

    [Fact]
    public void GetAuthData_DeveRejeitarTokenAdulteradoMantendoAssinaturaOriginal()
    {
        var tokenValido = _options.Token(new AuthData(7, TipoUsuario.Cliente));
        var partes = tokenValido.Split('.');

        // Escalada de privilégio: troca "7.2" (cliente) por "1.1" (administrador) no payload
        var payload = Base64UrlEncoder.Decode(partes[1])
            .Replace("\"7.2\"", "\"1.1\"")
            .Replace("\"Cliente\"", "\"Administrador\"");
        Assert.Contains("\"1.1\"", payload);

        var tokenAdulterado = $"{partes[0]}.{Base64UrlEncoder.Encode(payload)}.{partes[2]}";

        Assert.Throws<NaoAutenticadoException>(() => _options.GetAuthData("Bearer " + tokenAdulterado));
    }

    [Fact]
    public void GetAuthData_DeveRejeitarTokenExpirado()
    {
        var agora = DateTime.UtcNow;
        var tokenExpirado = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: [new Claim(JwtRegisteredClaimNames.Sub, "7.2"), new Claim(JwtIssuerOptions.ClaimPermissao, "Cliente")],
            notBefore: agora.AddHours(-2),
            expires: agora.AddMinutes(-5), // além do ClockSkew de 1 minuto
            signingCredentials: _options.SigningCredentials));

        var ex = Assert.Throws<NaoAutenticadoException>(() => _options.GetAuthData("Bearer " + tokenExpirado));

        Assert.Contains("expirada", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GetAuthData_DeveRejeitarIssuerOuAudienceDiferentes()
    {
        var outroIssuer = MockHelper.CriarJwtOptions();
        outroIssuer.Issuer = "OutroSistema";
        var outraAudience = MockHelper.CriarJwtOptions();
        outraAudience.Audience = "OutroFront";

        Assert.Throws<NaoAutenticadoException>(() => _options.GetAuthData(outroIssuer.Token(new AuthData(1, TipoUsuario.Administrador))));
        Assert.Throws<NaoAutenticadoException>(() => _options.GetAuthData(outraAudience.Token(new AuthData(1, TipoUsuario.Administrador))));
    }

    [Fact]
    public void GetAuthData_TokenAssinadoComSubMalformadoDeveLancarNaoAutenticado()
    {
        var agora = DateTime.UtcNow;
        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: [new Claim(JwtRegisteredClaimNames.Sub, "42.9")],
            notBefore: agora,
            expires: agora.AddHours(1),
            signingCredentials: _options.SigningCredentials));

        Assert.Throws<NaoAutenticadoException>(() => _options.GetAuthData("Bearer " + token));
    }

    /* =====================================================================
     * CONFIGURAÇÃO DA CHAVE NO STARTUP
     * ===================================================================== */

    [Theory]
    [InlineData("curta-demais")]                                        // menor que 32 bytes
    [InlineData("SUBSTITUA_por_uma_chave_real_com_mais_de_32_bytes")]  // placeholder em produção
    public void Startup_DeveRejeitarChaveFracaOuPlaceholderEmProducao(string secret)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=teste",
                ["Jwt:Secret"] = secret
            })
            .Build();
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Production");

        var startup = new Startup(configuration, env);

        Assert.Throws<InvalidOperationException>(() => startup.ConfigureServices(new ServiceCollection()));
    }
}
