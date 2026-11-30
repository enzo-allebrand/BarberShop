using App.Api.Erros;
using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

[Route("[controller]")]
public class ParametrosController : BarberShopControllerBase
{
    private readonly IParametrosService _service;

    public ParametrosController(IParametrosService service)
    {
        _service = service;
    }

    [HttpGet("Obter")]
    [AllowAnonymous]
    public ActionResult<RetornoApi> Obter()
        => Ok(RetornoApi.Sucesso(_service.Obter()));

    [HttpPost("Salvar")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    [MensagemConflito("Conflito ao sincronizar datas de folga/feriado. Atualize e tente novamente.")]
    public ActionResult<RetornoApi> Salvar([FromBody] SalvarParametrosRequestDTO requestDto)
    {
        _service.Salvar(requestDto, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Parâmetros atualizados com sucesso."));
    }
}
