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
            if (!await roles.RoleExistsAsync(role)) Ensure(await roles.CreateAsync(new IdentityRole(role)));
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ForumUser { UserName = email, Email = email };
            Ensure(await users.CreateAsync(user, password));
        }
        else if (!await users.CheckPasswordAsync(user, password))
            throw new InvalidOperationException("The bootstrap password must match the existing account.");
        if (!await users.IsInRoleAsync(user, "Admin"))
        {
            Ensure(await users.AddToRoleAsync(user, "Admin"));
            Ensure(await users.UpdateSecurityStampAsync(user));
        }
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(x => x.Description)));
    }
}
