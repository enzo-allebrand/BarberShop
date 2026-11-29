using App.Api.Extensions;
using App.Common;
using App.Domain.DTO;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace App.Api.Controllers;

[ApiController]
[Route("Usuarios")]
public class UsuariosController : ControllerBase
{
    private readonly IUsuariosService _usuariosService;
    private readonly ILogger<UsuariosController> _logger;

    public UsuariosController(IUsuariosService usuariosService, ILogger<UsuariosController> logger)
    {
        _usuariosService = usuariosService;
        _logger = logger;
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("Cadastrar")]
    public ActionResult<RetornoApi> Cadastrar([FromBody] CadastrarUsuarioRequestDTO request)
    {
        try
        {
            _usuariosService.Cadastrar(request);
            return Ok(RetornoApi.Sucesso("Cadastro realizado com sucesso!"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi.Aviso(ex.Message));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(RetornoApi.Aviso("Já existe um cadastro com este nome de usuário ou telefone."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao cadastrar usuário.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi.Erro("Não foi possível concluir o cadastro."));
        }
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("Logar")]
    public ActionResult<RetornoApi<UsuarioAutenticadoResponseDTO>> Logar([FromBody] LoginUsuarioRequestDTO request)
    {
        try
        {
            var usuario = _usuariosService.Logar(request);
            return Ok(RetornoApi<UsuarioAutenticadoResponseDTO>.Sucesso(usuario, "Login realizado com sucesso."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(RetornoApi<UsuarioAutenticadoResponseDTO>.Erro(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi<UsuarioAutenticadoResponseDTO>.Aviso(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao autenticar usuário.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi<UsuarioAutenticadoResponseDTO>.Erro("Não foi possível realizar o login."));
        }
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("LogarAdmin")]
    public ActionResult<RetornoApi<UsuarioAutenticadoResponseDTO>> LogarAdmin([FromBody] LoginUsuarioRequestDTO request)
    {
        try
        {
            var usuario = _usuariosService.Logar(request);
            if (!usuario.IsAdmin)
            {
                return StatusCode(
                    StatusCodes.Status403Forbidden,
                    RetornoApi<UsuarioAutenticadoResponseDTO>.Erro("Usuário sem permissão para acessar o painel administrativo."));
            }

            return Ok(RetornoApi<UsuarioAutenticadoResponseDTO>.Sucesso(usuario, "Acesso administrativo validado."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(RetornoApi<UsuarioAutenticadoResponseDTO>.Erro(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi<UsuarioAutenticadoResponseDTO>.Aviso(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao autenticar administrador.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi<UsuarioAutenticadoResponseDTO>.Erro("Não foi possível validar o acesso administrativo."));
        }
    }

    [Authorize]
    [HttpGet("Me")]
    public ActionResult<RetornoApi<UsuarioAutenticadoResponseDTO>> Me()
    {
        try
        {
            var usuario = _usuariosService.ObterPerfil(User.ObterUsuarioId());
            return Ok(RetornoApi<UsuarioAutenticadoResponseDTO>.Sucesso(usuario));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(RetornoApi<UsuarioAutenticadoResponseDTO>.Erro(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao consultar perfil autenticado.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi<UsuarioAutenticadoResponseDTO>.Erro("Não foi possível carregar seu perfil."));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("Excluir")]
    public ActionResult<RetornoApi> Excluir([FromQuery] int id)
    {
        try
        {
            _usuariosService.Excluir(id, User.ObterUsuarioId());
            return Ok(RetornoApi.Sucesso("Registro excluído com sucesso!"));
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
            _logger.LogError(ex, "Erro ao excluir usuário {UsuarioId}.", id);
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi.Erro("Não foi possível excluir o registro."));
        }
    }

    [Authorize]
    [HttpPost("Editar")]
    public ActionResult<RetornoApi> Editar([FromBody] EditarUsuarioRequestDTO request)
    {
        try
        {
            _usuariosService.Editar(User.ObterUsuarioId(), request);
            return Ok(RetornoApi.Sucesso("Dados atualizados com sucesso!"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi.Aviso(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(RetornoApi.Erro(ex.Message));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(RetornoApi.Aviso("Já existe um cadastro com o nome ou telefone informado."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao editar usuário.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi.Erro("Não foi possível salvar seus dados."));
        }
    }

    [Authorize]
    [RequestSizeLimit(ImagemHelper.TamanhoMaximoBytes + 512 * 1024)]
    [HttpPost("UploadFotoPerfil")]
    public async Task<ActionResult<RetornoApi<FotoPerfilResponseDTO>>> UploadFotoPerfil(IFormFile? file)
    {
        try
        {
            if (file is null || file.Length == 0)
            {
                return BadRequest(RetornoApi<FotoPerfilResponseDTO>.Aviso("Selecione uma imagem válida."));
            }

            if (file.Length > ImagemHelper.TamanhoMaximoBytes)
            {
                return BadRequest(RetornoApi<FotoPerfilResponseDTO>.Aviso("A imagem deve ter no máximo 2 MB."));
            }

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);

            var url = _usuariosService.AtualizarFotoPerfil(User.ObterUsuarioId(), file.FileName, ms.ToArray());
            return Ok(RetornoApi<FotoPerfilResponseDTO>.Sucesso(
                new FotoPerfilResponseDTO { Url = url },
                "Foto de perfil atualizada com sucesso!"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(RetornoApi<FotoPerfilResponseDTO>.Aviso(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(RetornoApi<FotoPerfilResponseDTO>.Erro(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao atualizar foto de perfil.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                RetornoApi<FotoPerfilResponseDTO>.Erro("Não foi possível atualizar a foto de perfil."));
        }
    }
}
