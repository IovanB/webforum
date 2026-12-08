using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Domain.Entities;
using Infrastructure.Context;
using Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ForumIntegrationTest;

public sealed class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "ModernForum!2026";
    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";
    private sealed record Tokens(string AccessToken, string RefreshToken, string TokenType, int ExpiresIn);

    private async Task<(HttpClient Client, string Email, Tokens Tokens)> Member(bool moderator = false)
    {
        var client = factory.CreateClient();
        var email = NewEmail();
        var registration = await client.PostAsJsonAsync("/api/auth/register", new { email, password = Password });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        if (moderator) await factory.Promote(email);
        var tokens = await Login(client, email);
        return (client, email, tokens);
    }

    private static async Task<Tokens> Login(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        response.EnsureSuccessStatusCode();
        var tokens = (await response.Content.ReadFromJsonAsync<Tokens>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return tokens;
    }

    private static async Task<JsonElement> Create(HttpClient client, string route, object input)
    {
        var response = await client.PostAsJsonAsync(route, input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var get = await client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        var fetched = await get.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(JsonElement.DeepEquals(created, fetched), "The Location endpoint must return the created representation.");
        var submitted = JsonSerializer.SerializeToElement(input, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        foreach (var field in submitted.EnumerateObject())
            Assert.True(JsonElement.DeepEquals(field.Value, created.GetProperty(field.Name)),
                $"The response must preserve the submitted {field.Name} field.");
        Assert.True(created.GetProperty("id").GetInt32() > 0);
        Assert.Equal(created.GetProperty("createdAt").GetDateTime(), created.GetProperty("updatedAt").GetDateTime());
        if (created.TryGetProperty("authorId", out var authorId))
        {
            var user = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
            Assert.Equal(user.GetProperty("id").GetString(), authorId.GetString());
        }
        return created;
    }

    private async Task<int> Topic()
    {
        var (moderator, _, _) = await Member(true);
        using (moderator)
        {
            var category = await Create(moderator, "/api/categories", new { name = "Engineering" });
            var topic = await Create(moderator, "/api/topics", new { name = "Modernization", categoryId = category.GetProperty("id").GetInt32() });
            return topic.GetProperty("id").GetInt32();
        }
    }

    [Theory]
    [InlineData("/api/categories")]
    [InlineData("/api/topics")]
    [InlineData("/api/posts")]
    [InlineData("/api/comments")]
    [InlineData("/api/auth/me")]
    public async Task Anonymous_requests_are_rejected(string route)
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(route)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "forged-token");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(route)).StatusCode);
    }

    [Fact]
    public async Task Registration_hashes_passwords_and_prevents_privilege_escalation()
    {
        var (client, email, tokens) = await Member();
        using (client)
        {
            Assert.Equal("Bearer", tokens.TokenType);
            Assert.Equal(900, tokens.ExpiresIn);
            var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
            Assert.Empty(me.GetProperty("roles").EnumerateArray());
            using var scope = factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ForumUser>>();
            var user = await users.FindByEmailAsync(email);
            Assert.NotNull(user);
            Assert.NotEqual(Password, user.PasswordHash);
            Assert.True(await users.CheckPasswordAsync(user, Password));
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/register",
                new { email = NewEmail(), password = Password, role = "Admin" })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/register",
                new { email, password = Password })).StatusCode);
        }
    }

    [Theory]
    [InlineData("not-an-email", "ModernForum!2026")]
    [InlineData("weak@example.com", "short")]
    [InlineData("weak@example.com", "lowercasepassword")]
    public async Task Invalid_registration_is_rejected(string email, string password)
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/register", new { email, password })).StatusCode);
    }

    [Fact]
    public async Task Lockout_rejects_correct_password_and_refresh_after_repeated_failures()
    {
        var (client, email, tokens) = await Member();
        using (client)
        {
            for (var i = 0; i < 5; i++)
                Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = "WrongPassword!2026" })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/refresh", new { tokens.RefreshToken })).StatusCode);
        }
    }

    [Fact]
    public async Task Refresh_reloads_roles_and_logout_revokes_refresh_tokens()
    {
        var (client, email, tokens) = await Member();
        using (client)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/categories", new { name = "Denied" })).StatusCode);
            await factory.Promote(email, "Admin");
            var refresh = await client.PostAsJsonAsync("/api/auth/refresh", new { tokens.RefreshToken });
            refresh.EnsureSuccessStatusCode();
            var renewed = (await refresh.Content.ReadFromJsonAsync<Tokens>())!;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", renewed.AccessToken);
            await Create(client, "/api/categories", new { name = "Allowed" });
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/refresh", new { renewed.RefreshToken })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = "invalid" })).StatusCode);
        }
    }

    [Fact]
    public async Task All_resource_types_support_crud_with_multiple_children_and_preserved_metadata()
    {
        var (moderator, _, _) = await Member(true);
        var (owner, _, _) = await Member();
        using (moderator)
        using (owner)
        {
            var category = await Create(moderator, "/api/categories", new { name = "Original" });
            var categoryId = category.GetProperty("id").GetInt32();
            var topic = await Create(moderator, "/api/topics", new { name = "Topic", categoryId });
            var topicId = topic.GetProperty("id").GetInt32();
            var post = await Create(owner, "/api/posts", new { title = "First", content = "Body", topicId });
            var second = await Create(owner, "/api/posts", new { title = "Second", content = "Body", topicId });
            var postId = post.GetProperty("id").GetInt32();
            var comment = await Create(owner, "/api/comments", new { content = "One", postId });
            await Create(owner, "/api/comments", new { content = "Two", postId });
            var commentId = comment.GetProperty("id").GetInt32();
            Assert.Equal(HttpStatusCode.NoContent, (await moderator.PutAsJsonAsync($"/api/categories/{categoryId}", new { name = "Updated" })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await moderator.PutAsJsonAsync($"/api/topics/{topicId}", new { name = "Updated topic", categoryId })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync($"/api/posts/{postId}", new { title = "Updated", content = "Updated body", topicId })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync($"/api/comments/{commentId}", new { content = "Updated comment", postId })).StatusCode);
            var updated = await owner.GetFromJsonAsync<JsonElement>($"/api/posts/{postId}");
            Assert.Equal(post.GetProperty("createdAt").GetDateTime(), updated.GetProperty("createdAt").GetDateTime());
            Assert.True(updated.GetProperty("updatedAt").GetDateTime() >= post.GetProperty("updatedAt").GetDateTime());
            Assert.Equal(post.GetProperty("authorId").GetString(), updated.GetProperty("authorId").GetString());
            Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/comments/{commentId}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/comments/{commentId}")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/posts/{second.GetProperty("id").GetInt32()}")).StatusCode);
            // Category removal cascades through topic, posts and remaining comments in PostgreSQL.
            Assert.Equal(HttpStatusCode.NoContent, (await moderator.DeleteAsync($"/api/categories/{categoryId}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/posts/{postId}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await moderator.GetAsync($"/api/topics/{topicId}")).StatusCode);
        }
    }

    [Fact]
    public async Task Other_members_cannot_edit_content_but_moderators_can()
    {
        var topicId = await Topic();
        var (owner, _, _) = await Member();
        var (stranger, _, _) = await Member();
        var (moderator, _, _) = await Member(true);
        using (owner)
        using (stranger)
        using (moderator)
        {
            var post = await Create(owner, "/api/posts", new { title = "Original", content = "Body", topicId });
            var id = post.GetProperty("id").GetInt32();
            var comment = await Create(owner, "/api/comments", new { content = "Original comment", postId = id });
            var commentId = comment.GetProperty("id").GetInt32();
            Assert.Equal(HttpStatusCode.Forbidden, (await stranger.PutAsJsonAsync($"/api/posts/{id}", new { title = "Attack", content = "Body", topicId })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await stranger.DeleteAsync($"/api/posts/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await stranger.PutAsJsonAsync($"/api/comments/{commentId}", new { content = "Attack", postId = id })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await stranger.DeleteAsync($"/api/comments/{commentId}")).StatusCode);
            var intact = await owner.GetFromJsonAsync<JsonElement>($"/api/posts/{id}");
            Assert.Equal("Original", intact.GetProperty("title").GetString());
            Assert.Equal(HttpStatusCode.NoContent, (await moderator.PutAsJsonAsync($"/api/posts/{id}", new { title = "Moderated", content = "Body", topicId })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await moderator.DeleteAsync($"/api/comments/{commentId}")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await moderator.DeleteAsync($"/api/posts/{id}")).StatusCode);
        }
    }

    [Fact]
    public async Task Invalid_parents_and_mass_assignment_fail_without_persisting_changes()
    {
        var topicId = await Topic();
        var (client, _, _) = await Member();
        using (client)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/posts", new { title = "Title", content = "Body", topicId = int.MaxValue })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/comments", new { content = "Body", postId = int.MaxValue })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/posts", new { title = "Title", content = "Body", topicId, authorId = "attacker" })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/posts", new { title = "  ", content = "Body", topicId })).StatusCode);
            var post = await Create(client, "/api/posts", new { title = "Original", content = "Body", topicId });
            var id = post.GetProperty("id").GetInt32();
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/posts/{id}", new { title = "Should not persist", content = "Body", topicId = int.MaxValue })).StatusCode);
            var intact = await client.GetFromJsonAsync<JsonElement>($"/api/posts/{id}");
            Assert.Equal("Original", intact.GetProperty("title").GetString());
            Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/posts/2147483647")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/posts/2147483647", new { title = "Title", content = "Body", topicId })).StatusCode);
        }
    }

    [Fact]
    public async Task Pagination_is_bounded_and_stable_and_empty_pages_are_successful()
    {
        var (client, _, _) = await Member();
        using (client)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/posts?pageSize=101")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/posts?page=0")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/posts?page=2147483647")).StatusCode);
            var empty = await client.GetFromJsonAsync<JsonElement>("/api/posts?page=1000000");
            Assert.Empty(empty.EnumerateArray());
            var page = await client.GetFromJsonAsync<JsonElement>("/api/posts?pageSize=2");
            Assert.InRange(page.GetArrayLength(), 0, 2);
            var ids = page.EnumerateArray().Select(x => x.GetProperty("id").GetInt32()).ToList();
            Assert.Equal(ids.OrderBy(x => x), ids);
        }
    }

    [Fact]
    public async Task Health_and_openapi_are_available_and_model_matches_migrations()
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        var schema = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        Assert.True(schema.GetProperty("paths").TryGetProperty("/api/posts", out _));
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationContext>();
        Assert.False(context.Database.HasPendingModelChanges());
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task Expired_access_and_refresh_tokens_are_rejected()
    {
        var clock = new TestClock();
        await using var timedFactory = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var client = timedFactory.CreateClient();
        var email = NewEmail();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/auth/register", new { email, password = Password })).StatusCode);
        var tokens = await Login(client, email);
        clock.Advance(TimeSpan.FromMinutes(16));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/posts")).StatusCode);
        var refreshed = await client.PostAsJsonAsync("/api/auth/refresh", new { tokens.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        clock.Advance(TimeSpan.FromDays(8));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/refresh", new { tokens.RefreshToken })).StatusCode);
    }

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan amount) => now += amount;
    }
}
