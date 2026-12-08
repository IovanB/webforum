using Application.Abstractions;
using Domain.Entities;

namespace Application.UseCases;

public sealed class ParentExistsRule<T, TParent>(IRepository<TParent> parents, Func<T, int> parentId)
    : IEntityRule<T> where TParent : Entity
{
    public async Task Validate(T entity, CancellationToken cancellationToken)
    {
        if (!await parents.Exists(parentId(entity), cancellationToken).ConfigureAwait(false))
            throw new ArgumentException($"{typeof(TParent).Name} does not exist.");
    }
}
