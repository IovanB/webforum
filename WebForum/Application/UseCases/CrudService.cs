using Application.Abstractions;
using Domain.Entities;

namespace Application.UseCases;

public interface IEntityRule<in T>
{
    Task Validate(T entity, CancellationToken cancellationToken);
}

public sealed class ParentExistsRule<T, TParent>(IRepository<TParent> parents, Func<T, int> parentId)
    : IEntityRule<T> where TParent : Entity
{
    public async Task Validate(T entity, CancellationToken cancellationToken)
    {
        if (!await parents.Exists(parentId(entity), cancellationToken))
            throw new ArgumentException($"{typeof(TParent).Name} does not exist.");
    }
}

public sealed class CrudService<T>(IRepository<T> repository, IEnumerable<IEntityRule<T>> rules)
    where T : Entity
{
    public Task<IReadOnlyList<T>> List(int page, int pageSize, CancellationToken cancellationToken) =>
        repository.List(page, pageSize, cancellationToken);
    public Task<T?> Find(int id, CancellationToken cancellationToken) => repository.Find(id, cancellationToken);

    public async Task Create(T entity, CancellationToken cancellationToken)
    {
        await Validate(entity, cancellationToken);
        repository.Add(entity);
        await repository.Save(cancellationToken);
    }

    public async Task Update(T entity, CancellationToken cancellationToken)
    {
        await Validate(entity, cancellationToken);
        await repository.Save(cancellationToken);
    }

    public async Task Delete(T entity, CancellationToken cancellationToken)
    {
        repository.Remove(entity);
        await repository.Save(cancellationToken);
    }

    private async Task Validate(T entity, CancellationToken cancellationToken)
    {
        foreach (var rule in rules) await rule.Validate(entity, cancellationToken);
    }
}
