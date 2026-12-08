namespace Domain.Entities;

public sealed class Category : Entity
{
    // EF materialization must also support content written before current input limits.
    private Category() => Name = null!;

    public string Name { get; private set; }
    public Category(string name) => Name = RequiredText(name, 255);
    public void Update(string name) => Name = RequiredText(name, 255);
}
