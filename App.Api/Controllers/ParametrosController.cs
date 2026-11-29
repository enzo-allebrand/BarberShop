using App.Domain.DTO;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace App.Api.Controllers;

[ApiController]
[Route("Parametros")]
public class ParametrosController : ControllerBase
{
    private readonly IParametrosService _parametrosService;
    private readonly ILogger<ParametrosController> _logger;

    public ParametrosController(IParametrosService parametrosService, ILogger<ParametrosController> logger)
    {
        _parametrosService = parametrosService;
        _logger = logger;
    }

    [AllowAnonymous]
    [HttpGet("Obter")]
    public ActionResult<RetornoApi<ParametrosResponseDTO>> Obter()
    {
        try
        {
            var parametros = _parametrosService.Obter();
            return Ok(RetornoApi<ParametrosResponseDTO>.Sucesso(parametros));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao obter parâmetros.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi<ParametrosResponseDTO>.Erro("Não foi possível carregar os parâmetros."));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("Salvar")]
    public ActionResult<RetornoApi> Salvar([FromBody] SalvarParametrosRequestDTO requestDto)
    {
        try
        {
            _parametrosService.Salvar(requestDto);
            return Ok(RetornoApi.Sucesso("Parâmetros atualizados com sucesso."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi.Aviso(ex.Message));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(RetornoApi.Aviso("Conflito ao sincronizar datas de folga/feriado. Atualize e tente novamente."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao salvar parâmetros.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi.Erro("Não foi possível salvar os parâmetros."));
        }
    }
}
