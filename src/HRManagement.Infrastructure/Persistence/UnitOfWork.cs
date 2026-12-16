using HRManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore.Storage;

namespace HRManagement.Infrastructure.Persistence;

public class UnitOfWork : IUnitOfWork
{
    private readonly HrDbContext _db;
    private IDbContextTransaction? _transaction;

    public UnitOfWork(HrDbContext db) => _db = db;

    public Task<int> SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);

    public async Task<IAsyncDisposable> BeginTransactionAsync(CancellationToken ct = default)
    {
        // Nested calls reuse the outer transaction rather than failing, so a service that already
        // runs inside one can still call another that opens its own.
        if (_transaction is not null)
        {
            return new NoopScope();
        }

        _transaction = await _db.Database.BeginTransactionAsync(ct);
        return _transaction;
    }

    public async Task CommitAsync(CancellationToken ct = default)
    {
        if (_transaction is null)
        {
            return;
        }

        await _transaction.CommitAsync(ct);
        await _transaction.DisposeAsync();
        _transaction = null;
    }

    public async Task RollbackAsync(CancellationToken ct = default)
    {
        if (_transaction is null)
        {
            return;
        }

        await _transaction.RollbackAsync(ct);
        await _transaction.DisposeAsync();
        _transaction = null;
    }

    /// <summary>Returned for a nested begin so the inner `await using` does not end the real transaction.</summary>
    private sealed class NoopScope : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
