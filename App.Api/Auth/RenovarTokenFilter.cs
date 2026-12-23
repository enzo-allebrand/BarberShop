using App.Domain.DTO;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace App.Api.Auth;

// Sessão deslizante (Portal do Servidor): toda resposta RetornoApi de requisição autenticada leva um token
// renovado, que o requester.js grava no cookie BS-Token. A renovação nunca passa do teto fixado no login
// (claim "sessao_expira", JwtIssuerOptions.SessaoMaxima).
public class RenovarTokenFilter : IAsyncResultFilter
{
    private readonly JwtIssuerOptions _jwtOptions;

    public RenovarTokenFilter(IOptions<JwtIssuerOptions> jwtOptions)
    {
        _jwtOptions = jwtOptions.Value;
    }

    public Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ObjectResult { Value: RetornoApi retorno } resultado
            && retorno.Token is null
            && resultado.StatusCode is null or < 400
            && context.HttpContext.User.Identity?.IsAuthenticated == true)
        {
            try
            {
                retorno.Token = _jwtOptions.Token(JwtIssuerOptions.GetAuthData(context.HttpContext.User));
            }
            catch (Exception)
            {
                // Sem renovação (ex.: teto da sessão atingido): o token atual segue válido até expirar.
            }
        }

        return next();
    }
}
