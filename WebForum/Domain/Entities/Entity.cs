namespace Domain.Entities;

public abstract class Entity
{
    public int Id { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public void Stamp(DateTime now, bool created)
    {
        if (created) CreatedAt = now;
        UpdatedAt = now;
    }

    protected static string RequiredText(string value, int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > maximumLength)
            throw new ArgumentException($"Text must contain between 1 and {maximumLength} characters.");
        return value.Trim();
    }

    protected static int PositiveId(int value) => value > 0
        ? value : throw new ArgumentException("The parent ID must be positive.");
}

public abstract class OwnedEntity : Entity
{
    // Null represents content created before authentication was introduced.
    public string? AuthorId { get; private set; }

    public void AssignAuthor(string authorId)
    {
        if (AuthorId is not null || Id != 0 || string.IsNullOrWhiteSpace(authorId))
            throw new InvalidOperationException("Only new content can be assigned an author.");
        AuthorId = authorId;
    }
}
