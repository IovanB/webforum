using Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace ForumIntegrationTest;

public sealed class MigrationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Upgrade_preserves_legacy_rows_and_safe_downgrade_can_be_reapplied()
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationContext>();
        var post = await context.Post.SingleAsync(x => x.Id == 100000).ConfigureAwait(false);
        var comment = await context.Comment.SingleAsync(x => x.Id == 100000).ConfigureAwait(false);
        var category = await context.Category.SingleAsync(x => x.Id == 100000).ConfigureAwait(false);
        var topic = await context.Topic.SingleAsync(x => x.Id == 100000).ConfigureAwait(false);
        Assert.Null(post.AuthorId);
        Assert.Equal(20001, post.Content.Length);
        Assert.Equal(10001, comment.Content.Length);
        Assert.Equal("Untitled topic 100000", topic.Name);
        Assert.True(category.CreatedAt > DateTime.UtcNow.AddMinutes(-5));
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("20240811111419_IntialMigrato").ConfigureAwait(false);
        await migrator.MigrateAsync().ConfigureAwait(false);
        context.ChangeTracker.Clear();
        Assert.Equal(20001, (await context.Post.SingleAsync(x => x.Id == 100000).ConfigureAwait(false)).Content.Length);
        Assert.False(context.Database.HasPendingModelChanges());
        // Refuse to downgrade once multiple posts exist instead of deleting new data.
        await context.Database.ExecuteSqlRawAsync("""
            INSERT INTO webforum."Post" ("Title", "Content", "TopicId") VALUES ('Second legacy post', 'Body', 100000);
            """).ConfigureAwait(false);
        var error = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync("20240811111419_IntialMigrato")).ConfigureAwait(false);
        Assert.Contains("Cannot downgrade", error.MessageText);
        Assert.Equal(2, await context.Post.CountAsync(x => x.TopicId == 100000).ConfigureAwait(false));
        Assert.Empty(await context.Database.GetPendingMigrationsAsync().ConfigureAwait(false));
    }
}
