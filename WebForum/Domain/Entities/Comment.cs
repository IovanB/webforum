namespace Domain.Entities;

public sealed class Comment : OwnedEntity
{
    // EF materialization must also support content written before current input limits.
    private Comment() => Content = null!;

    public string Content { get; private set; }
    public int PostId { get; private set; }

    public Comment(string content, int postId)
    {
        Content = RequiredText(content, 10000);
        PostId = PositiveId(postId);
    }

    public void Update(string content, int postId)
    {
        Content = RequiredText(content, 10000);
        PostId = PositiveId(postId);
    }
}
