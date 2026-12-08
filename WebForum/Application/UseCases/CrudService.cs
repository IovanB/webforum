using Application.Abstractions;
using Domain.Entities;

namespace Application.UseCases;

public sealed class CrudService<T>(IRepository<T> repository, IEnumerable<IEntityRule<T>> rules)
    where T : Entity
{
    public Task<IReadOnlyList<T>> List(int page, int pageSize, CancellationToken cancellationToken) =>
        repository.List(page, pageSize, cancellationToken);
    public Task<T?> Find(int id, CancellationToken cancellationToken) => repository.Find(id, cancellationToken);

    public async Task Create(T entity, CancellationToken cancellationToken)
    {
        await Validate(entity, cancellationToken).ConfigureAwait(false);
        repository.Add(entity);
        await repository.Save(cancellationToken).ConfigureAwait(false);
    }

    public async Task Update(T entity, CancellationToken cancellationToken)
    {
        await Validate(entity, cancellationToken).ConfigureAwait(false);
        await repository.Save(cancellationToken).ConfigureAwait(false);
    }

    public async Task Delete(T entity, CancellationToken cancellationToken)
    {
        repository.Remove(entity);
        await repository.Save(cancellationToken).ConfigureAwait(false);
    }

    private async Task Validate(T entity, CancellationToken cancellationToken)
    {
        foreach (var rule in rules) await rule.Validate(entity, cancellationToken).ConfigureAwait(false);
    }
}
