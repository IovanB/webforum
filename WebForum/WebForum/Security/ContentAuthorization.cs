using System.Security.Claims;
using Domain.Entities;
using Microsoft.AspNetCore.Authorization;

namespace WebForumApi.Security;

public static class ForumPolicies
{
    public const string Moderate = "Moderate";
    public const string EditContent = "EditContent";
    public static bool IsModerator(ClaimsPrincipal user) => user.IsInRole("Admin") || user.IsInRole("Moderator");
}

public sealed class EditContentRequirement : IAuthorizationRequirement;

public sealed class ContentAuthorizationHandler : AuthorizationHandler<EditContentRequirement, OwnedEntity>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context,
        EditContentRequirement requirement, OwnedEntity resource)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (context.User.Identity?.IsAuthenticated == true &&
            (ForumPolicies.IsModerator(context.User) || (userId is not null && resource.AuthorId == userId)))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
