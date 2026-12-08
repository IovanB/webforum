using Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace WebForumApi.Authentication;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(UserManager<ForumUser> users, SignInManager<ForumUser> signIn,
    IOptionsMonitor<BearerTokenOptions> tokenOptions, TimeProvider clock) : ControllerBase
{
    [AllowAnonymous, HttpPost("register"), EnableRateLimiting("auth")]
    public async Task<IActionResult> Register(Credentials input)
    {
        var email = input.Email.Trim();
        var result = await users.CreateAsync(new ForumUser { UserName = email, Email = email }, input.Password).ConfigureAwait(false);
        // Never accept roles or user IDs from registration requests.
        if (!result.Succeeded)
            return Problem(statusCode: 400, title: "Registration failed.",
                detail: "Use a unique email and a password with at least 12 characters, upper and lower case, a number, and a symbol.");
        return StatusCode(StatusCodes.Status201Created);
    }

    [AllowAnonymous, HttpPost("login"), EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(Credentials input)
    {
        var user = await users.FindByEmailAsync(input.Email.Trim()).ConfigureAwait(false);
        if (user is null) return InvalidCredentials();
        var result = await signIn.CheckPasswordSignInAsync(user, input.Password, lockoutOnFailure: true).ConfigureAwait(false);
        // Do not issue a token that bypasses an account's configured second factor.
        if (!result.Succeeded || await users.GetTwoFactorEnabledAsync(user).ConfigureAwait(false)) return InvalidCredentials();
        return SignIn(await signIn.CreateUserPrincipalAsync(user).ConfigureAwait(false), IdentityConstants.BearerScheme);
    }

    [AllowAnonymous, HttpPost("refresh"), EnableRateLimiting("auth")]
    public async Task<IActionResult> Refresh(RefreshInput input)
    {
        var options = tokenOptions.Get(IdentityConstants.BearerScheme);
        var ticket = options.RefreshTokenProtector.Unprotect(input.RefreshToken);
        if (ticket?.Properties.ExpiresUtc is not { } expiration || expiration <= clock.GetUtcNow())
            return InvalidCredentials();
        var user = await signIn.ValidateSecurityStampAsync(ticket.Principal).ConfigureAwait(false);
        if (user is null || await users.IsLockedOutAsync(user).ConfigureAwait(false) || await users.GetTwoFactorEnabledAsync(user).ConfigureAwait(false)) return InvalidCredentials();
        return SignIn(await signIn.CreateUserPrincipalAsync(user).ConfigureAwait(false), IdentityConstants.BearerScheme);
    }

    [Authorize, HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        var user = await users.GetUserAsync(User).ConfigureAwait(false);
        if (user is null) return Unauthorized();
        var result = await users.UpdateSecurityStampAsync(user).ConfigureAwait(false);
        return result.Succeeded ? NoContent() : Problem(statusCode: 409, title: "Please retry signing out.");
    }

    [Authorize, HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var user = await users.GetUserAsync(User).ConfigureAwait(false);
        if (user is null) return Unauthorized();
        return Ok(new { user.Id, user.Email, Roles = await users.GetRolesAsync(user).ConfigureAwait(false) });
    }

    private ObjectResult InvalidCredentials() => Problem(statusCode: 401, title: "Invalid credentials or token.");
}
