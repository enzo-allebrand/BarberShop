using App.Api.Extensions;
using App.Domain.DTO;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

[ApiController]
[Authorize]
[Route("HorariosFixos")]
public class HorariosFixosController : ControllerBase
{
    private readonly IHorariosFixosService _horariosFixosService;
    private readonly ILogger<HorariosFixosController> _logger;

    public HorariosFixosController(IHorariosFixosService horariosFixosService, ILogger<HorariosFixosController> logger)
    {
        _horariosFixosService = horariosFixosService;
        _logger = logger;
    }

    [HttpGet("ListarPorUsuario")]
    public ActionResult<RetornoApi<IEnumerable<HorarioFixoResponseDTO>>> ListarPorUsuario()
    {
        try
        {
            var horarios = _horariosFixosService.ListarPorUsuario(User.ObterUsuarioId());
            return Ok(RetornoApi<IEnumerable<HorarioFixoResponseDTO>>.Sucesso(horarios));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(RetornoApi<IEnumerable<HorarioFixoResponseDTO>>.Erro(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao listar horários fixos do usuário.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi<IEnumerable<HorarioFixoResponseDTO>>.Erro("Não foi possível carregar os horários fixos."));
        }
    }

    [HttpPost("Incluir")]
    public ActionResult<RetornoApi> Incluir([FromBody] IncluirHorarioFixoRequestDTO request)
    {
        try
        {
            _horariosFixosService.Incluir(User.ObterUsuarioId(), request);
            return Ok(RetornoApi.Sucesso("Horário fixo incluído com sucesso."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi.Aviso(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(RetornoApi.Erro(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao incluir horário fixo.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi.Erro("Não foi possível salvar o horário fixo."));
        }
    }

    [HttpDelete("Excluir")]
    public ActionResult<RetornoApi> Excluir([FromQuery] int id)
    {
        try
        {
            _horariosFixosService.Excluir(id, User.ObterUsuarioId(), User.EhAdmin());
            return Ok(RetornoApi.Sucesso("Horário fixo removido com sucesso."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi.Aviso(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(RetornoApi.Erro(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao excluir horário fixo {HorarioFixoId}.", id);
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi.Erro("Não foi possível remover o horário fixo."));
        }
    }
}
