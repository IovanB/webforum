using Application.Abstractions;
using Domain.Entities;
using Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repository;

public sealed class EfRepository<T>(ApplicationContext context) : IRepository<T> where T : Entity
{
    public async Task<IReadOnlyList<T>> List(int page, int pageSize, CancellationToken cancellationToken) =>
        await context.Set<T>().AsNoTracking().OrderBy(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken).ConfigureAwait(false);
    public async Task<T?> Find(int id, CancellationToken cancellationToken) =>
        await context.Set<T>().FindAsync([id], cancellationToken).ConfigureAwait(false);
    public Task<bool> Exists(int id, CancellationToken cancellationToken) =>
        context.Set<T>().AnyAsync(x => x.Id == id, cancellationToken);
    public void Add(T entity) => context.Set<T>().Add(entity);
    public void Remove(T entity) => context.Set<T>().Remove(entity);
    public Task Save(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
