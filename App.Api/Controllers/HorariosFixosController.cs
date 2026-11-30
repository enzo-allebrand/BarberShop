using App.Domain.DTO;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

// Horários fixos do próprio usuário: o id do usuário vem sempre do token (anti-IDOR).
[Route("[controller]")]
[Authorize]
public class HorariosFixosController : BarberShopControllerBase
{
    private readonly IHorariosFixosService _service;

    public HorariosFixosController(IHorariosFixosService service)
    {
        _service = service;
    }

    [HttpGet("ListarPorUsuario")]
    public ActionResult<RetornoApi> ListarPorUsuario()
        => Ok(RetornoApi.Sucesso(_service.ListarPorUsuario(ObterAuth())));

    [HttpPost("Incluir")]
    public ActionResult<RetornoApi> Incluir([FromBody] IncluirHorarioFixoRequestDTO request)
    {
        _service.Incluir(request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Horário fixo incluído com sucesso."));
    }

    [HttpDelete("Excluir")]
    public ActionResult<RetornoApi> Excluir([FromQuery] int id)
    {
        _service.Excluir(id, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Horário fixo removido com sucesso."));
    }
}
