using System.ComponentModel.DataAnnotations;
namespace WebForumApi.UseCase.Post;

public sealed record PostInput([Required, StringLength(255)] string Title,
    [Required, StringLength(20000)] string Content,
    [Range(1, int.MaxValue)] int TopicId) : IEntityInput<Domain.Entities.Post>
{
    public Domain.Entities.Post Create() => new(Title, Content, TopicId);
    public void Apply(Domain.Entities.Post entity) => entity.Update(Title, Content, TopicId);
}
