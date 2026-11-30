using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

// Log de erros reais (tabela LogErro). Grava em scope próprio e nunca lança.
public interface ILogErroService
{
    // Registra o erro e devolve o código mostrado ao usuário (null se não conseguiu gravar).
    string? Registrar(Exception ex, ContextoErro contexto);

    // Erro tratado sem relançar (worker, catch que segue o fluxo): só registra.
    void RegistrarInterno(Exception ex, AuthData? auth = null);
}
