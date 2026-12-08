using System.ComponentModel.DataAnnotations;
namespace WebForumApi.UseCase.Topic;

public sealed record TopicInput([Required, StringLength(255)] string Name,
    [Range(1, int.MaxValue)] int CategoryId) : IEntityInput<Domain.Entities.Topic>
{
    public Domain.Entities.Topic Create() => new(Name, CategoryId);
    public void Apply(Domain.Entities.Topic entity) => entity.Update(Name, CategoryId);
}

public sealed record TopicResponse(int Id, string Name, int CategoryId, DateTime CreatedAt, DateTime UpdatedAt);
