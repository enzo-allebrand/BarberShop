using App.Api.Auth;
using App.Api.Erros;
using App.Domain.DTO.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace App.Api.Controllers;

// Base das controllers. A action só lê o auth/IP, chama o service e monta a resposta (RetornoApi);
// regra de negócio fica no service. Exceção que sai da action é tratada pelo LogErroActionFilter
// (mesmo formato do TratarErro). Use TratarErro(e) só em catch que precisa seguir outro caminho.
[ApiController]
public abstract class BarberShopControllerBase : ControllerBase
{
    // Usuário do token validado. Sem token válido: NaoAutenticadoException (401).
    protected AuthData ObterAuth()
        => JwtOptions.GetAuthData(Request.Headers.Authorization.ToString());

    // Rota anônima que aceita usuário logado (ex.: solicitar agendamento): null quando não há token válido.
    protected AuthData? ObterAuthOpcional()
    {
        var header = Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(header))
        {
            return null;
        }

        try
        {
            return JwtOptions.GetAuthData(header);
        }
        catch (Exception)
        {
            return null;
        }
    }

    protected string? ObterIp()
        => HttpContext.Connection.RemoteIpAddress?.ToString();

    protected ObjectResult TratarErro(Exception e, string? mensagemConflito = null)
        => HttpContext.RequestServices.GetRequiredService<ErroApi>().Tratar(e, HttpContext, mensagemConflito);

    protected JwtIssuerOptions JwtOptions
        => HttpContext.RequestServices.GetRequiredService<IOptions<JwtIssuerOptions>>().Value;
}
