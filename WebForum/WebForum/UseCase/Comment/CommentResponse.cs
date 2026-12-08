namespace WebForumApi.UseCase.Comment;

public sealed record CommentResponse(int Id, string Content, int PostId,
    string? AuthorId, DateTime CreatedAt, DateTime UpdatedAt);
