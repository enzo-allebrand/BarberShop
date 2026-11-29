using App.Api.Extensions;
using App.Domain.DTO;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace App.Api.Controllers;

[ApiController]
[Route("Funcionarios")]
public class FuncionariosController : ControllerBase
{
    private readonly IFuncionariosService _funcionariosService;
    private readonly ILogger<FuncionariosController> _logger;

    public FuncionariosController(IFuncionariosService funcionariosService, ILogger<FuncionariosController> logger)
    {
        _funcionariosService = funcionariosService;
        _logger = logger;
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("Listar")]
    public ActionResult<RetornoApi<IEnumerable<FuncionarioResponseDTO>>> Listar()
    {
        try
        {
            var registros = _funcionariosService.Listar();
            return Ok(RetornoApi<IEnumerable<FuncionarioResponseDTO>>.Sucesso(registros));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao listar funcionários.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi<IEnumerable<FuncionarioResponseDTO>>.Erro("Não foi possível listar os funcionários."));
        }
    }

    [AllowAnonymous]
    [HttpGet("ListarAtivos")]
    public ActionResult<RetornoApi<IEnumerable<FuncionarioPublicoResponseDTO>>> ListarAtivos()
    {
        try
        {
            var registros = _funcionariosService.ListarAtivos();
            return Ok(RetornoApi<IEnumerable<FuncionarioPublicoResponseDTO>>.Sucesso(registros));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao listar funcionários ativos.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi<IEnumerable<FuncionarioPublicoResponseDTO>>.Erro("Não foi possível carregar os profissionais."));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("Cadastrar")]
    public ActionResult<RetornoApi> Cadastrar([FromBody] CadastrarFuncionarioRequestDTO request)
    {
        try
        {
            _funcionariosService.Cadastrar(request);
            return Ok(RetornoApi.Sucesso("Funcionário cadastrado com sucesso."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi.Aviso(ex.Message));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(RetornoApi.Aviso("Já existe um cadastro com o nome ou telefone informado."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao cadastrar funcionário.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi.Erro("Não foi possível cadastrar o funcionário."));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("AlterarStatus")]
    public ActionResult<RetornoApi> AlterarStatus([FromQuery] int id, [FromQuery] bool ativo)
    {
        try
        {
            _funcionariosService.AlterarStatus(id, ativo, User.ObterUsuarioId());
            return Ok(RetornoApi.Sucesso("Status do funcionário atualizado."));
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
            _logger.LogError(ex, "Erro ao alterar status do funcionário {FuncionarioId}.", id);
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi.Erro("Não foi possível alterar o status do funcionário."));
        }
    }
}
