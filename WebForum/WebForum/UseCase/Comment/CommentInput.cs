using System.ComponentModel.DataAnnotations;
namespace WebForumApi.UseCase.Comment;

public sealed record CommentInput([Required, StringLength(10000)] string Content,
    [Range(1, int.MaxValue)] int PostId) : IEntityInput<Domain.Entities.Comment>
{
    public Domain.Entities.Comment Create() => new(Content, PostId);
    public void Apply(Domain.Entities.Comment entity) => entity.Update(Content, PostId);
}

public sealed record CommentResponse(int Id, string Content, int PostId,
    string? AuthorId, DateTime CreatedAt, DateTime UpdatedAt);
