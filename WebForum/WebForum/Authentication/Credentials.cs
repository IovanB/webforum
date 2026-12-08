using System.ComponentModel.DataAnnotations;

namespace WebForumApi.Authentication;

public sealed record Credentials([Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 12)] string Password);
