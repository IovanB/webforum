namespace Domain.Entities;

public sealed class Topic : Entity
{
    // EF materialization must also support content written before current input limits.
    private Topic() => Name = null!;

    public string Name { get; private set; }
    public int CategoryId { get; private set; }

    public Topic(string name, int categoryId)
    {
        Name = RequiredText(name, 255);
        CategoryId = PositiveId(categoryId);
    }

    public void Update(string name, int categoryId)
    {
        Name = RequiredText(name, 255);
        CategoryId = PositiveId(categoryId);
    }
}
