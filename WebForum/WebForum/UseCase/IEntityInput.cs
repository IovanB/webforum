namespace WebForumApi.UseCase;

public interface IEntityInput<T>
{
    T Create();
    void Apply(T entity);
}
