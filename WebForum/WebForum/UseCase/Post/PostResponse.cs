namespace WebForumApi.UseCase.Post;

public sealed record PostResponse(int Id, string Title, string Content, int TopicId,
    string? AuthorId, DateTime CreatedAt, DateTime UpdatedAt);
