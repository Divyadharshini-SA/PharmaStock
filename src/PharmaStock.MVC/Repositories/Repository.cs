using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using PharmaStock.MVC.Data;

namespace PharmaStock.MVC.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IRepository{T}"/>.
/// </summary>
public class Repository<T> : IRepository<T> where T : class
{
    protected readonly PharmaStockDbContext Context;
    protected readonly DbSet<T> Set;

    public Repository(PharmaStockDbContext context)
    {
        Context = context;
        Set = context.Set<T>();
    }

    public virtual async Task<T?> GetByIdAsync(int id, CancellationToken ct = default)
        => await Set.FindAsync([id], ct);

    public virtual async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default)
        => await Set.AsNoTracking().ToListAsync(ct);

    public virtual async Task<IReadOnlyList<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
        => await Set.AsNoTracking().Where(predicate).ToListAsync(ct);

    public virtual async Task<bool> ExistsAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
        => await Set.AnyAsync(predicate, ct);

    public virtual async Task AddAsync(T entity, CancellationToken ct = default)
        => await Set.AddAsync(entity, ct);

    public virtual void Update(T entity)
        => Set.Update(entity);

    public virtual void Remove(T entity)
        => Set.Remove(entity);

    public virtual Task<int> SaveChangesAsync(CancellationToken ct = default)
        => Context.SaveChangesAsync(ct);
}
