using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

[Route("[controller]")]
public class ServicosController : BarberShopControllerBase
{
    private readonly IServicosService _service;

    public ServicosController(IServicosService service)
    {
        _service = service;
    }

    [HttpGet("ListarAtivos")]
    [AllowAnonymous]
    public ActionResult<RetornoApi> ListarAtivos()
        => Ok(RetornoApi.Sucesso(_service.ListarAtivos()));

    [HttpGet("ListarTodos")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    public ActionResult<RetornoApi> ListarTodos()
        => Ok(RetornoApi.Sucesso(_service.ListarTodos()));

    [HttpPost("Incluir")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    public ActionResult<RetornoApi> Incluir([FromBody] CriarServicoRequestDTO request)
    {
        _service.Incluir(request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Serviço cadastrado com sucesso."));
    }

    [HttpPost("AlterarStatus")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    public ActionResult<RetornoApi> AlterarStatus([FromQuery] int id, [FromQuery] bool ativo)
    {
        _service.AlterarStatus(id, ativo, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Status do serviço atualizado."));
    }
}
