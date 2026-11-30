using System.Linq.Expressions;
using System.Net;
using System.Reflection;
using System.Text;
using App.Api.Auth;
using App.Application.Services;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Interfaces.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

namespace App.Tests.Helpers;

public static class MockHelper
{
    public const string ChaveJwtTeste = "ChaveSecretaDeTesteComMaisDeTrintaEDoisBytes_2026!";
    public const string IpTeste = "10.0.0.1";

    // IUnitOfWork que executa de verdade os delegates passados para ExecuteInTransaction.
    // Com NSubstitute o overload genérico precisa ser configurado para cada T usado pelos services.
    public static IUnitOfWork CriarUnitOfWorkMock()
    {
        var uow = Substitute.For<IUnitOfWork>();

        uow.When(x => x.ExecuteInTransaction(Arg.Any<Action>()))
            .Do(c => c.Arg<Action>()());

        ConfigurarTransacao<Agendamentos>(uow);
        ConfigurarTransacao<Funcionarios>(uow);

        // Enum privado do AgendamentosService usado na rotina de horários fixos.
        var resultadoFixo = typeof(AgendamentosService).GetNestedType("ResultadoAgendamentoFixo", BindingFlags.NonPublic);
        if (resultadoFixo is not null)
        {
            ConfigurarTransacao(uow, resultadoFixo);
        }

        return uow;
    }

    public static void ConfigurarTransacao<T>(IUnitOfWork uow)
        => uow.ExecuteInTransaction(Arg.Any<Func<T>>()).Returns(c => c.Arg<Func<T>>()());

    public static void ConfigurarTransacao(IUnitOfWork uow, Type tipo)
        => typeof(MockHelper)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(ConfigurarTransacao) && m.IsGenericMethodDefinition)
            .MakeGenericMethod(tipo)
            .Invoke(null, [uow]);

    public static void ConfigurarQuery<T>(IRepositoryBase<T> repo, List<T> dados) where T : class
        => repo.Query(Arg.Any<Expression<Func<T, bool>>>())
            .Returns(c => dados.AsQueryable().Where(c.Arg<Expression<Func<T, bool>>>()));

    public static JwtIssuerOptions CriarJwtOptions(string chave = ChaveJwtTeste)
        => new()
        {
            Issuer = "BarberShop.Api",
            Audience = "BarberShop.Web",
            ValidFor = TimeSpan.FromHours(1),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(chave)),
                SecurityAlgorithms.HmacSha256)
        };

    // HttpContext com IOptions<JwtIssuerOptions> registrado (lido pelo BarberShopControllerBase.ObterAuth)
    // e, se informado, o header Authorization com um JWT válido para o AuthData.
    public static ControllerContext CriarControllerContext(AuthData? auth = null, JwtIssuerOptions? jwtOptions = null, string? authorizationHeader = null)
    {
        jwtOptions ??= CriarJwtOptions();

        var services = new ServiceCollection();
        services.AddSingleton<IOptions<JwtIssuerOptions>>(Options.Create(jwtOptions));

        var httpContext = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        httpContext.Connection.RemoteIpAddress = IPAddress.Parse(IpTeste);

        if (authorizationHeader is not null)
        {
            httpContext.Request.Headers.Authorization = authorizationHeader;
        }
        else if (auth is not null)
        {
            httpContext.Request.Headers.Authorization = "Bearer " + jwtOptions.Token(auth);
        }

        return new ControllerContext { HttpContext = httpContext };
    }

    public static byte[] CriarBytesJpegValidos()
        => [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x02, 0x03];

    public static byte[] CriarBytesPngValidos()
        => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];

    public static byte[] CriarBytesWebpValidos()
        => [0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50, 0x56, 0x50];
}
