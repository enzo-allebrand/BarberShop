using App.Api.Erros;
using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace App.Api.Controllers;

[Route("[controller]")]
public class AgendamentosController : BarberShopControllerBase
{
    private readonly IAgendamentosService _service;

    public AgendamentosController(IAgendamentosService service)
    {
        _service = service;
    }

    // Solicitações pendentes + agenda do dia escolhido (o painel atualiza a cada 15 s).
    [HttpGet("Painel")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    public ActionResult<RetornoApi> Painel([FromQuery] DateTime data)
        => Ok(RetornoApi.Sucesso(_service.ObterPainel(data)));

    [HttpGet("ListarHorariosDisponiveis")]
    [AllowAnonymous]
    public ActionResult<RetornoApi> ListarHorariosDisponiveis([FromQuery] DateTime data, [FromQuery] int servicoId, [FromQuery] int funcionarioId)
        => Ok(RetornoApi.Sucesso(_service.ListarHorariosDisponiveis(data, servicoId, funcionarioId, ObterAuthOpcional())));

    [HttpGet("DashboardUltimos7Dias")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    public ActionResult<RetornoApi> DashboardUltimos7Dias([FromQuery] int? funcionarioId)
        => Ok(RetornoApi.Sucesso(_service.ObterDashboardUltimos7Dias(funcionarioId)));

    [HttpPost("Incluir")]
    [AllowAnonymous]
    [EnableRateLimiting(Startup.PoliticaAgendamento)]
    [MensagemConflito("Este horário acabou de ser reservado. Escolha outro horário disponível.")]
    public ActionResult<RetornoApi> Incluir([FromBody] CriarAgendamentoRequest request)
    {
        var resumo = _service.Incluir(request, ObterAuthOpcional(), ObterIp());
        return Ok(RetornoApi.Sucesso(resumo, "Solicitação de agendamento enviada com sucesso!"));
    }

    [HttpPost("IncluirManual")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    [MensagemConflito("Este horário acabou de ser reservado. Atualize e escolha outro horário.")]
    public ActionResult<RetornoApi> IncluirManual([FromBody] CriarAgendamentoManualRequestDTO requestDto)
    {
        _service.IncluirManual(requestDto, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Agendamento manual realizado com sucesso!"));
    }

    [HttpPost("AprovarSolicitacao")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    public ActionResult<RetornoApi> AprovarSolicitacao([FromQuery] int id)
    {
        var linkWhatsapp = _service.AprovarSolicitacao(id, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(new AprovarSolicitacaoResponseDTO { Url = linkWhatsapp }, "Solicitação aprovada com sucesso!"));
    }

    [HttpPost("Cancelar")]
    [Authorize(Policy = nameof(TipoUsuario.Administrador))]
    public ActionResult<RetornoApi> Cancelar([FromQuery] int id)
    {
        _service.Cancelar(id, ObterAuth(), ObterIp());
        return Ok(RetornoApi.Sucesso(message: "Agendamento cancelado com sucesso."));
    }
}
