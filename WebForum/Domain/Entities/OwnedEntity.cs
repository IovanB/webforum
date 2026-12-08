namespace Domain.Entities;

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
