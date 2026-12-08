using System.ComponentModel.DataAnnotations;
namespace WebForumApi.UseCase.Category;

public sealed record CategoryInput([Required, StringLength(255)] string Name)
    : IEntityInput<Domain.Entities.Category>
{
    public Domain.Entities.Category Create() => new(Name);
    public void Apply(Domain.Entities.Category entity) => entity.Update(Name);
}

public sealed record CategoryResponse(int Id, string Name, DateTime CreatedAt, DateTime UpdatedAt);
