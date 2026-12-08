using Domain.Entities;
using Xunit;

namespace ForumTest;

public sealed class EntityTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_names_are_rejected(string name) => Assert.Throws<ArgumentException>(() => new Category(name));

    [Fact]
    public void Content_limits_and_parent_ids_are_enforced()
    {
        Assert.Throws<ArgumentException>(() => new Post("title", new string('x', 20001), 1));
        Assert.Throws<ArgumentException>(() => new Topic("topic", 0));
        Assert.Throws<ArgumentException>(() => new Comment("comment", -1));
    }

    [Fact]
    public void Ownership_cannot_be_reassigned()
    {
        var post = new Post("title", "content", 1);
        post.AssignAuthor("owner");
        Assert.Throws<InvalidOperationException>(() => post.AssignAuthor("attacker"));
        Assert.Equal("owner", post.AuthorId);
    }

    [Fact]
    public void Editing_preserves_authorship_and_creation_time()
    {
        var post = new Post("title", "content", 1);
        post.AssignAuthor("owner");
        var created = DateTime.UtcNow.AddDays(-1);
        post.Stamp(created, true);
        post.Update("changed", "new content", 2);
        post.Stamp(DateTime.UtcNow, false);
        Assert.Equal(created, post.CreatedAt);
        Assert.Equal("owner", post.AuthorId);
        Assert.True(post.UpdatedAt > created);
    }
}
