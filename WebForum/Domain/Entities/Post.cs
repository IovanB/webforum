namespace Domain.Entities;

public sealed class Post : OwnedEntity
{
    // EF materialization must also support content written before current input limits.
    private Post() => (Title, Content) = (null!, null!);

    public string Title { get; private set; }
    public string Content { get; private set; }
    public int TopicId { get; private set; }

    public Post(string title, string content, int topicId)
    {
        Title = RequiredText(title, 255);
        Content = RequiredText(content, 20000);
        TopicId = PositiveId(topicId);
    }

    public void Update(string title, string content, int topicId)
    {
        Title = RequiredText(title, 255);
        Content = RequiredText(content, 20000);
        TopicId = PositiveId(topicId);
    }
}
