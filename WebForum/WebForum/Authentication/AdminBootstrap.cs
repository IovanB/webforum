using Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace WebForumApi.Authentication;

public static class AdminBootstrap
{
    public static async Task Run(IServiceProvider services, IConfiguration configuration)
    {
        var email = configuration["BootstrapAdmin:Email"];
        var password = configuration["BootstrapAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Set BootstrapAdmin__Email and BootstrapAdmin__Password for the bootstrap command.");
        var users = services.GetRequiredService<UserManager<ForumUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { "Admin", "Moderator" })
            if (!await roles.RoleExistsAsync(role).ConfigureAwait(false)) Ensure(await roles.CreateAsync(new IdentityRole(role)).ConfigureAwait(false));
        var user = await users.FindByEmailAsync(email).ConfigureAwait(false);
        if (user is null)
        {
            user = new ForumUser { UserName = email, Email = email };
            Ensure(await users.CreateAsync(user, password).ConfigureAwait(false));
        }
        else if (!await users.CheckPasswordAsync(user, password).ConfigureAwait(false))
            throw new InvalidOperationException("The bootstrap password must match the existing account.");
        if (!await users.IsInRoleAsync(user, "Admin").ConfigureAwait(false))
        {
            Ensure(await users.AddToRoleAsync(user, "Admin").ConfigureAwait(false));
            Ensure(await users.UpdateSecurityStampAsync(user).ConfigureAwait(false));
        }
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(x => x.Description)));
    }
}
