using System.Reflection;
using System.Security.Cryptography;
using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace App.Application.Services;

// Grava o erro real no LogErro e devolve o código que o usuário informa ao suporte.
// Usa scope próprio: se o erro veio de um SaveChanges, gravar no contexto da requisição tentaria
// gravar de novo as entidades que falharam. Nunca lança (falha ao gravar vai só para o ILogger).
public class LogErroService : ILogErroService
{
    private const string CaracteresCodigo = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int TamanhoCodigo = 8;
    private const int TamanhoMaximoMensagem = 4000;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<LogErroService> _logger;

    public LogErroService(IServiceScopeFactory scopeFactory, ILogger<LogErroService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public string? Registrar(Exception ex, ContextoErro contexto)
    {
        var erro = Desembrulhar(ex);
        var codigo = GerarCodigo();

        _logger.LogError(ex, "Erro {Codigo} em {Metodo} {Rota}", codigo, contexto.Metodo, contexto.Rota);

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repositorio = scope.ServiceProvider.GetRequiredService<IRepositoryBase<LogErro>>();

            repositorio.Insert(new LogErro
            {
                Codigo = codigo,
                DataHora = DateTime.Now,
                UsuarioId = contexto.UsuarioId,
                Ip = Limitar(contexto.Ip, 64),
                Metodo = Limitar(contexto.Metodo, 10),
                Rota = Limitar(contexto.Rota, 300),
                TipoExcecao = Limitar(erro.GetType().FullName, 300) ?? "Exception",
                Mensagem = Limitar(erro.Message, TamanhoMaximoMensagem) ?? string.Empty,
                StackTrace = ex.ToString(),
                Parametros = JsonLog.Serializar(contexto.Parametros)
            });

            return codigo;
        }
        catch (Exception falha)
        {
            _logger.LogError(falha, "Não foi possível gravar o erro {Codigo} no LogErro.", codigo);
            return null;
        }
    }

    public void RegistrarInterno(Exception ex, AuthData? auth = null)
    {
        Registrar(ex, new ContextoErro
        {
            UsuarioId = auth?.IdUsuario,
            Metodo = "INTERNO",
            Rota = Desembrulhar(ex).TargetSite?.DeclaringType?.Name
        });
    }

    // AggregateException (.Result) e TargetInvocationException escondem a exceção real.
    public static Exception Desembrulhar(Exception ex)
    {
        while (ex is AggregateException or TargetInvocationException && ex.InnerException is not null)
        {
            ex = ex.InnerException;
        }

        return ex;
    }

    // Exceções de domínio têm mensagem para o usuário e não são erro: não vão para o log.
    public static bool EhErroReal(Exception ex)
        => Desembrulhar(ex) is not (RegraNegocioException or AcessoNegadoException or NaoAutenticadoException);

    private static string GerarCodigo()
        => RandomNumberGenerator.GetString(CaracteresCodigo, TamanhoCodigo);

    private static string? Limitar(string? texto, int tamanho)
        => texto is null || texto.Length <= tamanho ? texto : texto[..tamanho];
}
