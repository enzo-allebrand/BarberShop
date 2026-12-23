using System.Security.Cryptography;
using System.Text;
using App.Domain.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;

namespace App.Persistence.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;

    public UnitOfWork(AppDbContext context)
    {
        _context = context;
    }

    public void ExecuteInTransaction(Action action)
    {
        ExecuteInTransaction(() =>
        {
            action();
            return true;
        });
    }

    public T ExecuteInTransaction<T>(Func<T> action)
    {
        if (_context.Database.CurrentTransaction is not null || !_context.Database.IsRelational())
        {
            return action();
        }

        using var transaction = _context.Database.BeginTransaction();
        try
        {
            var result = action();
            transaction.Commit();
            return result;
        }
        catch
        {
            transaction.Rollback();
            // O que falhou continua no ChangeTracker e o próximo SaveChanges do mesmo contexto tentaria
            // gravar de novo (ex.: na rotina de horários fixos, a falha de um derrubaria os seguintes).
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    public void AcquireBookingLock(int funcionarioId, DateTime dataAgendamento)
    {
        if (!_context.Database.IsRelational())
        {
            return;
        }

        // Chave determinística (namespace 1 + funcionarioId + yyyyMMdd) usando pg_advisory_xact_lock
        // Serializa agendamentos concorrentes do mesmo profissional no mesmo dia sem deadlock.
        var chave = $"booking:{funcionarioId}:{dataAgendamento:yyyyMMdd}";
        var key2 = GerarHashDeterministico(chave);
        _context.Database.ExecuteSqlInterpolated($"SELECT pg_advisory_xact_lock({1}, {key2})");
    }

    public void AcquireKeyLock(int scopeId, string chave)
    {
        if (!_context.Database.IsRelational() || string.IsNullOrWhiteSpace(chave))
        {
            return;
        }

        var key2 = GerarHashDeterministico(chave);
        _context.Database.ExecuteSqlInterpolated($"SELECT pg_advisory_xact_lock({scopeId}, {key2})");
    }

    private static int GerarHashDeterministico(string texto)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(texto));
        return BitConverter.ToInt32(bytes, 0);
    }
}
