using System.Text.Json;
using App.Domain.DTO;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace App.Api.Middlewares;

public class AppExceptionHandler : IExceptionHandler
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly ILogger<AppExceptionHandler> _logger;

    public AppExceptionHandler(ILogger<AppExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (statusCode, retorno) = exception switch
        {
            InvalidOperationException => (StatusCodes.Status400BadRequest, RetornoApi.Aviso(exception.Message)),
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, RetornoApi.Erro(exception.Message)),
            BadHttpRequestException => (StatusCodes.Status400BadRequest, RetornoApi.Aviso("Requisição inválida ou arquivo acima do limite permitido.")),
            DbUpdateException dbEx when dbEx.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
                => (StatusCodes.Status409Conflict, RetornoApi.Aviso("Já existe um registro conflitante com os dados informados. Atualize e tente novamente.")),
            _ => (StatusCodes.Status500InternalServerError, RetornoApi.Erro("Ocorreu um erro inesperado. Tente novamente."))
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Erro não tratado ao processar {Metodo} {Caminho}", httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/json; charset=utf-8";
        await httpContext.Response.WriteAsync(JsonSerializer.Serialize(retorno, JsonOptions), cancellationToken);

        return true;
    }
}
