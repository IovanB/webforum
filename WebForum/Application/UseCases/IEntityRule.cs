namespace Application.UseCases;

public interface IEntityRule<in T>
{
    Task Validate(T entity, CancellationToken cancellationToken);
}
