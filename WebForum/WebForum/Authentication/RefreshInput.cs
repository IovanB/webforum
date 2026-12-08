using System.ComponentModel.DataAnnotations;

namespace WebForumApi.Authentication;

public sealed record RefreshInput([Required] string RefreshToken);
