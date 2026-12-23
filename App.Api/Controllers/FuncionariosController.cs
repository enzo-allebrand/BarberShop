using App.Api.Erros;
using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.Api.Controllers;

[Route("[controller]")]
public class FuncionariosController : BarberShopControllerBase
{
    private readonly IFuncionariosService _service;

    public FuncionariosController(IFuncionariosService service)
    {
        _service = service;
    }

    [HttpGet("Listar")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    public ActionResult<RetornoApi> Listar()
        => Ok(RetornoApi.Sucesso(_service.Listar()));

    [HttpGet("ListarAtivos")]
    [AllowAnonymous]
    public ActionResult<RetornoApi> ListarAtivos()
        => Ok(RetornoApi.Sucesso(_service.ListarAtivos()));

    [HttpPost("Cadastrar")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    [MensagemConflito("Já existe um cadastro com o nome ou telefone informado.")]
    public ActionResult<RetornoApi> Cadastrar([FromBody] CadastrarFuncionarioRequestDTO request)
    {
        _service.Cadastrar(request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Funcionário cadastrado com sucesso."));
    }

    [HttpPost("AlterarStatus")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    public ActionResult<RetornoApi> AlterarStatus([FromQuery] int id, [FromQuery] bool ativo)
    {
        _service.AlterarStatus(id, ativo, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Status do funcionário atualizado."));
    }

    // Até quando os clientes podem agendar com o profissional (sempre aberta, semanal ou janela móvel).
    [HttpPost("ConfigurarAgenda")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    public ActionResult<RetornoApi> ConfigurarAgenda([FromBody] ConfigurarAgendaRequestDTO request)
    {
        _service.ConfigurarAgenda(request, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Agenda do profissional atualizada."));
    }

    [HttpPost("SimularAgenda")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    public ActionResult<RetornoApi> SimularAgenda([FromBody] ConfigurarAgendaRequestDTO request)
        => Ok(RetornoApi.Sucesso(_service.SimularAgenda(request)));
}
