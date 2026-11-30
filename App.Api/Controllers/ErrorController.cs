using App.Api.Erros;
using App.Domain.DTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

// Acionado pelo UseExceptionHandler("/error") para exceções fora das actions (middleware, eventos do
// JwtBearer...). Registra no LogErro e devolve RetornoApi genérico com o código, sem stack trace.
[ApiController]
[AllowAnonymous]
[Route("error")]
[ApiExplorerSettings(IgnoreApi = true)]
public class ErrorController : ControllerBase
{
    private readonly IWebHostEnvironment _env;
    private readonly ErroApi _erroApi;

    public ErrorController(IWebHostEnvironment env, ErroApi erroApi)
    {
        _env = env;
        _erroApi = erroApi;
    }

    [HttpGet]
    [HttpPost]
    [HttpPut]
    [HttpDelete]
    public IActionResult Handle()
    {
        var feature = HttpContext.Features.Get<IExceptionHandlerPathFeature>();

        if (feature?.Error is BadHttpRequestException)
        {
            return BadRequest(RetornoApi.Aviso(ErroApi.MensagemRequisicaoInvalida));
        }

        var codigo = feature?.Error is not null ? _erroApi.RegistrarMiddleware(feature.Error, HttpContext, feature.Path) : null;

        var retorno = RetornoApi.Erro(_env.IsDevelopment() && feature?.Error is not null
            ? feature.Error.Message
            : ErroApi.MensagemGenerica);
        retorno.CodigoErro = codigo;

        return StatusCode(StatusCodes.Status500InternalServerError, retorno);
    }
}
