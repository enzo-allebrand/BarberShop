using App.Domain.DTO;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace App.Api.Controllers;

// Entrada no sistema: o LoginService valida as credenciais e a controller emite o JWT.
[Route("[controller]")]
[AllowAnonymous]
[EnableRateLimiting(Startup.PoliticaLogin)]
public class LoginController : BarberShopControllerBase
{
    private readonly ILoginService _service;

    public LoginController(ILoginService service)
    {
        _service = service;
    }

    [HttpPost("Logar")]
    public ActionResult<RetornoApi> Logar([FromBody] LoginUsuarioRequestDTO request)
    {
        var login = _service.Logar(request, ObterIp());
        return Ok(RetornoApi.Sucesso(login.Usuario, "Login realizado com sucesso.", JwtOptions.Token(login.Auth)));
    }

    [HttpPost("LogarAdmin")]
    public ActionResult<RetornoApi> LogarAdmin([FromBody] LoginUsuarioRequestDTO request)
    {
        var login = _service.LogarAdmin(request, ObterIp());
        return Ok(RetornoApi.Sucesso(login.Usuario, "Acesso administrativo validado.", JwtOptions.Token(login.Auth)));
    }
}
