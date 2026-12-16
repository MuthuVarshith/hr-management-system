using HRManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.Infrastructure.Persistence.Repositories;

public abstract class Repository<T> : IRepository<T> where T : class
{
    protected readonly HrDbContext Db;

    protected Repository(HrDbContext db) => Db = db;

    public virtual async Task<T?> GetByIdAsync(int id, CancellationToken ct = default) =>
        await Db.Set<T>().FindAsync(new object?[] { id }, ct);

    public async Task AddAsync(T entity, CancellationToken ct = default) =>
        await Db.Set<T>().AddAsync(entity, ct);

    public void Remove(T entity) => Db.Set<T>().Remove(entity);
}
