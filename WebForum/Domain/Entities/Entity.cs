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
