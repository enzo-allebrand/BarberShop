using App.Common;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace App.Api.Erros;

// Filtro global (Startup): guarda os parâmetros da action para o log de erros e trata a exceção que
// sair de uma action, no mesmo formato do TratarErro das controllers. Por isso as actions não precisam
// de try/catch: só leem auth/IP, chamam o service e devolvem o RetornoApi.
public class LogErroActionFilter : IAsyncActionFilter
{
    public const string ChaveParametros = "LogErro.Parametros";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        context.HttpContext.Items[ChaveParametros] = Parametros(context);

        var executado = await next();

        if (executado.Exception is not null && !executado.ExceptionHandled)
        {
            var erroApi = context.HttpContext.RequestServices.GetRequiredService<ErroApi>();
            var mensagemConflito = context.ActionDescriptor.EndpointMetadata
                .OfType<MensagemConflitoAttribute>()
                .FirstOrDefault()?.Mensagem;

            executado.Result = erroApi.Tratar(executado.Exception, context.HttpContext, mensagemConflito);
            executado.ExceptionHandled = true;
        }
    }

    private static IDictionary<string, object?> Parametros(ActionExecutingContext context)
    {
        var naoLogar = context.ActionDescriptor.Parameters
            .OfType<ControllerParameterDescriptor>()
            .Where(x => x.ParameterInfo.IsDefined(typeof(NaoLogarAttribute), inherit: true))
            .Select(x => x.Name)
            .ToHashSet();

        return context.ActionArguments
            .Where(x => !naoLogar.Contains(x.Key))
            .ToDictionary(x => x.Key, x => x.Value is IFormFile arquivo
                ? $"arquivo {arquivo.FileName} ({arquivo.Length} bytes)"
                : x.Value);
    }
}
