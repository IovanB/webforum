namespace ForumIntegrationTest;

internal sealed record Tokens(string AccessToken, string RefreshToken, string TokenType, int ExpiresIn);
