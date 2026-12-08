using Infrastructure.Context;
using Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WebForumApi;
using Xunit;

namespace ForumIntegrationTest;

public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string database = "webforum_test_" + Guid.NewGuid().ToString("N");
    private readonly int permitLimit;
    private string adminConnection = "";
    private string connection = "";
    private bool created;

    public ApiFactory() : this(1000) { }
    internal ApiFactory(int permitLimit) => this.permitLimit = permitLimit;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureServices(services => services.AddDataProtection().UseEphemeralDataProtectionProvider());
        builder.UseSetting("ConnectionStrings:Forum", connection);
        builder.UseSetting("Authentication:PermitLimit", permitLimit.ToString());
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
    }

    public async Task InitializeAsync()
    {
        adminConnection = Environment.GetEnvironmentVariable("WEBFORUM_TEST_CONNECTION")
            ?? throw new InvalidOperationException("Set WEBFORUM_TEST_CONNECTION to a disposable PostgreSQL server with CREATE DATABASE permission. See README.");
        var settings = new NpgsqlConnectionStringBuilder(adminConnection) { Database = database };
        connection = settings.ConnectionString;
        var admin = new NpgsqlConnection(adminConnection);
        await using var adminLifetime = admin.ConfigureAwait(false);
        await admin.OpenAsync().ConfigureAwait(false);
        var create = new NpgsqlCommand($"CREATE DATABASE {database}", admin);
        await using var createLifetime = create.ConfigureAwait(false);
        await create.ExecuteNonQueryAsync().ConfigureAwait(false);
        created = true;
        using var scope = Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationContext>();
        await context.GetService<IMigrator>().MigrateAsync("20240811111419_IntialMigrato").ConfigureAwait(false);
        await context.Database.ExecuteSqlRawAsync("""
            INSERT INTO webforum."Category" ("Id", "Name", "CreatedAt", "UpdatedAt") VALUES (100000, 'Legacy category', NULL, NULL);
            INSERT INTO webforum."Topic" ("Id", "Name", "CategoryId") VALUES (100000, NULL, 100000);
            INSERT INTO webforum."Post" ("Id", "Title", "Content", "TopicId") VALUES (100000, 'Legacy post', repeat('x', 20001), 100000);
            INSERT INTO webforum."Comment" ("Id", "Content", "PostId") VALUES (100000, repeat('y', 10001), 100000);
            """).ConfigureAwait(false);
        await context.Database.MigrateAsync().ConfigureAwait(false);
    }

    public async Task Promote(string email, string role = "Moderator")
    {
        using var scope = Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roles.RoleExistsAsync(role).ConfigureAwait(false)) Assert.True((await roles.CreateAsync(new IdentityRole(role)).ConfigureAwait(false)).Succeeded);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ForumUser>>();
        var user = await users.FindByEmailAsync(email).ConfigureAwait(false);
        Assert.NotNull(user);
        Assert.True((await users.AddToRoleAsync(user, role).ConfigureAwait(false)).Succeeded);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync().ConfigureAwait(false);
        if (!created) return;
        // Clear this database's pool before dropping it; no application database is touched.
        var pool = new NpgsqlConnection(connection);
        await using var poolLifetime = pool.ConfigureAwait(false);
        NpgsqlConnection.ClearPool(pool);
        var admin = new NpgsqlConnection(adminConnection);
        await using var adminLifetime = admin.ConfigureAwait(false);
        await admin.OpenAsync().ConfigureAwait(false);
        var drop = new NpgsqlCommand($"DROP DATABASE {database} WITH (FORCE)", admin);
        await using var dropLifetime = drop.ConfigureAwait(false);
        await drop.ExecuteNonQueryAsync().ConfigureAwait(false);
    }
}
