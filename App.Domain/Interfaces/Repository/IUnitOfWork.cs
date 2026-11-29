namespace App.Domain.Interfaces.Repository;

public interface IUnitOfWork
{
    void ExecuteInTransaction(Action action);
    T ExecuteInTransaction<T>(Func<T> action);
    void AcquireBookingLock(int funcionarioId, DateTime dataAgendamento);
    void AcquireKeyLock(int scopeId, string chave);
}
