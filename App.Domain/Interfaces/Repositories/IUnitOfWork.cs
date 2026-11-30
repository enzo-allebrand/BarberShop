namespace App.Domain.Interfaces.Repositories;

public interface IUnitOfWork
{
    void ExecuteInTransaction(Action action);
    T ExecuteInTransaction<T>(Func<T> action);
    void AcquireBookingLock(int funcionarioId, DateTime dataAgendamento);
    void AcquireKeyLock(int scopeId, string chave);
}
