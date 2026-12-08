namespace WebForumApi.UseCase.Category;

public sealed record CategoryResponse(int Id, string Name, DateTime CreatedAt, DateTime UpdatedAt);
