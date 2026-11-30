using App.Api.Auth;
using App.Application.Services;
using App.Domain.DTO;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace App.Api.Erros;

// Ponto único de resposta a erro das controllers (BarberShopControllerBase.TratarErro), do filtro global
// (LogErroActionFilter) e do ErrorController:
//  - RegraNegocioException: 400, status "aviso", mensagem original, sem log.
//  - NaoAutenticadoException: 401, status "error", sem log.
//  - AcessoNegadoException: 403, status "acesso_negado", sem log.
//  - índice único violado (corrida entre requisições): 409, aviso com a mensagem da action, sem log.
//  - demais: 500, mensagem genérica + código do LogErro (detalhe só no log; em Development a mensagem real).
public class ErroApi
{
    public const string MensagemGenerica = "Ocorreu um erro inesperado ao processar a solicitação.";
    public const string MensagemConflitoPadrao = "Já existe um registro conflitante com os dados informados. Atualize e tente novamente.";
    public const string MensagemRequisicaoInvalida = "Requisição inválida ou arquivo acima do limite permitido.";

    private readonly ILogErroService _logErroService;
    private readonly JwtIssuerOptions _jwtOptions;
    private readonly IWebHostEnvironment _env;

    public ErroApi(ILogErroService logErroService, IOptions<JwtIssuerOptions> jwtOptions, IWebHostEnvironment env)
    {
        _logErroService = logErroService;
        _jwtOptions = jwtOptions.Value;
        _env = env;
    }

    public ObjectResult Tratar(Exception ex, HttpContext httpContext, string? mensagemConflito = null)
    {
        var erro = LogErroService.Desembrulhar(ex);

        var (statusCode, retorno) = erro switch
        {
            RegraNegocioException => (StatusCodes.Status400BadRequest, RetornoApi.Aviso(erro.Message)),
            NaoAutenticadoException => (StatusCodes.Status401Unauthorized, RetornoApi.Erro(erro.Message)),
            AcessoNegadoException => (StatusCodes.Status403Forbidden, RetornoApi.AcessoNegado(erro.Message)),
            BadHttpRequestException => (StatusCodes.Status400BadRequest, RetornoApi.Aviso(MensagemRequisicaoInvalida)),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } }
                => (StatusCodes.Status409Conflict, RetornoApi.Aviso(mensagemConflito ?? MensagemConflitoPadrao)),
            _ => (StatusCodes.Status500InternalServerError, ErroReal(ex, erro, httpContext))
        };

        return new ObjectResult(retorno) { StatusCode = statusCode };
    }

    // Exceção que escapou do MVC e caiu no UseExceptionHandler. Devolve o código (ou null).
    public string? RegistrarMiddleware(Exception ex, HttpContext httpContext, string? rotaOriginal)
    {
        var contexto = MontarContexto(httpContext);
        contexto.Rota = rotaOriginal ?? contexto.Rota;
        return _logErroService.Registrar(ex, contexto);
    }

    public ContextoErro MontarContexto(HttpContext httpContext)
    {
        var parametros = httpContext.Items[LogErroActionFilter.ChaveParametros] as IDictionary<string, object?>
                         ?? httpContext.Request.Query.ToDictionary(x => x.Key, x => (object?)x.Value.ToString());

        return new ContextoErro
        {
            UsuarioId = LerUsuarioId(httpContext),
            Ip = httpContext.Connection.RemoteIpAddress?.ToString(),
            Metodo = httpContext.Request.Method,
            Rota = httpContext.Request.Path.Value,
            Parametros = parametros
        };
    }

    private RetornoApi ErroReal(Exception ex, Exception erro, HttpContext httpContext)
    {
        var retorno = RetornoApi.Erro(_env.IsDevelopment() ? erro.Message : MensagemGenerica);
        retorno.CodigoErro = _logErroService.Registrar(ex, MontarContexto(httpContext));
        return retorno;
    }

    private int? LerUsuarioId(HttpContext httpContext)
    {
        var header = httpContext.Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(header))
        {
            return null;
        }

        try
        {
            return _jwtOptions.GetAuthData(header).IdUsuario;
        }
        catch (Exception)
        {
            // Token ausente, expirado ou inválido: o log fica sem usuário.
            return null;
        }
    }
}
