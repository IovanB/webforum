using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Application.Abstractions;
using Application.UseCases;
using Domain.Entities;
using Infrastructure.Context;
using Infrastructure.Identity;
using Infrastructure.Repository;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using WebForumApi.Authentication;
using WebForumApi.Errors;
using WebForumApi.Security;

namespace WebForumApi;

public partial class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var connection = builder.Configuration.GetConnectionString("Forum")
            ?? builder.Configuration["DATABASE_CONN"]
            ?? throw new InvalidOperationException("Configure ConnectionStrings__Forum with a PostgreSQL connection string.");
        builder.Services.AddDbContext<ApplicationContext>(options => options.UseNpgsql(connection,
            postgres => postgres.MigrationsHistoryTable(
                builder.Configuration["Database:MigrationsHistoryTable"] ?? "_MigrationHistory",
                builder.Configuration["Database:MigrationsHistorySchema"] ?? "webforum")));
        builder.Services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        builder.Services.AddScoped(typeof(CrudService<>));
        builder.Services.AddScoped<IEntityRule<Topic>>(s => new ParentExistsRule<Topic, Category>(s.GetRequiredService<IRepository<Category>>(), x => x.CategoryId));
        builder.Services.AddScoped<IEntityRule<Post>>(s => new ParentExistsRule<Post, Topic>(s.GetRequiredService<IRepository<Topic>>(), x => x.TopicId));
        builder.Services.AddScoped<IEntityRule<Comment>>(s => new ParentExistsRule<Comment, Post>(s.GetRequiredService<IRepository<Post>>(), x => x.PostId));

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddIdentityCore<ForumUser>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 12;
            options.Password.RequiredUniqueChars = 4;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        }).AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationContext>().AddSignInManager();
        builder.Services.AddAuthentication(IdentityConstants.BearerScheme).AddBearerToken(IdentityConstants.BearerScheme, options =>
        {
            options.BearerTokenExpiration = TimeSpan.FromMinutes(15);
            options.RefreshTokenExpiration = TimeSpan.FromDays(7);
        });
        builder.Services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
            options.AddPolicy(ForumPolicies.Moderate, policy => policy.RequireRole("Admin", "Moderator"));
            options.AddPolicy(ForumPolicies.EditContent, policy => policy.AddRequirements(new EditContentRequirement()));
        });
        builder.Services.AddSingleton<IAuthorizationHandler, ContentAuthorizationHandler>();
        var protection = builder.Services.AddDataProtection().SetApplicationName("WebForum");
        if (builder.Configuration["DataProtection:KeyPath"] is { Length: > 0 } keyPath)
            protection.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = builder.Configuration.GetValue("Authentication:PermitLimit", 10),
                    Window = TimeSpan.FromMinutes(1), QueueLimit = 0
                }));
        });
        builder.Services.AddControllers().AddJsonOptions(options =>
            options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<ApiExceptionHandler>();
        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks().AddDbContextCheck<ApplicationContext>();
        var app = builder.Build();

        // Schema changes and administrator provisioning run only as explicit maintenance commands.
        if (args.Contains("--migrate") || args.Contains("--bootstrap-admin"))
        {
            using var scope = app.Services.CreateScope();
            if (args.Contains("--migrate"))
                await scope.ServiceProvider.GetRequiredService<ApplicationContext>().Database.MigrateAsync().ConfigureAwait(false);
            if (args.Contains("--bootstrap-admin")) await AdminBootstrap.Run(scope.ServiceProvider, app.Configuration).ConfigureAwait(false);
            return;
        }

        app.UseExceptionHandler();
        app.UseStatusCodePages();
        if (!app.Environment.IsDevelopment()) app.UseHsts();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.MapControllers();
        app.MapHealthChecks("/health").AllowAnonymous();
        if (app.Environment.IsDevelopment()) app.MapOpenApi().AllowAnonymous();
        await app.RunAsync().ConfigureAwait(false);
    }
}
