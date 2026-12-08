using Domain.Entities;

namespace Application.Abstractions;

public interface IRepository<T> where T : Entity
{
    Task<IReadOnlyList<T>> List(int page, int pageSize, CancellationToken cancellationToken);
    Task<T?> Find(int id, CancellationToken cancellationToken);
    Task<bool> Exists(int id, CancellationToken cancellationToken);
    void Add(T entity);
    void Remove(T entity);
    Task Save(CancellationToken cancellationToken);
}
