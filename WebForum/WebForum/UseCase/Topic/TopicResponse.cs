namespace WebForumApi.UseCase.Topic;

public sealed record TopicResponse(int Id, string Name, int CategoryId, DateTime CreatedAt, DateTime UpdatedAt);
