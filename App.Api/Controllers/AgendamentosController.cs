using App.Domain.DTO;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace App.Api.Controllers;

[ApiController]
[Route("Agendamentos")]
public class AgendamentosController : ControllerBase
{
    private readonly IAgendamentosService _agendamentosService;
    private readonly ILogger<AgendamentosController> _logger;

    public AgendamentosController(IAgendamentosService agendamentosService, ILogger<AgendamentosController> logger)
    {
        _agendamentosService = agendamentosService;
        _logger = logger;
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("Listar")]
    public ActionResult<RetornoApi<IEnumerable<object>>> Listar()
    {
        try
        {
            var registros = _agendamentosService.Listar();
            return Ok(RetornoApi<IEnumerable<object>>.Sucesso(registros));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao listar agendamentos.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi<IEnumerable<object>>.Erro("Não foi possível listar os agendamentos."));
        }
    }

    [AllowAnonymous]
    [HttpGet("ListarHorariosDisponiveis")]
    public ActionResult<RetornoApi<IEnumerable<string>>> ListarHorariosDisponiveis([FromQuery] DateTime data, [FromQuery] int servicoId, [FromQuery] int funcionarioId)
    {
        try
        {
            var horarios = _agendamentosService.ListarHorariosDisponiveis(data, servicoId, funcionarioId);
            return Ok(RetornoApi<IEnumerable<string>>.Sucesso(horarios));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi<IEnumerable<string>>.Aviso(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao listar horários disponíveis.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi<IEnumerable<string>>.Erro("Não foi possível consultar os horários disponíveis."));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("DashboardUltimos7Dias")]
    public ActionResult<RetornoApi<IEnumerable<AgendamentoDashboardDiaDTO>>> DashboardUltimos7Dias([FromQuery] int? funcionarioId)
    {
        try
        {
            var dashboard = _agendamentosService.ObterDashboardUltimos7Dias(funcionarioId);
            return Ok(RetornoApi<IEnumerable<AgendamentoDashboardDiaDTO>>.Sucesso(dashboard));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao obter dashboard de agendamentos.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi<IEnumerable<AgendamentoDashboardDiaDTO>>.Erro("Não foi possível carregar os dados do dashboard."));
        }
    }

    [AllowAnonymous]
    [EnableRateLimiting("agendamento")]
    [HttpPost("Incluir")]
    public ActionResult<RetornoApi> Incluir([FromBody] CriarAgendamentoRequest request)
    {
        try
        {
            _agendamentosService.Incluir(request);
            return Ok(RetornoApi.Sucesso("Solicitação de agendamento enviada com sucesso!"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi.Aviso(ex.Message));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(RetornoApi.Aviso("Este horário acabou de ser reservado. Escolha outro horário disponível."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao incluir solicitação de agendamento.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi.Erro("Não foi possível enviar sua solicitação de agendamento."));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("IncluirManual")]
    public ActionResult<RetornoApi> IncluirManual([FromBody] CriarAgendamentoManualRequestDTO requestDto)
    {
        try
        {
            _agendamentosService.IncluirManual(requestDto);
            return Ok(RetornoApi.Sucesso("Agendamento manual realizado com sucesso!"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi.Aviso(ex.Message));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(RetornoApi.Aviso("Este horário acabou de ser reservado. Atualize e escolha outro horário."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao incluir agendamento manual.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi.Erro("Não foi possível salvar o agendamento manual."));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("AprovarSolicitacao")]
    public ActionResult<RetornoApi<AprovarSolicitacaoResponseDTO>> AprovarSolicitacao([FromQuery] int id)
    {
        try
        {
            var linkWhatsapp = _agendamentosService.AprovarSolicitacao(id);
            return Ok(RetornoApi<AprovarSolicitacaoResponseDTO>.Sucesso(
                new AprovarSolicitacaoResponseDTO { Url = linkWhatsapp },
                "Solicitação aprovada com sucesso!"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi<AprovarSolicitacaoResponseDTO>.Aviso(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao aprovar solicitação {AgendamentoId}.", id);
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi<AprovarSolicitacaoResponseDTO>.Erro("Não foi possível aprovar a solicitação."));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("Cancelar")]
    public ActionResult<RetornoApi> Cancelar([FromQuery] int id)
    {
        try
        {
            _agendamentosService.Cancelar(id);
            return Ok(RetornoApi.Sucesso("Agendamento cancelado com sucesso."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi.Aviso(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao cancelar agendamento {AgendamentoId}.", id);
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi.Erro("Não foi possível cancelar o agendamento."));
        }
    }
}
