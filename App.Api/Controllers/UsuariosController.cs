using App.Api.Erros;
using App.Common;
using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace App.Api.Controllers;

// Operações de usuário (cadastro, perfil, foto). Login fica no LoginController.
[Route("[controller]")]
public class UsuariosController : BarberShopControllerBase
{
    private readonly IUsuariosService _service;

    public UsuariosController(IUsuariosService service)
    {
        _service = service;
    }

    [HttpPost("Cadastrar")]
    [AllowAnonymous]
    [EnableRateLimiting(Startup.PoliticaLogin)]
    [MensagemConflito("Já existe um cadastro com este nome de usuário ou telefone.")]
    public ActionResult<RetornoApi> Cadastrar([FromBody] CadastrarUsuarioRequestDTO request)
    {
        _service.Cadastrar(request, ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Cadastro realizado com sucesso!"));
    }

    [HttpGet("Me")]
    [Authorize]
    public ActionResult<RetornoApi> Me()
        => Ok(RetornoApi.Sucesso(_service.ObterPerfil(ObterAuth())));

    [HttpDelete("Excluir")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    public ActionResult<RetornoApi> Excluir([FromQuery] int id)
    {
        _service.Excluir(id, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Registro excluído com sucesso!"));
    }

    [HttpPost("Editar")]
    [Authorize]
    [MensagemConflito("Já existe um cadastro com o nome ou telefone informado.")]
    public ActionResult<RetornoApi> Editar([FromBody] EditarUsuarioRequestDTO request)
    {
        _service.Editar(request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Dados atualizados com sucesso!"));
    }

    // Uma foto por requisição: o painel guarda em memória e não baixa de novo a cada atualização.
    [HttpGet("FotoPerfil/{usuarioId:int}")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    public ActionResult<RetornoApi> FotoPerfil(int usuarioId)
        => Ok(RetornoApi.Sucesso(new FotoPerfilResponseDTO { Url = _service.ObterFotoPerfil(usuarioId) ?? string.Empty }));

    [HttpPost("UploadFotoPerfil")]
    [Authorize]
    [RequestSizeLimit(ImagemHelper.TamanhoMaximoBytes + 512 * 1024)]
    public async Task<ActionResult<RetornoApi>> UploadFotoPerfil(IFormFile? file)
    {
        // Só a leitura do arquivo fica aqui (I/O); formato, assinatura e tamanho são validados no service.
        if (file is null || file.Length == 0)
        {
            throw new RegraNegocioException("Selecione uma imagem válida.");
        }

        if (file.Length > ImagemHelper.TamanhoMaximoBytes)
        {
            throw new RegraNegocioException("A imagem deve ter no máximo 2 MB.");
        }

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);

        var url = _service.AtualizarFotoPerfil(file.FileName, ms.ToArray(), ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(new FotoPerfilResponseDTO { Url = url }, "Foto de perfil atualizada com sucesso!"));
    }
}
