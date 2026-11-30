using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

// Auditoria das operações (tabela LogOperacoes). Chamar no fim do service, depois da operação dar
// certo. Grava em scope próprio e nunca lança: a falha vai para o LogErro.
public interface ILogService
{
    void InsereLog(AuthData? auth, string descricao, string? ip, int? usuarioAlvoId = null, string? antes = null, string? depois = null);
}
