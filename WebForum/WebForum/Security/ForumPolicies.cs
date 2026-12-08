using System.Security.Claims;

namespace WebForumApi.Security;

public static class ForumPolicies
{
    public const string Moderate = "Moderate";
    public const string EditContent = "EditContent";
    public static bool IsModerator(ClaimsPrincipal user) => user.IsInRole("Admin") || user.IsInRole("Moderator");
}
