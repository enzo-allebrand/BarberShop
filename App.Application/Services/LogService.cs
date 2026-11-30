using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace App.Application.Services;

// Auditoria das operações (LogOperacoes). Grava em scope próprio para não salvar pendências do
// contexto da requisição: chame depois que a operação deu certo (Insert/Update/commit). Nunca derruba
// a operação: a falha vai para o LogErro.
public class LogService : ILogService
{
    private const int TamanhoMaximoDescricao = 500;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogErroService _logErroService;

    public LogService(IServiceScopeFactory scopeFactory, ILogErroService logErroService)
    {
        _scopeFactory = scopeFactory;
        _logErroService = logErroService;
    }

    public void InsereLog(AuthData? auth, string descricao, string? ip, int? usuarioAlvoId = null, string? antes = null, string? depois = null)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repositorio = scope.ServiceProvider.GetRequiredService<IRepositoryBase<LogOperacoes>>();

            repositorio.Insert(new LogOperacoes
            {
                DataHora = DateTime.Now,
                UsuarioId = auth?.IdUsuario,
                UsuarioAlvoId = usuarioAlvoId,
                Descricao = descricao.Length > TamanhoMaximoDescricao ? descricao[..TamanhoMaximoDescricao] : descricao,
                Ip = ip is { Length: > 64 } ? ip[..64] : ip,
                Antes = antes,
                Depois = depois
            });
        }
        catch (Exception ex)
        {
            _logErroService.RegistrarInterno(ex, auth);
        }
    }
}
