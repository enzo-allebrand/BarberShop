using App.Domain.DTO;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

[ApiController]
[Route("Servicos")]
public class ServicosController : ControllerBase
{
    private readonly IServicosService _servicosService;
    private readonly ILogger<ServicosController> _logger;

    public ServicosController(IServicosService servicosService, ILogger<ServicosController> logger)
    {
        _servicosService = servicosService;
        _logger = logger;
    }

    [AllowAnonymous]
    [HttpGet("ListarAtivos")]
    public ActionResult<RetornoApi<IEnumerable<object>>> ListarAtivos()
    {
        try
        {
            var registros = _servicosService.ListarAtivos();
            return Ok(RetornoApi<IEnumerable<object>>.Sucesso(registros));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao listar serviços ativos.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi<IEnumerable<object>>.Erro("Não foi possível carregar os serviços."));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("ListarTodos")]
    public ActionResult<RetornoApi<IEnumerable<object>>> ListarTodos()
    {
        try
        {
            var registros = _servicosService.ListarTodos();
            return Ok(RetornoApi<IEnumerable<object>>.Sucesso(registros));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao listar todos os serviços.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi<IEnumerable<object>>.Erro("Não foi possível listar os serviços."));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("Incluir")]
    public ActionResult<RetornoApi> Incluir([FromBody] CriarServicoRequestDTO request)
    {
        try
        {
            _servicosService.Incluir(request);
            return Ok(RetornoApi.Sucesso("Serviço cadastrado com sucesso."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi.Aviso(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao cadastrar serviço.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi.Erro("Não foi possível cadastrar o serviço."));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("AlterarStatus")]
    public ActionResult<RetornoApi> AlterarStatus([FromQuery] int id, [FromQuery] bool ativo)
    {
        try
        {
            _servicosService.AlterarStatus(id, ativo);
            return Ok(RetornoApi.Sucesso("Status do serviço atualizado."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi.Aviso(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao alterar status do serviço {ServicoId}.", id);
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi.Erro("Não foi possível alterar o status do serviço."));
        }
    }
}
